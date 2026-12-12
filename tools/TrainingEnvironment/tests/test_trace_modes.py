"""Isolated storage contracts; no worker, build, shell or engine is executed.

Run with: python -m unittest tools.TrainingEnvironment.tests.test_trace_modes
"""
import io
import json
import pathlib
import sys
import tempfile
import types
import unittest
from unittest import mock

from tools.TrainingEnvironment import environment


class FakeWorker:
    def __init__(self, *args, **kwargs):
        self.options = kwargs
        self.ready = {"type": "ready"}
        self.process = types.SimpleNamespace(
            pid=123, returncode=None, stdin=io.StringIO(), stdout=io.StringIO())
        self.reader = mock.Mock()
        self.requests = []
        self.step_error = None
        self.close_error = None
        self.killed = False
        pathlib.Path(kwargs["log_path"]).write_text("worker diagnostics\n", encoding="utf-8")
        if kwargs["trace_path"] is not None:
            pathlib.Path(kwargs["trace_path"]).write_text("full trace fixture\n", encoding="utf-8")

    def request(self, operation, **fields):
        self.requests.append((operation, fields))
        if operation == "step" and self.step_error is not None:
            raise self.step_error
        rejected = operation == "step" and fields["actions"] == [{"type": "reject"}]
        response = dict(
            type="error" if rejected else {"init": "initialized", "start": "started",
                                          "step": "stepped", "observe": "observed"}[operation],
            status=dict(terminated=False, truncated=False, invalid=False),
            observations=[dict(clientId=n, private="large observation fixture") for n in fields["clientIds"]])
        if rejected:
            response["code"] = "invalid_request"
        return response

    def close(self):
        if self.close_error is not None:
            raise self.close_error
        self.process.returncode = 0

    def kill(self):
        self.killed = True
        if self.process.returncode is None:
            self.process.returncode = -1


class TraceModeTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = pathlib.Path(temporary.name)
        self.catalog = self.root / "catalog.json"
        self.catalog.write_text('{"fixture":true}', encoding="utf-8")
        self.workers = []

        def validate_runtime(env):
            env.manifest = {"fixture": "pinned runtime metadata"}
            env.catalog = {"fixture": True}
            env.catalog_path = self.catalog
            env.worker_path = self.root / "never-executed.dll"

        def generate_profile(env, blue, purple):
            config = env.run_directory / "effective-gameinfo.json"
            config.write_text(json.dumps(dict(blue=blue, purple=purple)), encoding="utf-8")
            for name in ("profile.stdout.log", "profile.stderr.log"):
                (env.run_directory / name).write_text("profile fixture\n", encoding="utf-8")
            return config

        def create_worker(*args, **kwargs):
            worker = FakeWorker(*args, **kwargs)
            self.workers.append(worker)
            return worker

        patches = (
            mock.patch.object(environment, "_executable", side_effect=lambda value, name: str(value or name)),
            mock.patch.object(environment.LocalEnvironment, "_validate_runtime", validate_runtime),
            mock.patch.object(environment.LocalEnvironment, "_generate_profile", generate_profile),
            mock.patch.object(environment.LocalEnvironment, "_validate_ready"),
            mock.patch.object(environment, "WorkerClient", side_effect=create_worker),
            mock.patch.object(environment.subprocess, "Popen", side_effect=AssertionError("No subprocess allowed")),
            mock.patch.object(environment.subprocess, "run", side_effect=AssertionError("No shell allowed")),
        )
        for patch in patches:
            patch.start()
            self.addCleanup(patch.stop)

    def make_environment(self, **kwargs):
        env = environment.LocalEnvironment(runtime_dir=self.root, run_root=self.root / "runs", port=12345, **kwargs)
        self.addCleanup(env.close)
        return env

    def test_decoder_is_explicit_and_recorded(self):
        with self.assertRaises(ValueError):
            self.make_environment(decoder="unspecified")
        with mock.patch.dict(sys.modules, {"msgspec": None}), self.assertRaisesRegex(RuntimeError, "msgspec"):
            self.make_environment(decoder="msgspec")
        self.assertFalse(self.workers)
        fake = types.SimpleNamespace(json=types.SimpleNamespace(decode=json.loads))
        with mock.patch.dict(sys.modules, {"msgspec": fake}):
            env = self.make_environment(decoder="msgspec")
            env.reset()
        self.assertEqual(self.workers[-1].options["decoder"], "msgspec")
        launch = json.loads((env.run_directory / "launch.json").read_text(encoding="utf-8"))
        self.assertEqual(launch["decoder"], "msgspec")

    @staticmethod
    def records(directory):
        return [json.loads(line) for line in (directory / "actions.jsonl").read_text(encoding="utf-8").splitlines()]

    def test_default_full_trace_and_all_modes_preserve_metadata_and_logs(self):
        for mode in ("full", "actions", "none"):
            with self.subTest(mode=mode):
                env = self.make_environment(**({} if mode == "full" else dict(trace_mode=mode)))
                env.reset(seed=27)
                directory = env.run_directory
                manifest = json.loads((directory / "launch.json").read_text(encoding="utf-8"))
                self.assertEqual(manifest["traceMode"], mode)
                self.assertEqual(manifest["decoder"], "stdlib")
                self.assertEqual(manifest["observerIds"], list(range(10)))
                self.assertEqual(manifest["seed"], 27)
                self.assertEqual(manifest["runtimeManifest"], env.manifest)
                self.assertEqual(manifest["tracePath"], str(directory / "commands-responses.jsonl") if mode == "full" else None)
                self.assertEqual(manifest["actionsPath"], str(directory / "actions.jsonl") if mode == "actions" else None)
                self.assertEqual(self.workers[-1].options["trace_path"], directory / "commands-responses.jsonl" if mode == "full" else None)
                for key in ("workerLogPath", "profileStdoutPath", "profileStderrPath"):
                    self.assertTrue(pathlib.Path(manifest[key]).is_file())
                self.assertEqual((directory / "item-catalog.json").read_bytes(), self.catalog.read_bytes())
                env.close()
                self.assertEqual((directory / "actions.jsonl").exists(), mode == "actions")

    def test_actions_replay_order_ticks_and_worker_rejections_without_observations(self):
        env = self.make_environment(trace_mode="actions")
        env.reset()
        first = [dict(clientId=0, type="move", position=dict(x=1, y=2))]
        env.step(first, ticks=3)
        env.observe()
        rejected = env.step([dict(type="reject")], ticks=2)
        self.assertEqual(rejected["code"], "invalid_request")
        env.step([], ticks=200)
        env.close()
        self.assertEqual(self.records(env.run_directory), [
            dict(op="step", actions=first, ticks=3),
            dict(op="step", actions=[dict(type="reject")], ticks=2),
            dict(op="step", actions=[], ticks=200),
        ])
        text = (env.run_directory / "actions.jsonl").read_text(encoding="utf-8")
        self.assertNotIn("observations", text)
        self.assertNotIn(": ", text)

    def test_reset_flushes_and_separates_episode_traces(self):
        env = self.make_environment(trace_mode="actions")
        env.reset(seed=1)
        first_directory, first_stream = env.run_directory, env._action_trace
        env.step([], ticks=2)
        env.reset(seed=2)
        self.assertTrue(first_stream.closed)
        self.assertEqual(self.records(first_directory), [dict(op="step", actions=[], ticks=2)])
        self.assertNotEqual(env.run_directory, first_directory)
        env.step([], ticks=4)
        env.close()
        self.assertEqual(self.records(env.run_directory), [dict(op="step", actions=[], ticks=4)])
        env.close()

    def test_request_failure_flushes_attempt_and_disposes(self):
        env = self.make_environment(trace_mode="actions")
        env.reset()
        stream, worker = env._action_trace, self.workers[-1]
        worker.step_error = TimeoutError("fixture timeout")
        with self.assertRaisesRegex(TimeoutError, "fixture timeout"):
            env.step([], ticks=7)
        self.assertTrue(stream.closed)
        self.assertTrue(worker.killed)
        self.assertIsNone(env.pid)
        self.assertIsNone(env._action_trace)
        self.assertEqual(self.records(env.run_directory), [dict(op="step", actions=[], ticks=7)])

    def test_startup_failure_closes_trace_without_owned_worker(self):
        env = self.make_environment(trace_mode="actions")
        with mock.patch.object(environment, "WorkerClient", side_effect=RuntimeError("fixture startup")):
            with self.assertRaisesRegex(RuntimeError, "fixture startup"):
                env.reset()
        self.assertIsNone(env._action_trace)
        self.assertIsNone(env.pid)
        self.assertEqual(self.records(env.run_directory), [])

    def test_ready_failure_and_close_failure_flush_and_dispose(self):
        env = self.make_environment(trace_mode="actions")
        with mock.patch.object(env, "_validate_ready", side_effect=RuntimeError("fixture ready")):
            with self.assertRaisesRegex(RuntimeError, "fixture ready"):
                env.reset()
        self.assertTrue(self.workers[-1].killed)
        self.assertIsNone(env._action_trace)
        env.reset()
        env.step([], ticks=5)
        stream, worker = env._action_trace, self.workers[-1]
        worker.close_error = TimeoutError("fixture close")
        with self.assertRaisesRegex(TimeoutError, "fixture close"):
            env.close()
        self.assertTrue(stream.closed)
        self.assertTrue(worker.killed)
        self.assertEqual(self.records(env.run_directory), [dict(op="step", actions=[], ticks=5)])
        env.close()

    def test_none_has_no_trace_or_extra_per_step_serialization(self):
        env = self.make_environment(trace_mode="none")
        env.reset()
        self.assertIsNone(env._action_trace)
        with mock.patch.object(environment.json, "dumps", wraps=json.dumps) as dumps:
            env.step([], ticks=2)
        # Existing input validation serializes once; none adds no logging work.
        dumps.assert_called_once_with([], allow_nan=False)
        env.close()
        self.assertFalse((env.run_directory / "actions.jsonl").exists())
        self.assertFalse((env.run_directory / "commands-responses.jsonl").exists())

    def test_local_validation_failures_are_not_dispatched_or_traced(self):
        env = self.make_environment(trace_mode="actions")
        env.reset()
        for actions, ticks in (([], 0), ([dict(x=float("nan"))], 1)):
            with self.assertRaises(ValueError):
                env.step(actions, ticks=ticks)
        self.assertEqual([op for op, _ in self.workers[-1].requests], ["init", "start"])
        env.close()
        self.assertEqual(self.records(env.run_directory), [])

    def test_invalid_mode_is_rejected_before_runtime_validation(self):
        for mode in (None, "FULL", "", 1, []):
            with self.subTest(mode=mode):
                with mock.patch.object(environment.LocalEnvironment, "_validate_runtime") as validate:
                    with self.assertRaisesRegex(ValueError, "trace_mode"):
                        self.make_environment(trace_mode=mode)
                validate.assert_not_called()

    def test_selected_observers_are_forwarded_in_order_and_recorded(self):
        for observers in ([3], range(5), [8, 2, 0]):
            with self.subTest(observers=observers):
                selected = list(observers)
                env = self.make_environment(observer_ids=observers)
                started = env.reset()
                actions = [dict(clientId=9, type="noop")]
                stepped = env.step(actions, ticks=2)
                observed = env.observe()
                for response in (started, stepped, observed):
                    self.assertEqual([view["clientId"] for view in response["observations"]], selected)
                for _, fields in self.workers[-1].requests:
                    self.assertEqual(fields["clientIds"], selected)
                self.assertEqual(self.workers[-1].requests[-2][1]["actions"], actions)
                manifest = json.loads((env.run_directory / "launch.json").read_text(encoding="utf-8"))
                self.assertEqual(manifest["observerIds"], selected)
                profile = json.loads((env.run_directory / "effective-gameinfo.json").read_text(encoding="utf-8"))
                self.assertEqual(len(profile["blue"]), 5)
                self.assertEqual(len(profile["purple"]), 5)
                env.close()

    def test_wrong_order_missing_or_extra_views_fail_and_dispose(self):
        for returned in ([2, 8], [8], [8, 2, 0]):
            with self.subTest(returned=returned):
                env = self.make_environment(observer_ids=[8, 2])
                env.reset()
                worker = self.workers[-1]
                response = worker.request("observe", clientIds=returned)
                with mock.patch.object(worker, "request", return_value=response):
                    with self.assertRaisesRegex(RuntimeError, "requested ordered"):
                        env.observe()
                self.assertTrue(worker.killed)
                self.assertIsNone(env.pid)

    def test_invalid_observer_ids_fail_before_runtime_validation(self):
        for observers in ([], [0, 0], [10], [-1], [True], [False], [1.0], ["1"], 3, "3", {1, 2}, {1: "value"}):
            with self.subTest(observers=observers):
                with mock.patch.object(environment.LocalEnvironment, "_validate_runtime") as validate:
                    with self.assertRaisesRegex(ValueError, "observer_ids"):
                        self.make_environment(observer_ids=observers)
                validate.assert_not_called()


if __name__ == "__main__":
    unittest.main()
