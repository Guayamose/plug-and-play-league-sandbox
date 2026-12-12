"""Pure step latency summaries; no environment, worker or build is executed."""
import hashlib
import json
from pathlib import Path
import tempfile
import unittest

from tools.TrainingEnvironment.benchmark import record, step_latency_summary, verify_action_log


class StepLatencyTests(unittest.TestCase):
    def test_action_stream_checks_order_count_and_partial_tail(self):
        digest = hashlib.sha256()
        lines = []
        for actor in (4, 1):
            step = dict(op="step", actions=[dict(clientId=actor, type="noop")], ticks=1)
            record(digest, step)
            lines.append(json.dumps(step, separators=(",", ":")).encode() + b"\n")
        with tempfile.TemporaryDirectory() as root:
            path = Path(root) / "actions.jsonl"
            exact = b"".join(lines)
            for content in [exact, exact.replace(b"\n", b"\r\n")]:
                path.write_bytes(content)
                verify_action_log(path, digest)
            for content in [exact[:-1], lines[0], exact + lines[1], b"".join(reversed(lines))]:
                path.write_bytes(content)
                with self.assertRaisesRegex(RuntimeError, "Action log differs"):
                    verify_action_log(path, digest)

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
