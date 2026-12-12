"""Protocol tests for per-response visible unit tables."""
import unittest

from tools.TrainingEnvironment.environment import _expand_units


def unit(net_id, target=None):
    return dict(netId=net_id, position={"x": 1}, direction={"z": -1},
                shields={"physical": 30}, buffs=[{"stacks": 1}],
                cast=dict(targetNetId=target) if target else None)


class UnitTableTests(unittest.TestCase):
    def test_isolation_and_redaction(self):
        # The same unit can carry different cues for different observers.
        response = dict(unitTableV1=[unit(12, 90), unit(12), unit(20), unit(90)],
                        observations=[dict(clientId=3, visibleUnits=[0, 2, 3]),
                                      dict(clientId=0, visibleUnits=[1, 2]),
                                      dict(clientId=2, visibleUnits=[0, 2, 3])])
        _expand_units(response)
        self.assertNotIn("unitTableV1", response)
        first, private, last = (actor["visibleUnits"] for actor in response["observations"])
        self.assertEqual(private, [unit(12), unit(20)])
        self.assertEqual(first, [unit(12, 90), unit(20), unit(90)])
        for k in ("position", "direction", "shields", "cast"):
            first[0][k].clear()
        first[0]["buffs"][0]["stacks"] = 99
        first[1]["buffs"].clear()
        first[2].clear()
        self.assertEqual(private, [unit(12), unit(20)])
        self.assertEqual(last, [unit(12, 90), unit(20), unit(90)])

    def test_fail_closed_on_invalid_index_or_missing_table(self):
        with self.assertRaises(RuntimeError):
            _expand_units({"observations": []})
        for bad in (-1, 1, True, 0.0, None):
            with self.subTest(index=bad), self.assertRaises(RuntimeError):
                _expand_units(dict(unitTableV1=[unit(20)], observations=[dict(visibleUnits=[bad])]))

    def test_empty_view(self):
        r = dict(unitTableV1=[], observations=[dict(visibleUnits=[])])
        _expand_units(r)
        self.assertEqual(r, dict(observations=[dict(visibleUnits=[])]))

    def test_single_owner_and_repeated_rows_are_independent(self):
        original = unit(9)
        original["buffs"] = []
        r = dict(unitTableV1=[original], observations=[dict(visibleUnits=[0, 0])])
        _expand_units(r)
        a, b = r["observations"][0]["visibleUnits"]
        self.assertIs(a, original)
        a["buffs"].append({"stacks": 2})
        a["position"]["x"] = 0
        self.assertEqual(b["buffs"], [])
        self.assertEqual(b["position"]["x"], 1)
