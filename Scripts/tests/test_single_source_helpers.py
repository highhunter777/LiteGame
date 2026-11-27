# -*- coding: utf-8 -*-
"""The repository root has a single implementation."""

import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / "scripts"

class RootSourceTests(unittest.TestCase):
    def test_no_duplicate_root_derivation_in_product_scripts(self):
        patterns = (
            re.compile(r"ROOT\s*=\s*os\.path\.abspath\(os\.path\.join\(os\.path\.dirname\(__file__\)"),
            re.compile(r"Path\(__file__\)\.resolve\(\)\.parents\[2\]"),
            re.compile(r"return\s+Path\(__file__\)\.resolve\(\)\.parent\.parent"),
            re.compile(r"return\s+os\.path\.dirname\(os\.path\.dirname\(os\.path\.dirname\("),
        )
        offenders = []
        for path in sorted(SCRIPTS.rglob("*.py")):
            relative = path.relative_to(ROOT).as_posix()
            if "/tests/" in relative or relative == "scripts/_common.py":
                continue
            text = path.read_text(encoding="utf-8", errors="replace")
            if any(pattern.search(text) for pattern in patterns):
                offenders.append(relative)
        self.assertEqual(offenders, [])


if __name__ == "__main__":
    unittest.main()
