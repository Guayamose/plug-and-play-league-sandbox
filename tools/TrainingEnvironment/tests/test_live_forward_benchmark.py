"""Pure public-feature and reporting contracts; no NumPy or environment run."""
import contextlib
import copy
import io
import unittest

from tools.TrainingEnvironment import live_forward_benchmark as benchmark


def unit(x=1500):
    return dict(position=dict(x=x, y=3000), direction=dict(x=1, y=0, z=0),
                health=500, maxHealth=1000, mana=100, maxMana=200, level=3,
                dead=False, team=100, targetableToObserver=True,
                shields=dict(universal=10, physical=20, magical=30))


def views():
    return [dict(clientId=actor, gameTimeMs=90000, self=unit(), visibleUnits=[])
            for actor in range(10)]


class LiveForwardBenchmarkTests(unittest.TestCase):
    def test_fixed_workload_defaults_and_digest_validation(self):
        args = benchmark.parse_args(["--runtime-dir", "unused"])
        self.assertEqual((args.seconds, args.decoder, args.blas_threads), (160, "stdlib", 1))
        expected = "A" * 64
        self.assertEqual(benchmark.parse_args(["--runtime-dir", "unused",
                         "--expect-response-sha256", expected]).expect_response_sha256,
                         expected.lower())
        self.assertEqual(args.width, 64)
        for extra in [("--width", "32"), ("--seconds", "0"), ("--warmup", "-1"),
                      ("--blas-threads", "0"), ("--expect-response-sha256", "bad")]:
            with self.subTest(extra=extra), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit):
                    benchmark.parse_args(["--runtime-dir", "unused", *extra])
        benchmark.check_digest("a" * 64, None)
        benchmark.check_digest("a" * 64, "a" * 64)
        with self.assertRaisesRegex(RuntimeError, "Response digest mismatch"):
            benchmark.check_digest("a" * 64, "b" * 64)

    def test_all_visible_rows_are_kept_without_actor_information_sharing(self):
        observations = views()
        observations[0]["visibleUnits"] = [unit(x) for x in range(133)]
        before = copy.deepcopy(observations)
        rows, actors, counts = benchmark.feature_rows(observations)
        self.assertEqual(counts, [133] + [0] * 9)
        self.assertEqual([len(values) for values in rows], [134] + [1] * 9)
        self.assertEqual(rows[0][-1][0], 132 / 15000)
        self.assertTrue(all(len(row) == 16 for actor in rows for row in actor))
        self.assertTrue(all(len(actor) == 32 for actor in actors))
        self.assertEqual(observations, before)
        self.assertEqual(len(benchmark.ENTITY_FEATURES), 32)
        self.assertEqual(len(benchmark.ACTOR_FEATURES), 32)

    def test_encoder_ignores_additional_fields_and_rejects_bad_actor_order(self):
        observations = views()
        before = benchmark.feature_rows(observations)
        observations[0]["self"].update(gold=999999, spells=[{"private": "ignored"}])
        observations[0]["unseenUnits"] = [unit(999999)]
        self.assertEqual(benchmark.feature_rows(observations), before)
        with self.assertRaisesRegex(ValueError, "ten ordered independent"):
            benchmark.feature_rows(observations[::-1])

    def test_tail_budget_is_inclusive_and_empty_post90_has_no_percentiles(self):
        result = benchmark.latency_summary([1] * 98 + [5, 50], 5)
        self.assertEqual((result["p99Ms"], result["atOrAboveBudgetCount"]), (5, 2))
        self.assertFalse(result["p99BelowBudget"])
        self.assertEqual(benchmark.latency_summary([50], 50)["atOrAboveBudgetCount"], 1)
        empty = benchmark.latency_summary([], 50)
        self.assertEqual(empty["samples"], 0)
        self.assertIsNone(empty["p99Ms"])
        self.assertIsNone(empty["p99BelowBudget"])


if __name__ == "__main__":
    unittest.main()
