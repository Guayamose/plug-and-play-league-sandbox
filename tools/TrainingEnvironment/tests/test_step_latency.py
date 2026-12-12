"""Pure step latency summaries; no environment, worker or build is executed."""
import unittest

from tools.TrainingEnvironment.benchmark import step_latency_summary


class StepLatencyTests(unittest.TestCase):
    def test_nearest_rank_percentiles_are_observed_durations_in_ms(self):
        steps = [value / 1000 for value in range(100, 0, -1)]
        original = list(steps)
        result = step_latency_summary(steps)
        self.assertEqual(result["stepP95Ms"], 95)
        self.assertEqual(result["stepP99Ms"], 99)
        self.assertEqual(result["stepMaxMs"], 100)
        self.assertEqual(steps, original)

    def test_threshold_is_inclusive(self):
        result = step_latency_summary([.049999, .05, .050001, .1])
        self.assertEqual(result["stepAtLeast50MsCount"], 3)

    def test_single_sample_and_small_sample_tail(self):
        result = step_latency_summary([.012])
        self.assertEqual(result["stepP95Ms"], 12)
        self.assertEqual(result["stepP99Ms"], 12)
        self.assertEqual(result["stepMaxMs"], 12)
        result = step_latency_summary([.001, .002, .003])
        self.assertEqual(result["stepP95Ms"], 3)
        self.assertEqual(result["stepP99Ms"], 3)

    def test_empty_post90_samples_are_not_zero_latency(self):
        self.assertEqual(step_latency_summary([], "post90Step"), {
            "post90StepP95Ms": None,
            "post90StepP99Ms": None,
            "post90StepMaxMs": None,
            "post90StepAtLeast50MsCount": 0,
        })

    def test_post90_summary_uses_only_selected_steps(self):
        # 1-tick calls advance 1/20 simulated second; the first 1,800 calls
        # end at 90 seconds and are excluded from the post-90 sample.
        steps = [.1] * 1800 + [.002, .05]
        result = step_latency_summary(steps[90 * 20:], "post90Step")
        self.assertEqual(result["post90StepP95Ms"], 50)
        self.assertEqual(result["post90StepP99Ms"], 50)
        self.assertEqual(result["post90StepMaxMs"], 50)
        self.assertEqual(result["post90StepAtLeast50MsCount"], 1)


if __name__ == "__main__":
    unittest.main()
