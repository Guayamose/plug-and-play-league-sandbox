"""Finite headless API validation; no model, training, reward, or performance gate."""
from __future__ import annotations

import argparse
import collections
import ctypes
import hashlib
import json
import multiprocessing as mp
import os
from pathlib import Path
import platform
import queue
import subprocess
import sys
import time
import traceback

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

ROLES = ["top", "jungle", "mid", "adc", "support"]
SETS = {
    "A": ["Garen", "Amumu", "Annie", "Ashe", "Leona"],
    "B": ["Malphite", "Warwick", "Brand", "Ezreal", "Janna"],
    "C": ["Darius", "XinZhao", "Veigar", "Tristana", "Blitzcrank"],
}
COMPOSITIONS = [("A", "B"), ("C", "A"), ("B", "C")]
DESTINATIONS = [(1800, 4000), (3200, 3200), (3600, 3600), (4000, 1800), (3800, 1700)]


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(path.suffix + ".tmp")
    temporary.write_text(json.dumps(value, indent=2, allow_nan=False), encoding="utf-8")
    temporary.replace(path)


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":"),
                                     allow_nan=False).encode()).hexdigest()


class ProcessMetrics:
    """Read-only OS counters. Unavailable readings remain null, never estimates."""
    def __init__(self, pid):
        self.pid = pid
        self.handle = None
        self.error = None
        if os.name == "nt":
            try:
                from ctypes import wintypes
                self.kernel = ctypes.WinDLL("kernel32", use_last_error=True)
                self.kernel.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
                self.kernel.OpenProcess.restype = wintypes.HANDLE
                self.kernel.CloseHandle.argtypes = [wintypes.HANDLE]
                self.kernel.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
                self.kernel.WaitForSingleObject.restype = wintypes.DWORD
                self.handle = self.kernel.OpenProcess(0x0400 | 0x0010 | 0x100000, False, pid)
                if not self.handle:
                    raise OSError(ctypes.get_last_error(), "OpenProcess failed")
                self.psapi = ctypes.WinDLL("psapi", use_last_error=True)
                self.psapi.GetProcessMemoryInfo.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD]
                self.psapi.GetProcessMemoryInfo.restype = wintypes.BOOL
                class Counters(ctypes.Structure):
                    _fields_ = [("cb", wintypes.DWORD), ("PageFaultCount", wintypes.DWORD)] + [
                        (name, ctypes.c_size_t) for name in (
                            "PeakWorkingSetSize", "WorkingSetSize", "QuotaPeakPagedPoolUsage",
                            "QuotaPagedPoolUsage", "QuotaPeakNonPagedPoolUsage", "QuotaNonPagedPoolUsage",
                            "PagefileUsage", "PeakPagefileUsage")]
                self.counter_type = Counters
            except Exception as exc:
                self.error = str(exc)
        else:
            self.error = "Windows GetProcessMemoryInfo unavailable on this platform"

    def sample(self):
        result = {"workingSetBytes": None, "peakWorkingSetBytes": None}
        if self.handle and not self.error:
            counter = self.counter_type()
            counter.cb = ctypes.sizeof(counter)
            if self.psapi.GetProcessMemoryInfo(self.handle, ctypes.byref(counter), counter.cb):
                result.update(workingSetBytes=counter.WorkingSetSize,
                              peakWorkingSetBytes=counter.PeakWorkingSetSize)
            else:
                self.error = f"GetProcessMemoryInfo failed: {ctypes.get_last_error()}"
        return result

    def exited(self):
        if self.handle:
            return self.kernel.WaitForSingleObject(self.handle, 0) == 0
        if os.name != "nt":
            try:
                os.kill(self.pid, 0)
                return False
            except ProcessLookupError:
                return True
            except OSError:
                return None
        return None

    def close(self):
        if self.handle:
            self.kernel.CloseHandle(self.handle)
            self.handle = None


def validate_response(response, checks, prefix):
    status = response.get("status", {})
    checks[prefix + "/status_distinguished"] = all(
        isinstance(status.get(key), bool) and response.get(key) == status[key]
        for key in ("terminated", "truncated", "invalid"))
    checks[prefix + "/valid"] = status.get("invalid") is False
    checks[prefix + "/engine_errors_zero"] = all(
        status.get("errorStats", {}).get(key) == 0 for key in ("errors", "exceptions"))
    views = response.get("observations", [])
    checks[prefix + "/ten_actor_views"] = [v.get("clientId") for v in views] == list(range(10))
    checks[prefix + "/synchronous_views"] = len({v.get("gameTimeMs") for v in views}) == 1
    checks[prefix + "/no_privileged_payload"] = "units" not in response and all(
        "privileged" not in view for view in views)
    return views


def actions_for(views, step):
    """Fixed test script using each actor's own view; no reward or policy learning."""
    actions = []
    for view in views:
        actor = view["clientId"]
        action = {"clientId": actor, "type": "noop"}
        if not view["self"]["dead"]:
            if step == 0:
                action.update(type="upgrade", slot=0)
            elif step == 1:
                action.update(type="buy", itemId=1001)
            elif step in (2, 5):
                x, y = DESTINATIONS[actor % 5]
                if actor >= 5:
                    x, y = 14750 - x, 14750 - y
                action.update(type="move", position={"x": x, "y": y})
            elif step == 4:
                action.update(type="stop")
        actions.append(action)
    return actions


def make_environment(options, run_root):
    from TrainingEnvironment import LocalEnvironment
    return LocalEnvironment(runtime_dir=options["runtime_dir"], dotnet=options["dotnet"],
                            pwsh=options["pwsh"], run_root=run_root,
                            episode_max_ms=options["duration_ms"], timeout=options["timeout"])


def profile_identity(run_directory):
    path = Path(run_directory) / "effective-gameinfo.json"
    raw = path.read_bytes()
    profile = json.loads(raw.decode("utf-8-sig"))
    info = profile["gameInfo"]
    return {"path": str(path), "sha256": hashlib.sha256(raw).hexdigest(),
            "normalResources": info.get("MANACOSTS_ENABLED") is True
                               and info.get("COOLDOWNS_ENABLED") is True
                               and info.get("MINION_SPAWNS_ENABLED") is True
                               and info.get("CHEATS_ENABLED") is False,
            "gameInfo": info, "game": profile["game"]}


def run_episode(env, options, index, events=None, prefix_ticks=None):
    blue, purple = COMPOSITIONS[index]
    result = {"index": index, "blueSet": blue, "purpleSet": purple,
              "blueRoster": SETS[blue], "purpleRoster": SETS[purple],
              "seed": options["seed"] + index, "checks": {}, "environmentErrors": []}
    checks = result["checks"]
    metrics = None
    started = time.perf_counter()
    try:
        response = env.reset(seed=result["seed"], blue_roster=SETS[blue], purple_roster=SETS[purple])
        result["pid"] = env.pid
        if events:
            events.put({"kind": "engine_started", "pid": env.pid})
        result["runDirectory"] = str(env.run_directory)
        result["ready"] = env.ready
        result["runtimeManifest"] = env.manifest
        result["profile"] = profile_identity(env.run_directory)
        checks["normal_resources"] = result["profile"]["normalResources"]
        metrics = ProcessMetrics(env.pid)
        samples = [metrics.sample()]
        views = validate_response(response, checks, "reset")
        roster = response.get("roster") or (views[0].get("roster", []) if views else [])
        checks["roster_5v5"] = (len(roster) == 10
                               and [p["champion"] for p in roster] == SETS[blue] + SETS[purple]
                               and [p["team"] for p in roster] == [100] * 5 + [200] * 5)
        checks["ready_strict_catalog"] = bool(env.ready.get("itemCatalog", {}).get("constraintsEnforced"))
        checks["runtime_identity_verified"] = env.ready.get("itemCatalog", {}).get("runtimeIdentityVerified") is True
        info = env.ready.get("itemCatalog", {})
        checks["catalog_74_items"] = len(info.get("itemIds", [])) == 74
        checks["initial_fog_hides_enemy_spawn"] = bool(views) and all(
            not ({unit["netId"] for unit in view.get("visibleUnits", [])} &
                 {p["netId"] for p in roster if p["team"] != roster[view["clientId"]]["team"]})
            for view in views)
        observed = env.observe()
        checks["observe_does_not_advance"] = observed.get("observations") == views
        total_ticks = prefix_ticks if prefix_ticks is not None else options["duration_ms"] // 50
        ticks = calls = 0
        transcript = [response]
        counts = collections.Counter()
        accepted = collections.Counter()
        step_wall_start = time.perf_counter()
        while ticks < total_ticks:
            actions = actions_for(views, calls)
            response = env.step(actions=actions, ticks=min(options["ticks_per_step"], total_ticks - ticks))
            calls += 1
            views = validate_response(response, checks, f"step{calls}")
            advanced = response.get("ticksAdvanced", 0)
            ticks += advanced
            for action in response.get("actions", []):
                counts[action["type"]] += 1
                if action.get("handlerAccepted"):
                    accepted[action["type"]] += 1
            samples.append(metrics.sample())
            if prefix_ticks is not None:
                transcript.append(response)
            if advanced <= 0 or any(response.get(flag) for flag in ("invalid", "terminated", "truncated")):
                break
        step_wall = time.perf_counter() - step_wall_start
        result.update(steps=calls, ticks=ticks, simulatedSeconds=ticks * .05,
                      stepWallSeconds=step_wall, ticksPerSecond=ticks / step_wall if step_wall else None,
                      apiStepsPerSecond=calls / step_wall if step_wall else None,
                      simulatedSecondsPerWallSecond=ticks * .05 / step_wall if step_wall else None,
                      actionsSubmitted=dict(counts), actionsHandlerAccepted=dict(accepted),
                      finalStatus=response.get("status"), transcriptSha256=digest(transcript) if prefix_ticks is not None else None,
                      memory={"api": "GetProcessMemoryInfo", "sampleCount": len(samples),
                              "peakWorkingSetBytes": max((s["peakWorkingSetBytes"] for s in samples if s["peakWorkingSetBytes"] is not None), default=None),
                              "error": metrics.error})
        checks["requested_ticks_advanced"] = ticks == total_ticks
        if prefix_ticks is None:
            checks["time_limit_is_truncation"] = response.get("truncated") is True and response.get("terminated") is False and response.get("invalid") is False
            checks["time_limit_has_no_winner"] = response.get("status", {}).get("winner") is None
            checks["varied_action_types"] = {"upgrade", "buy", "move", "stop", "noop"} <= counts.keys()
    except Exception as exc:
        result["environmentErrors"].append({"type": type(exc).__name__, "message": str(exc), "traceback": traceback.format_exc()})
    finally:
        try:
            env.close()
            result["lastClosedPid"] = env.last_closed_pid
            result["exitCode"] = env.last_returncode
            checks["closed_pid_matches"] = env.last_closed_pid == result.get("pid")
            checks["closed_process_reaped_cleanly"] = env.last_returncode == 0
        except Exception as exc:
            result["environmentErrors"].append({"type": type(exc).__name__, "message": f"close: {exc}"})
        if metrics:
            result["processExitedAfterClose"] = metrics.exited()
            checks["process_exited_after_close"] = result["processExitedAfterClose"] is not False and env.last_returncode is not None
            metrics.close()
        if events and result.get("pid"):
            events.put({"kind": "engine_closed", "pid": result["pid"]})
        result["wallSecondsIncludingResetAndClose"] = time.perf_counter() - started
    result["passed"] = not result["environmentErrors"] and bool(checks) and all(checks.values())
    return result


def lane_main(options, indices, run_root, events):
    try:
        env = make_environment(options, run_root)
        for index in indices:
            events.put({"kind": "episode", "result": run_episode(env, options, index, events)})
    except Exception as exc:
        events.put({"kind": "lane_error", "error": {"type": type(exc).__name__, "message": str(exc), "traceback": traceback.format_exc()}})
    finally:
        events.put({"kind": "lane_done", "pid": os.getpid()})


def run_group(options, workers, root):
    context = mp.get_context("spawn")
    events = context.Queue()
    processes = [context.Process(target=lane_main, args=(options, list(range(lane, 3, workers)),
                  str(root / f"lane-{lane}"), events)) for lane in range(workers)]
    started = time.perf_counter()
    for process in processes:
        process.start()
    episodes, errors, engines = [], [], {}
    aggregate_samples = []
    max_live_engines = 0
    done = 0
    while done < workers:
        try:
            event = events.get(timeout=.1)
        except queue.Empty:
            if not any(process.is_alive() for process in processes):
                errors.append({"type": "WorkerExited", "message": "Lane exited without its completion event"})
                break
            event = {}
        kind = event.get("kind")
        if kind == "engine_started":
            engines[event["pid"]] = ProcessMetrics(event["pid"])
            max_live_engines = max(max_live_engines, len(engines))
        elif kind == "engine_closed":
            metric = engines.pop(event["pid"], None)
            if metric:
                metric.close()
        elif kind == "episode":
            episodes.append(event["result"])
        elif kind == "lane_error":
            errors.append(event["error"])
        elif kind == "lane_done":
            done += 1
        current = [metric.sample()["workingSetBytes"] for metric in engines.values()]
        if current and all(value is not None for value in current):
            aggregate_samples.append(sum(current))
    for metric in engines.values():
        metric.close()
    for process in processes:
        process.join(timeout=options["timeout"] + 15)
        if process.is_alive():
            # This process is an owned Python lane, not an arbitrary engine PID.
            process.terminate()
            process.join(timeout=10)
            errors.append({"type": "LaneJoinTimeout", "message": f"Owned lane {process.pid} required termination"})
    wall = time.perf_counter() - started
    episodes.sort(key=lambda result: result["index"])
    ticks = sum(result.get("ticks", 0) for result in episodes)
    steps = sum(result.get("steps", 0) for result in episodes)
    return {"workers": workers, "pythonWorkerPids": [process.pid for process in processes],
            "pythonWorkerExitCodes": [process.exitcode for process in processes],
            "wallSeconds": wall, "ticks": ticks, "steps": steps,
            "apiStepsPerSecondIncludingLifecycle": steps / wall,
            "maxObservedLiveEngineProcesses": max_live_engines,
            "simulatedSeconds": ticks * .05, "ticksPerSecondIncludingLifecycle": ticks / wall,
            "simulatedSecondsPerWallSecondIncludingLifecycle": ticks * .05 / wall,
            "observedPeakAggregateEngineWorkingSetBytes": max(aggregate_samples, default=None),
            "aggregateMemorySamples": len(aggregate_samples), "episodes": episodes,
            "environmentErrors": errors,
            "passed": len(episodes) == 3 and not errors and all(result["passed"] for result in episodes)
                      and all(process.exitcode == 0 for process in processes)}


def command_version(command):
    try:
        result = subprocess.run(command, capture_output=True, text=True, timeout=15, check=True)
        return {"command": command, "output": result.stdout.strip()}
    except Exception as exc:
        return {"command": command, "error": str(exc)}


def parse_arguments(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", required=True)
    parser.add_argument("--pwsh", required=True)
    parser.add_argument("--runtime-dir", required=True)
    parser.add_argument("--run-root", required=True)
    parser.add_argument("--output", required=True)
    parser.add_argument("--duration-ms", type=int, default=30000, choices=(30000, 45000, 60000))
    parser.add_argument("--ticks-per-step", type=int, default=50, choices=range(1, 201))
    parser.add_argument("--seed", type=int, default=420)
    parser.add_argument("--timeout", type=float, default=60)
    args = parser.parse_args(argv)
    # The script uses decision indices 0..5 for its mandatory action variety.
    # Reserve six calls even when the caller requests a larger tick batch.
    if args.ticks_per_step * 6 > args.duration_ms // 50:
        parser.error("--ticks-per-step must allow at least six complete action calls within --duration-ms "
                     f"(maximum {args.duration_ms // 50 // 6} for this duration)")
    return args


def main(argv=None):
    started = time.perf_counter()
    args = parse_arguments(argv)
    options = vars(args)
    root = Path(args.run_root).resolve()
    root.mkdir(parents=True, exist_ok=True)
    output = Path(args.output).resolve()
    summary = {"schemaVersion": 1, "purpose": "finite_headless_validation_only", "noTrainingOrModelInference": True,
               "performanceThreshold": None, "rolesInRosterOrder": ROLES, "rosterSets": SETS,
               "compositionCount": 3, "measuredEpisodeCountRequested": 6, "prefixEpisodeCountRequested": 2,
               "settings": options.copy(), "platform": platform.platform(), "pythonVersion": sys.version,
               "versions": {"dotnet": command_version([args.dotnet, "--version"]),
                            "pwsh": command_version([args.pwsh, "-NoProfile", "-Command", "$PSVersionTable.PSVersion.ToString()"])} ,
               "groups": [], "checks": {}, "environmentErrors": []}
    try:
        for workers in (1, 2):
            summary["groups"].append(run_group(options, workers, root / f"workers-{workers}"))
            write_json(output, summary)
        env = make_environment(options, str(root / "reproducibility-prefix"))
        prefixes = [run_episode(env, options, 0, prefix_ticks=20) for _ in range(2)]
        summary["reproducibilityPrefix"] = {"ticksRequestedEach": 20, "episodes": prefixes}
        summary["prefixEpisodeCountActual"] = len(prefixes)
        checks = summary["checks"]
        checks["same_seed_same_prefix_observations_and_actions"] = all(p["passed"] for p in prefixes) and prefixes[0]["transcriptSha256"] == prefixes[1]["transcriptSha256"]
        checks["reset_uses_new_process"] = all(p.get("pid") for p in prefixes) and prefixes[0]["pid"] != prefixes[1]["pid"]
        checks["all_15_champions_on_both_teams"] = all(
            {champion for episode in summary["groups"][0]["episodes"] for champion in episode[key]} ==
            {champion for roster in SETS.values() for champion in roster}
            for key in ("blueRoster", "purpleRoster"))
        workloads = [[(e["index"], e["seed"], e.get("ticks")) for e in group["episodes"]]
                     for group in summary["groups"]]
        checks["one_and_two_workers_same_workload"] = workloads[0] == workloads[1]
        checks["all_finite_episodes_passed"] = all(group["passed"] for group in summary["groups"])
        checks["two_workers_owned_separate_python_processes"] = len(set(summary["groups"][1]["pythonWorkerPids"])) == 2
        summary["measuredThroughputRatioTwoWorkersOverOne"] = (
            summary["groups"][1]["ticksPerSecondIncludingLifecycle"] /
            summary["groups"][0]["ticksPerSecondIncludingLifecycle"]
            if summary["groups"][0]["ticks"] else None)
    except Exception as exc:
        summary["environmentErrors"].append({"type": type(exc).__name__, "message": str(exc), "traceback": traceback.format_exc()})
    summary["measuredEpisodeCountActual"] = sum(len(group["episodes"]) for group in summary["groups"])
    summary["totalWallSeconds"] = time.perf_counter() - started
    summary["passed"] = not summary["environmentErrors"] and bool(summary["checks"]) and all(summary["checks"].values())
    write_json(output, summary)
    print(json.dumps({"passed": summary["passed"], "output": str(output),
                      "measuredEpisodeCountActual": summary["measuredEpisodeCountActual"]}))
    return 0 if summary["passed"] else 1


if __name__ == "__main__":
    mp.freeze_support()
    raise SystemExit(main())
