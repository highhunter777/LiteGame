# -*- coding: utf-8 -*-
"""Contracts for the shared Python helper (P0 foundation)."""

import contextlib
import importlib
import io
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def load_common():
    sys.path.insert(0, str(ROOT / "Scripts"))
    try:
        return importlib.import_module("_common")
    except ImportError as exc:
        raise AssertionError(f"_common missing: {exc}") from exc


class CommonTests(unittest.TestCase):
    def test_run_returns_child_exit_code(self):
        common = load_common()
        result = common.run([sys.executable, "-c", "raise SystemExit(3)"])
        self.assertEqual(result.returncode, 3)

    def test_normalize_exit_maps_business_codes_to_failure(self):
        common = load_common()
        self.assertEqual(common.normalize_exit("gate/test", 0), 0)
        self.assertEqual(common.normalize_exit("gate/test", 1), 1)
        err = io.StringIO()
        with contextlib.redirect_stderr(err):
            self.assertEqual(common.normalize_exit("gate/test", 3), 1)
        self.assertIn("exit", err.getvalue())
        self.assertIn("3", err.getvalue())



if __name__ == "__main__":
    unittest.main()
