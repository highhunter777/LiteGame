# -*- coding: utf-8 -*-
"""The test gate must fail rather than silently omit a misnamed project."""

import importlib.util
import json
import tempfile
import unittest
from pathlib import Path
from unittest import mock

SCRIPT = Path(__file__).resolve().parents[1] / "gate" / "test.py"
spec = importlib.util.spec_from_file_location("gate_test_entry", SCRIPT)
gate = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gate)


class TestEntryTests(unittest.TestCase):
    def test_discovery_contract_guard(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            tests = root / "Tests"
            tests.mkdir()
            (tests / "Good.Tests.csproj").write_text("<Project />\n", encoding="utf-8")
            (tests / "Bad.csproj").write_text("<Project />\n", encoding="utf-8")
            with (
                mock.patch.dict(gate.os.environ),
                mock.patch.object(gate, "configure_stdio"),
                mock.patch.object(gate.shutil, "which", return_value="dotnet"),
                mock.patch.object(gate, "invoke_namespace_path"),
                mock.patch.object(gate, "invoke_server_arch"),
                mock.patch.object(gate.subprocess, "run") as process,
            ):
                status = gate.main(["--suite", "L1", "--project-path", str(root)])
            process.assert_not_called()
            summary = json.loads((root / "Artifacts" / "TestResults" / "summary-l1.json").read_text(encoding="utf-8"))
        self.assertEqual(status, 1)
        self.assertEqual(summary["status"], "fail")
        self.assertIn("discovery contract", summary["error"])
        self.assertIn("Bad.csproj", summary["error"])


if __name__ == "__main__":
    unittest.main()
