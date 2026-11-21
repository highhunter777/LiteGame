# -*- coding: utf-8 -*-
"""Filter composition and nightly L3 wiring contracts."""

import importlib.util
import sys
import unittest
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[2]
TEST_PY = ROOT / "scripts" / "gate" / "test.py"


def load_module():
    spec = importlib.util.spec_from_file_location("gate_test_under_test", TEST_PY)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class LaneFilterTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.mod = load_module()

    def test_override_replaces_classification_and_keeps_quarantine(self):
        self.assertEqual(self.mod.compose_filter("A", "B"), "(B)&(Category!=Quarantine)")


if __name__ == "__main__":
    unittest.main()
