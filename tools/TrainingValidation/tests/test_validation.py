"""Pure orchestration checks; these tests never start an engine."""
import copy
import importlib.util
import io
from pathlib import Path
import unittest
from unittest.mock import patch

SPEC = importlib.util.spec_from_file_location("training_validation", Path(__file__).parents[1] / "run_validation.py")
validation = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(validation)


def response():
    roster = [{"clientId": n, "netId": n + 100, "champion": champion,
               "team": 100 if n < 5 else 200}
              for n, champion in enumerate(validation.SETS["A"] + validation.SETS["B"])]
    return {"status": {"terminated": False, "truncated": False, "invalid": False,
                       "errorStats": {"errors": 0, "exceptions": 0}, "winner": None},
            "terminated": False, "truncated": False, "invalid": False,
            "observations": [{"clientId": n, "gameTimeMs": 0, "roster": roster,
                              "visibleUnits": [], "self": {"dead": False}}
                             for n in range(10)]}


class FakeMetrics:
    def __init__(self, _):
        self.error = "unavailable test counter"

    def sample(self):
        return {"workingSetBytes": None, "peakWorkingSetBytes": None}

    def exited(self):
        return True

    def close(self):
        pass


class FakeEnvironment:
    pid = 123
    run_directory = Path("fake-run")
    ready = {"itemCatalog": {"constraintsEnforced": True, "runtimeIdentityVerified": True,
                             "itemIds": list(range(74))}}
    manifest = {"schemaVersion": 1}

    def reset(self, **_):
        self.current = response()
        self.closed = False
        return copy.deepcopy(self.current)

    def observe(self):
        return copy.deepcopy(self.current)

    def step(self, actions, ticks):
        self.current["ticksAdvanced"] = ticks
        self.current["actions"] = [dict(action, handlerAccepted=True) for action in actions]
        for view in self.current["observations"]:
            view["gameTimeMs"] += ticks * 50
        return copy.deepcopy(self.current)

    def close(self):
        self.closed = True
        self.last_closed_pid = self.pid
        self.last_returncode = 0


class ValidationTests(unittest.TestCase):
    def test_tick_batches_leave_room_for_the_complete_action_script(self):
        base = ["--dotnet", "unused", "--pwsh", "unused", "--runtime-dir", "unused",
                "--run-root", "unused", "--output", "unused"]
        for duration, batch in ((30000, 150), (30000, 200), (45000, 200)):
            with self.subTest(duration=duration, batch=batch), patch("sys.stderr", new_callable=io.StringIO):
                with self.assertRaises(SystemExit) as result:
                    validation.parse_arguments(base + ["--duration-ms", str(duration),
                                                       "--ticks-per-step", str(batch)])
                self.assertEqual(result.exception.code, 2)
        for duration, batch in ((30000, 50), (30000, 100), (45000, 150), (60000, 200)):
            with self.subTest(duration=duration, batch=batch):
                args = validation.parse_arguments(base + ["--duration-ms", str(duration),
                                                          "--ticks-per-step", str(batch)])
                self.assertEqual(args.ticks_per_step, batch)

    def test_roster_rotations_cover_both_sides(self):
        expected = {champion for roster in validation.SETS.values() for champion in roster}
        self.assertEqual(len(expected), 15)
        for team in (0, 1):
            self.assertEqual({champion for pair in validation.COMPOSITIONS
                              for champion in validation.SETS[pair[team]]}, expected)

    def test_script_is_bounded_and_one_action_per_actor(self):
        views = response()["observations"]
        types = set()
        for step in range(12):
            actions = validation.actions_for(views, step)
            self.assertEqual([action["clientId"] for action in actions], list(range(10)))
            types.update(action["type"] for action in actions)
        self.assertEqual(types, {"upgrade", "buy", "move", "stop", "noop"})

    def test_status_flags_are_checked_independently(self):
        message = response()
        message["truncated"] = True  # top-level flag disagrees with engine status
        checks = {}
        validation.validate_response(message, checks, "test")
        self.assertFalse(checks["test/status_distinguished"])

    def test_prefix_reaps_process_and_keeps_unavailable_ram_null(self):
        env = FakeEnvironment()
        options = {"seed": 420, "duration_ms": 30000, "ticks_per_step": 5}
        with patch.object(validation, "ProcessMetrics", FakeMetrics), patch.object(
                validation, "profile_identity", return_value={"normalResources": True}):
            result = validation.run_episode(env, options, 0, prefix_ticks=20)
        self.assertTrue(result["passed"], result)
        self.assertEqual(result["ticks"], 20)
        self.assertEqual(result["steps"], 4)
        self.assertTrue(env.closed)
        self.assertEqual(result["exitCode"], 0)
        self.assertIsNone(result["memory"]["peakWorkingSetBytes"])

    def test_step_error_is_separate_and_close_still_runs(self):
        env = FakeEnvironment()
        options = {"seed": 420, "duration_ms": 30000, "ticks_per_step": 5}
        with patch.object(validation, "ProcessMetrics", FakeMetrics), patch.object(
                validation, "profile_identity", return_value={"normalResources": True}), patch.object(
                env, "step", side_effect=TimeoutError("response deadline")):
            result = validation.run_episode(env, options, 0, prefix_ticks=20)
        self.assertFalse(result["passed"])
        self.assertEqual(result["environmentErrors"][0]["type"], "TimeoutError")
        self.assertTrue(env.closed)
        self.assertTrue(result["checks"]["closed_process_reaped_cleanly"])


if __name__ == "__main__":
    unittest.main()
