"""Pure reporting/CLI contracts. No NumPy import, forward pass or timing run."""
import contextlib
import io
import math
import unittest

from tools.TrainingEnvironment import forward_benchmark as benchmark


class ForwardBenchmarkTests(unittest.TestCase):
    def test_reference_defaults_and_invalid_arguments(self):
        args = benchmark.parse_args([])
        self.assertEqual((args.entities, args.seed, args.blas_threads), (96, 420, 1))
        self.assertEqual(args.width, 64)
        for width in (64, 128, 256):
            shapes = benchmark.shape_report(96, width)
            self.assertEqual(shapes["entityEmbedding"], [10, 96, width])
            self.assertEqual(shapes["recurrentInput"], [10, 32 + width])
            self.assertEqual(shapes["nextMemory"], [10, width])
            self.assertEqual(shapes["logits"], [10, 24])
        for extra in [("--width", "65"), ("--entities", "63"), ("--entities", "129"),
                      ("--warmup", "-1"), ("--repetitions", "0"),
                      ("--seed", "-1"), ("--blas-threads", "0")]:
            with self.subTest(extra=extra), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit):
                    benchmark.parse_args(extra)

    def test_budget_boundary_is_inclusive_and_tail_uses_nearest_rank(self):
        result = benchmark.summarize_latency([1.0] * 98 + [5.0, 9.0])
        self.assertEqual(result["medianMs"], 1.0)
        self.assertEqual(result["p95Ms"], 1.0)
        self.assertEqual(result["p99Ms"], 5.0)
        self.assertEqual(result["atOrAboveBudgetCount"], 2)
        self.assertFalse(result["p99BelowBudget"])
        self.assertTrue(benchmark.summarize_latency([4.99])["p99BelowBudget"])

    def test_invalid_measurements_are_rejected(self):
        for samples in [[], [-1], [math.nan], [math.inf]]:
            with self.subTest(samples=samples), self.assertRaises(ValueError):
                benchmark.summarize_latency(samples)


if __name__ == "__main__":
    unittest.main()
