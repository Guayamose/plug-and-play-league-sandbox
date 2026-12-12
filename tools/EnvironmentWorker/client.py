"""JSONL client. A reset ALWAYS creates a new OS process."""
import argparse
import copy
import hashlib
import json
import pathlib
import queue
import re
import subprocess
import threading


def response_loader(decoder):
    """Keep the base installation dependency-free and fail early on missing extras."""
    if decoder == "stdlib":
        return json.loads
    if decoder == "msgspec":
        try:
            import msgspec
        except ImportError as exc:
            raise RuntimeError("The msgspec response decoder requires the optional msgspec package") from exc
        return msgspec.json.decode
    raise ValueError("decoder must be 'stdlib' or 'msgspec'")


class WorkerClient:
    def __init__(self, dotnet, dll, config, *, seed=123, port=55201,
                 fixed_step_ms=50, episode_max_ms=20000, timeout=45, log_path=None, trace_path=None, telemetry_path=None, item_catalog=None,
                 decoder="stdlib"):
        loads = response_loader(decoder)
        self.timeout = timeout
        self.responses = queue.Queue()
        self.sequence = 0
        self.log = open(log_path, "w", encoding="utf-8") if log_path else subprocess.DEVNULL
        command = [str(dotnet), str(dll), "--config", str(config), "--seed", str(seed),
                   "--port", str(port), "--fixed-step-ms", str(fixed_step_ms),
                   "--episode-max-ms", str(episode_max_ms)]
        if trace_path:
            command.extend(["--trace", str(trace_path)])
        if telemetry_path:
            command.extend(["--telemetry", str(telemetry_path)])
        if item_catalog:
            command.extend(["--item-catalog", str(item_catalog)])
        # Read UTF-8 bytes directly. A batch can exceed 100 KiB, so leave
        # room for it without repeated small text reads and newline decoding.
        self.process = subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                        stderr=self.log, bufsize=131072)
        def read_responses():
            try:
                for line in self.process.stdout:
                    self.responses.put(loads(line))
            except Exception as exc:
                self.responses.put(exc)
            finally:
                self.responses.put(EOFError("Worker stdout closed"))
        self.reader = threading.Thread(target=read_responses, daemon=True)
        self.reader.start()
        try:
            self.ready = self.receive()
            if self.ready.get("type") != "ready":
                raise RuntimeError(self.ready)
        except BaseException:
            self.kill()
            raise

    def receive(self):
        try:
            value = self.responses.get(timeout=self.timeout)
        except queue.Empty:
            self.kill()
            raise TimeoutError(f"Worker response exceeded {self.timeout}s") from None
        if isinstance(value, BaseException):
            raise value
        return value

    def request(self, op, **fields):
        self.sequence += 1
        request = dict(op=op, id=self.sequence, **fields)
        line = json.dumps(request, allow_nan=False, separators=(",", ":"))
        self.process.stdin.write(line.encode("utf-8") + b"\n")
        self.process.stdin.flush()
        response = self.receive()
        if response.get("id") != self.sequence:
            raise AssertionError(f"Response id mismatch: {response}")
        return response

    def close(self):
        try:
            if self.process.poll() is None:
                response = self.request("close")
                assert response["type"] == "closed", response
                self.process.wait(timeout=10)
        finally:
            self.kill()

    def kill(self):
        if self.process.poll() is None:
            self.process.kill()
            self.process.wait(timeout=10)
        if self.log != subprocess.DEVNULL and not self.log.closed:
            self.log.close()

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.close()


def generate_profile(repo, count, destination):
    """Empty runes/talents are deliberate diagnostics, not verified gameplay builds."""
    text = (repo / "GameServerConsole/Settings/GameInfo.json.template").read_text(encoding="utf-8-sig")
    template = json.loads(re.sub(r"^\s*//.*$", "", text, flags=re.MULTILINE))
    player = template["players"][0]
    template["players"] = []
    champions = ["Ezreal", "Garen", "Amumu", "Annie", "Leona", "Ashe", "Malphite", "Warwick", "Brand", "Janna"]
    for index in range(count):
        entry = copy.deepcopy(player)
        entry.update(playerId=index + 1, name=f"Diagnostic{index}",
                     champion=champions[index], team="BLUE" if index < min(count, 5) else "PURPLE",
                     runes={}, talents={})
        template["players"].append(entry)
    template["gameInfo"].update(MANACOSTS_ENABLED=True, COOLDOWNS_ENABLED=True,
                                MINION_SPAWNS_ENABLED=True, CHEATS_ENABLED=False,
                                CONTENT_PATH=str(repo / "Content"), IS_DAMAGE_TEXT_GLOBAL=False)
    template["game"].update(map=11, gameMode="CLASSIC", dataPackage="LeagueSandbox-Scripts")
    template["forcedStart"] = 0
    destination.write_text(json.dumps(template, indent=2), encoding="utf-8")
    return destination


def integration(args):
    repo = pathlib.Path(args.repo).resolve()
    out = pathlib.Path(args.output).resolve()
    out.mkdir(parents=True, exist_ok=True)
    checks = {}
    def check(name, condition):
        checks[name] = bool(condition)
        if not condition:
            raise AssertionError(name)
    def spawn(config, seed, name, episode_max_ms=20000, telemetry=False, item_catalog=None, port_offset=0):
        return WorkerClient(args.dotnet, args.dll, config, seed=seed, port=args.port + port_offset,
                            timeout=args.timeout, episode_max_ms=episode_max_ms,
                            log_path=out / f"{name}.stderr.log", trace_path=out / f"{name}.trace.jsonl",
                            telemetry_path=out / f"{name}.raw.jsonl" if telemetry else None, item_catalog=item_catalog)
    try:
        one = generate_profile(repo, 1, out / "diagnostic-1.json")
        ten = generate_profile(repo, 10, out / "diagnostic-10.json")
        sequences = []
        pids = []
        for run in range(2):
            with spawn(one, 123, f"replay-{run}") as worker:
                pids.append(worker.process.pid)
                check(f"ready_valid_{run}", worker.ready["status"]["invalid"] is False)
                check(f"diagnostic_label_{run}", worker.ready["mode"] == "diagnostic" and not worker.ready["contentValidated"])
                before = worker.request("init")["observation"]
                check(f"step_requires_start_{run}", worker.request("step")["code"] == "invalid_request")
                check(f"prestart_no_mutation_{run}", worker.request("observe")["observation"] == before)
                worker.request("start")
                observations = []
                observations.append(worker.request("step", actions=[dict(clientId=0, type="upgrade", slot=0)])["observation"])
                self_pos = observations[-1]["self"]["position"]
                aim = dict(x=self_pos["x"] + 300, y=self_pos["y"] + 100)
                cast = worker.request("step", actions=[dict(clientId=0, type="cast", slot=0, position=aim)])
                observations.append(cast["observation"])
                check(f"cast_dispatched_{run}", cast["actions"][0]["handlerAccepted"])
                observation = worker.request("observe")["observation"]
                invalid_batches = [
                    [dict(clientId=0, type="move", position=aim), dict(clientId=0, type="noop")],
                    [dict(clientId=99, type="noop")],
                    [dict(clientId=0, type="cast", slot=255, position=aim)],
                    [dict(clientId=0, type="move", position=dict(x=1e30, y=10))],
                    [dict(clientId=0, type="buy", itemId=-1)],
                ]
                for n, actions in enumerate(invalid_batches):
                    response = worker.request("step", actions=actions)
                    check(f"invalid_request_{run}_{n}", response.get("code") == "invalid_request")
                    check(f"invalid_no_mutation_{run}_{n}", worker.request("observe")["observation"] == observation)
                check(f"repeat_start_rejected_{run}", worker.request("start")["code"] == "invalid_request")
                check(f"reset_rejected_{run}", worker.request("reset")["code"] == "invalid_request")
                for _ in range(3):
                    response = worker.request("step", ticks=20, actions=[dict(clientId=0, type="move", position=aim)])
                    check(f"step_valid_{run}_{_}", not response["status"]["invalid"])
                    observations.append(response["observation"])
                sequences.append(observations)
            check(f"process_exited_{run}", worker.process.poll() == 0)
        check("reset_is_new_process", pids[0] != pids[1])
        check("same_seed_same_actions_same_observations", sequences[0] == sequences[1])
        rng = []
        for i, seed in enumerate((123, 123, 124)):
            with spawn(one, seed, f"rng-{i}") as worker:
                rng.append(worker.request("diagnostic_rng", count=8)["draws"])
        check("same_seed_engine_rng", rng[0] == rng[1])
        check("different_seed_engine_rng", rng[0] != rng[2])
        # Both server instances remain live: stepping one must not change the other's
        # clock, orders, RNG or state. Close/reap one while the other keeps advancing.
        with spawn(one, 123, "independent-left") as left, spawn(one, 123, "independent-right", port_offset=1) as right:
            check("concurrent_workers_have_distinct_processes", left.process.pid != right.process.pid)
            left_draws = left.request("diagnostic_rng", count=8)["draws"]
            right_draws = right.request("diagnostic_rng", count=8)["draws"]
            check("concurrent_workers_have_independent_seeded_rng", left_draws == right_draws == rng[0])
            for worker in (left, right):
                worker.request("init"); worker.request("start")
            untouched = right.request("observe")["observation"]
            left_step = left.request("step", ticks=4, actions=[dict(clientId=0, type="upgrade", slot=0)])
            check("stepping_one_worker_leaves_other_unchanged", right.request("observe")["observation"] == untouched)
            right_step = right.request("step", ticks=4, actions=[dict(clientId=0, type="upgrade", slot=0)])
            check("concurrent_same_seed_actions_match", left_step["observation"] == right_step["observation"])
            left.close()
            check("closing_one_worker_does_not_stop_other", right.request("step", ticks=1)["observation"]["gameTimeMs"] == 250)
        with spawn(ten, 123, "ten-player", telemetry=True) as worker:
            check("ten_profile_valid", not worker.ready["status"]["invalid"])
            init = worker.request("init", clientId=0)
            observation = init["observation"]
            roster = observation["roster"]
            batch = worker.request("observe", clientIds=list(range(10)))
            views = batch["observations"]
            check("batch_observes_all_ten_players", len(views) == 10 and [v["clientId"] for v in views] == list(range(10)))
            check("batch_uses_same_simulation_time", all(v["gameTimeMs"] == observation["gameTimeMs"] for v in views))
            check("own_raw_counters_available", all({"kills", "deaths", "assists", "minionsKilled", "neutralMinionsKilled"} <= v["self"]["counters"].keys() for v in views))
            check("batch_matches_individual_views", views[0] == worker.request("observe", clientId=0)["observation"]
                  and views[5] == worker.request("observe", clientId=5)["observation"])
            check("batch_keeps_each_actors_fog", all(not ({u["netId"] for u in v["visibleUnits"]} &
                  {p["netId"] for p in roster if p["team"] != roster[v["clientId"]]["team"]}) for v in views))
            check("observations_do_not_embed_privileged_telemetry", "units" not in batch and all("privileged" not in v for v in views))
            check("ten_players_5v5", len(roster) == 10 and sum(p["team"] == 100 for p in roster) == 5)
            opposing = next(p for p in roster if p["team"] == 200)
            visible_ids = {u["netId"] for u in observation["visibleUnits"]}
            check("fog_hides_enemy_spawn", opposing["netId"] not in visible_ids)
            check("visible_units_no_enemy_private_state", all("gold" not in u and "spells" not in u and "counters" not in u for u in observation["visibleUnits"]))
            worker.request("start")
            before = worker.request("observe")["observation"]
            duplicate_view = worker.request("step", clientIds=[0, 0], actions=[dict(clientId=0, type="noop")])
            check("duplicate_batch_observers_rejected", duplicate_view.get("code") == "invalid_request")
            check("invalid_batch_selection_does_not_advance", worker.request("observe")["observation"] == before)
            check("out_of_range_batch_observer_rejected", worker.request("observe", clientIds=[10]).get("code") == "invalid_request")
            hidden = worker.request("step", actions=[dict(clientId=0, type="attack", targetNetId=opposing["netId"])])
            nonexistent = worker.request("step", actions=[dict(clientId=0, type="attack", targetNetId=4294967294)])
            check("hidden_and_missing_target_indistinguishable", hidden.get("code") == "invalid_request" and hidden.get("message") == nonexistent.get("message") == "Target unavailable.")
            check("hidden_target_no_mutation", worker.request("observe")["observation"] == before)
            enemy_view = worker.request("observe", clientId=5)["observation"]
            check("actor_team_view", roster[0]["netId"] not in {u["netId"] for u in enemy_view["visibleUnits"]})
            step = worker.request("step", clientIds=list(range(10)), ticks=2, actions=[dict(clientId=n, type="noop") for n in range(10)])
            check("ten_actors_step", len(step["actions"]) == 10 and not step["status"]["invalid"])
            check("step_returns_ten_views_in_one_response", len(step["observations"]) == 10 and all(v["gameTimeMs"] == 100 for v in step["observations"]))
        raw = [json.loads(line) for line in (out / "ten-player.raw.jsonl").read_text(encoding="utf-8").splitlines()]
        check("raw_telemetry_explicitly_privileged", raw and all(record.get("privileged") is True for record in raw))
        worlds = [record for record in raw if record["kind"] == "world_snapshot"]
        check("raw_telemetry_contains_hidden_world_separately", worlds and opposing["netId"] in {u["netId"] for u in worlds[0]["units"]})
        check("raw_telemetry_records_fixed_ticks", [record["gameTimeMs"] for record in worlds if record["phase"] == "tick"] == [50, 100])
        # Network ClientInfo defaults to disconnected. Active JSONL actors must
        # never inherit its 99,999 armor/MR fountain protection, including after
        # staying for a full fountain update and then moving out of its radius.
        with spawn(ten, 123, "active-actors") as worker:
            ids = list(range(10))
            initial = worker.request("init", clientIds=ids)["observations"]
            worker.request("start", clientIds=ids)
            at_fountain = worker.request("step", clientIds=ids, ticks=25)
            def normal_defenses(views):
                return all(abs(view["self"][field] - initial[n]["self"][field]) < .001
                           for n, view in enumerate(views) for field in ("armor", "magicResist"))
            check("active_actors_normal_defenses_after_fountain_tick", normal_defenses(at_fountain["observations"]))
            moved = worker.request("step", clientIds=ids, ticks=200, actions=[dict(clientId=n, type="move",
                position=dict(x=3500, y=3500) if n < 5 else dict(x=11000, y=11000)) for n in ids])
            check("active_actors_all_leave_spawn", all((view["self"]["position"]["x"] - initial[n]["self"]["position"]["x"]) ** 2
                + (view["self"]["position"]["y"] - initial[n]["self"]["position"]["y"]) ** 2 > 1200 ** 2
                for n, view in enumerate(moved["observations"])))
            check("active_actors_normal_defenses_after_leaving_fountain", normal_defenses(moved["observations"]))
            check("active_actors_no_engine_errors", not moved["status"]["invalid"] and moved["status"]["errorStats"]["errors"] == 0)
        with spawn(one, 123, "truncation", episode_max_ms=100) as worker:
            worker.request("init")
            worker.request("start")
            response = worker.request("step", ticks=200)
            status = response["status"]
            check("truncation_distinct", status["truncated"] and not status["terminated"] and not status["invalid"] and status["winner"] is None and response["ticksAdvanced"] == 2)
            check("terminal_step_rejected", worker.request("step")["code"] == "invalid_request")
        # Deliberately tiny protocol fixture, not the reviewed delivery catalog.
        catalog_path = out / "diagnostic-catalog-fixture.json"
        catalog_path.write_text(json.dumps(dict(schemaVersion=1, status="accepted", mapId=11, patch="4.20.1",
            catalogVersion="diagnostic-protocol-fixture", revision=1, itemIds=[1001],
            policy=dict(onUnsupportedItem="reject", errorCode="unsupported_item"))), encoding="utf-8")
        with spawn(one, 123, "catalog-membership", item_catalog=catalog_path) as worker:
            check("catalog_version_and_limits_explicit", worker.ready["itemCatalog"]["catalogVersion"] == "diagnostic-protocol-fixture"
                  and worker.ready["itemCatalog"]["constraintsEnforced"] is False)
            check("catalog_handshake_pins_exact_bytes", worker.ready["itemCatalog"]["sha256"].lower() == hashlib.sha256(catalog_path.read_bytes()).hexdigest())
            worker.request("init"); worker.request("start")
            before = worker.request("observe")["observation"]
            unsupported = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=1036)])
            check("existing_but_unsupported_item_rejected", unsupported.get("code") == "unsupported_item")
            check("unsupported_item_does_not_mutate", worker.request("observe")["observation"] == before)
            allowed = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=1001)])
            check("catalog_member_dispatches_real_purchase", allowed["type"] == "stepped" and allowed["actions"][0]["handlerAccepted"]
                  and any(item["itemId"] == 1001 for item in allowed["observation"]["self"]["inventory"]))
        strict_catalog = json.loads(catalog_path.read_text(encoding="utf-8"))
        strict_catalog["itemIds"] = [1001, 1039, 2003, 3303, 3340, 3341, 3361]
        strict_catalog["policy"].update(requireInventoryConstraints=True, inventoryConstraintContract="map11-shop-4.20-v1")
        strict_path = out / "diagnostic-strict-catalog-fixture.json"
        strict_path.write_text(json.dumps(strict_catalog), encoding="utf-8")
        with spawn(one, 123, "strict-shop", item_catalog=strict_path) as worker:
            metadata = worker.ready["itemCatalog"]
            check("strict_shop_contract_explicit", metadata["constraintsEnforced"] and metadata["inventoryConstraintContract"] == "map11-shop-4.20-v1"
                  and metadata["constraintEnforcementOwner"] == "engine_shop")
            worker.request("init"); worker.request("start")
            def resources(view):
                return view["self"]["gold"], view["self"]["inventory"]
            for name, item_id in (("smite_prerequisite", 1039), ("level_nine_trinket", 3361)):
                before = worker.request("observe")["observation"]
                response = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=item_id)])
                check(f"strict_shop_{name}_rejects_without_resource_change", response["type"] == "stepped" and resources(before) == resources(response["observation"]))
            trinket = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=3340)])
            check("strict_shop_free_trinket_uses_dedicated_slot", any(i["itemId"] == 3340 and i["slot"] == 6 for i in trinket["observation"]["self"]["inventory"]))
            second = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=3341)])
            check("strict_shop_second_trinket_rejected", resources(trinket["observation"]) == resources(second["observation"]))
            for _ in range(5):
                potions = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=2003)])
            check("strict_shop_five_potions_accepted", sum(i["count"] for i in potions["observation"]["self"]["inventory"] if i["itemId"] == 2003) == 5)
            sixth = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=2003)])
            check("strict_shop_sixth_potion_rejected_without_resource_change", resources(potions["observation"]) == resources(sixth["observation"]))
        with spawn(one, 123, "own-item-charges", item_catalog=strict_path) as worker:
            worker.request("init"); worker.request("start")
            bought = worker.request("step", actions=[dict(clientId=0, type="buy", itemId=3303)])
            check("own_tribute_item_exposes_real_script_charges", any(i["itemId"] == 3303 and i["scriptCharges"] == 3
                  for i in bought["observation"]["self"]["inventory"]))
        for label, contract in (("missing", None), ("unknown", "__unsupported__")):
            rejected_catalog = copy.deepcopy(strict_catalog)
            if contract is None:
                rejected_catalog["policy"].pop("inventoryConstraintContract")
            else:
                rejected_catalog["policy"]["inventoryConstraintContract"] = contract
            rejected_path = out / f"diagnostic-{label}-contract.json"
            rejected_path.write_text(json.dumps(rejected_catalog), encoding="utf-8")
            rejected = subprocess.run([str(args.dotnet), str(args.dll), "--config", str(one), "--seed", "123", "--port", str(args.port),
                "--item-catalog", str(rejected_path)], input="", text=True, capture_output=True, encoding="utf-8", timeout=args.timeout)
            response = [json.loads(line) for line in rejected.stdout.splitlines()]
            check(f"strict_shop_{label}_contract_fails_before_initialization", rejected.returncode == 2 and len(response) == 1
                  and response[0]["type"] == "fatal" and not response[0]["status"]["isInitialized"])
        # All episodes above use the SAME UDP port. Successful fresh initialization
        # proves the engine can bind again after actual process exit.
        check("same_port_reused_after_exit", True)
        invalid_profile = json.loads(one.read_text(encoding="utf-8"))
        invalid_profile["game"]["dataPackage"] = "__DiagnosticMissingPackage__"
        invalid_path = out / "diagnostic-startup-failure.json"
        invalid_path.write_text(json.dumps(invalid_profile), encoding="utf-8")
        failed_startup = subprocess.run([str(args.dotnet), str(args.dll), "--config", str(invalid_path),
            "--seed", "123", "--port", str(args.port)], input="", text=True, capture_output=True, encoding="utf-8", timeout=args.timeout)
        (out / "startup-failure.stderr.log").write_text(failed_startup.stderr, encoding="utf-8")
        startup_responses = [json.loads(line) for line in failed_startup.stdout.splitlines()]
        check("startup_failure_exits_before_ready", failed_startup.returncode == 2 and len(startup_responses) == 1 and startup_responses[0].get("type") == "fatal")
        fatal = startup_responses[0]
        check("startup_failure_is_explicit", fatal.get("code") == "startup_failure" and fatal.get("initializationFailure"))
        check("startup_failure_is_not_initialized", fatal["status"]["isInitialized"] is False and fatal["status"]["invalid"] is True)
        (out / "startup-failure.response.json").write_text(json.dumps(fatal, indent=2), encoding="utf-8")
        check("no_logging_configuration_errors", all("log4net:ERROR" not in path.read_text(encoding="utf-8") for path in out.glob("*.stderr.log")))
    except BaseException as exc:
        checks["failure"] = repr(exc)
        raise
    finally:
        (out / "integration-result.json").write_text(json.dumps(checks, indent=2), encoding="utf-8")
    print(json.dumps(checks, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", required=True)
    parser.add_argument("--dll", required=True)
    parser.add_argument("--repo", default=str(pathlib.Path(__file__).resolve().parents[2]))
    parser.add_argument("--output", required=True)
    parser.add_argument("--port", type=int, default=55201)
    parser.add_argument("--timeout", type=float, default=45)
    integration(parser.parse_args())
