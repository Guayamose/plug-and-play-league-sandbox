"""Scheduling and reporting contracts. No worker, process or build is executed."""
from concurrent.futures import Future
import contextlib
import io
import unittest
from unittest import mock

from tools.TrainingEnvironment import parallel_benchmark as benchmark


def arguments(*extra):
    return benchmark.parse_args(["--runtime-dir", "never-executed", *extra])


def row(rotation=0, **changes):
    result = dict(rotation=rotation, seed=420 + rotation,
                  responseSha256=f"digest-{rotation}", jointSteps=500,
                  simulatedSeconds=100, playSeconds=2, post90StepSeconds=.25)
    result.update(changes)
    return result


class ParallelBenchmarkTests(unittest.TestCase):
    def test_worker_range_and_episode_defaults(self):
        for workers in range(1, 17):
            args = arguments("--workers", str(workers))
            self.assertEqual(args.episodes, max(3, workers))
        for extra in [("--workers", "0"), ("--workers", "17"),
                      ("--workers", "4", "--episodes", "3"),
                      ("--episodes", "0"), ("--seconds", "0")]:
            with self.subTest(extra=extra), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit):
                    arguments(*extra)

    def test_queue_is_bounded_and_results_follow_schedule(self):
        args = arguments("--workers", "16", "--episodes", "70")
        rotations, outstanding = [], []

        class FakePool:
            def __init__(self, max_workers):
                self.max_workers = max_workers

            def __enter__(self):
                return self

            def __exit__(self, *exc):
                return False

            def submit(self, function, submitted_args, rotation, variant):
                self_check.assertIs(function, benchmark.measure)
                self_check.assertIs(submitted_args, args)
                self_check.assertEqual(variant, "candidate")
                rotations.append(rotation)
                future = Future()
                future.set_result(row(rotation))
                return future

        def finish_last(pending, return_when):
            self.assertEqual(return_when, benchmark.FIRST_COMPLETED)
            outstanding.append(len(pending))
            completed = next(reversed(pending))
            return {completed}, set(pending) - {completed}

        self_check = self
        with mock.patch.object(benchmark, "ProcessPoolExecutor", FakePool), \
                mock.patch.object(benchmark, "wait", side_effect=finish_last), \
                mock.patch.object(benchmark.time, "perf_counter", side_effect=[10, 30]), \
                mock.patch("subprocess.Popen", side_effect=AssertionError("No processes allowed")):
            result = benchmark.collect(args)
        self.assertEqual(rotations, [i % 3 for i in range(70)])
        self.assertEqual(max(outstanding), 16)
        self.assertEqual([r["episodeIndex"] for r in result["episodes"]], list(range(70)))
        self.assertEqual(result["simulatedSeconds"], 7000)
        self.assertEqual(result["aggregateSpeed"], 350)
        self.assertEqual(result["jointStepsPerSecond"], 1750)

    def test_workload_digest_ignores_repetition_count(self):
        args = arguments()
        first = benchmark.summarize(args, [row(i) for i in range(3)], 10)
        repeated = benchmark.summarize(args, [row(i % 3) for i in range(7)], 10)
        self.assertEqual(first["workloadSetSha256"], repeated["workloadSetSha256"])
        self.assertEqual([r["repetitions"] for r in repeated["workloadHashes"]], [3, 2, 2])
        self.assertEqual(first["samplingSimulatedSecondsPerWorkerSecond"], 50)
        self.assertEqual(first["post90SimulatedSecondsPerStepWorkerSecond"], 40)

    def test_repeated_workload_must_match(self):
        with self.assertRaisesRegex(RuntimeError, "rotation 0, seed 420"):
            benchmark.summarize(arguments(), [row(), row(responseSha256="different")], 10)

    def test_reference_digest_checks_all_rotations_across_runs(self):
        digest = benchmark.summarize(arguments(), [row(i) for i in range(3)], 10)["workloadSetSha256"]
        args = arguments("--expect-workload-sha256", digest.upper())
        benchmark.summarize(args, [row(i % 3) for i in range(6)], 20)
        with self.assertRaisesRegex(RuntimeError, "Workload digest mismatch"):
            benchmark.summarize(args, [row(0), row(1), row(2, responseSha256="changed")], 10)
        with self.assertRaisesRegex(RuntimeError, "Workload digest mismatch"):
            benchmark.summarize(args, [row(0), row(1)], 10)

    def test_reference_digest_rejects_bad_input_and_timing_only(self):
        for args in [("Z" * 64,), ("abc",), ("a" * 64, "--no-hash")]:
            with self.subTest(args=args), contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                arguments("--expect-workload-sha256", *args)

    def test_timing_only_skips_hash_checks_and_fingerprint(self):
        result = benchmark.summarize(arguments("--no-hash"),
                                     [row(responseSha256=None), row(responseSha256=None)], 10)
        self.assertEqual(result["measurementMode"], "timing-only")
        self.assertIsNone(result["workloadSetSha256"])
        self.assertIsNone(result["workloadHashes"][0]["responseSha256"])

    def test_requested_duration_is_not_completed_simulation(self):
        args = arguments("--seconds", "160")
        result = benchmark.summarize(args, [row(jointSteps=10, simulatedSeconds=2,
                                                post90StepSeconds=0)], 4)
        self.assertEqual(result["aggregateSpeed"], .5)
        self.assertNotIn("post90StepWorkerSeconds", result)


if __name__ == "__main__":
    unittest.main()
