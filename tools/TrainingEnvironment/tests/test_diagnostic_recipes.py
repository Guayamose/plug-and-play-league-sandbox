"""Fixture-only tests for per-episode recipe reads and exact component costs."""
import json
from pathlib import Path
import unittest
from unittest import mock

from tools.IntegratedEnvironmentTests.driver import Policy


class RecipeTests(unittest.TestCase):
    def test_components_are_spent_per_purchase_and_files_read_per_episode(self):
        recipes = {
            10: {"Price": 10, "RecipeItem1": 11, "RecipeItem2": 12},
            11: {"Price": 40},
            12: {"Price": 15, "RecipeItem1": 11, "RecipeItem2": 11},
        }
        seen = []

        def read(path, **kwargs):
            item = int(path.stem)
            seen.append(item)
            return json.dumps({"Values": {"Data": recipes[item]}})

        with mock.patch.object(Path, "read_text", read):
            policy = Policy([], [])
            self.assertEqual(policy.purchase_cost(10, []), 145)
            self.assertEqual(policy.purchase_cost(10, [{"itemId": 11}]), 105)
            self.assertEqual(policy.purchase_cost(10, [{"itemId": 11, "count": 2}]), 65)
            self.assertEqual(policy.purchase_cost(10, [{"itemId": 12}]), 50)
            self.assertEqual(policy.purchase_cost(10, [{"itemId": 11}, {"itemId": 12}]), 10)
            self.assertEqual(policy.purchase_cost(10, [{"itemId": 10}]), 145)
            self.assertEqual(policy.cost(10), 145)
            self.assertCountEqual(seen, [10, 11, 12])
            recipes[10]["Price"] = 20
            self.assertEqual(Policy([], []).purchase_cost(10, []), 155)
            self.assertEqual(len(seen), 6)
