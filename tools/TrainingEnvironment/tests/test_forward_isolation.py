"""Optional numerical checks for the ten-view CPU probe."""
import importlib.util
import unittest

from tools.TrainingEnvironment import forward_benchmark as probe
from tools.TrainingEnvironment.live_forward_benchmark import featurize
from tools.TrainingEnvironment.tests.test_live_forward_benchmark import unit, views


@unittest.skipUnless(importlib.util.find_spec("numpy"), "Optional CPU probe requires NumPy")
class ForwardIsolationTests(unittest.TestCase):
    def test_padding_and_actor_isolation(self):
        import numpy as np
        rows = views()
        rows[0]["visibleUnits"] = [unit(100 + i) for i in range(133)]
        features, visible, actors, _ = featurize(np, rows)
        self.assertEqual(features.shape, (10, 134, 32))
        self.assertFalse(features[:, :, 16:].any())
        self.assertEqual(visible.sum(axis=1).tolist(), [134] + [1] * 9)
        for width in (64, 128, 256):
            net = probe.ReferencePolicy(np, np.random.default_rng(42), width)
            memory = np.zeros((10, width), dtype=np.float32)
            inputs = (features, visible, actors, memory)
            snapshot = [a.tobytes() for a in inputs]
            logits, states = net.forward(*inputs)
            self.assertEqual(snapshot, [a.tobytes() for a in inputs])
            alternate = features.copy()
            alternate[0] += 3  # Changed player.
            alternate[1:, 1:, :] = -7  # Changed only the padding for other views.
            changed, new_states = net.forward(alternate, visible, actors, memory)
            self.assertEqual(logits[1:].tobytes(), changed[1:].tobytes())
            self.assertEqual(states[1:].tobytes(), new_states[1:].tobytes())
            self.assertFalse(np.array_equal(logits[0], changed[0]))

    def test_invalid_inputs_are_rejected_after_packing(self):
        import numpy as np
        rows = views()
        rows[3]["visibleUnits"] = [unit(float("inf"))]
        with self.assertRaisesRegex(ValueError, "must be finite"):
            featurize(np, rows)
        rows = views()
        rows[5]["gameTimeMs"] = float("nan")
        with self.assertRaisesRegex(ValueError, "must be finite"):
            featurize(np, rows)
