# -*- coding: utf-8 -*-
"""S-B contracts: native help, usage fail-fast and local exit codes."""

import contextlib
import importlib
import io
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / "Scripts" / "gate" / "toolchain.json"
SCRIPTS = ROOT / "scripts"


def run_script(relative, *args, timeout=120):
    return subprocess.run(
        [sys.executable, str(ROOT / relative), *args],
        cwd=str(ROOT),
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        stdin=subprocess.DEVNULL,
        timeout=timeout,
    )


def manifest_scripts():
    import json

    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    scripts = set()
    for tool in manifest["tools"]:
        command = tool.get("command") or []
        if not command or command[0] not in {"python", "python3"}:
            continue
        for token in command:
            if token.startswith("scripts/") and token.endswith(".py"):
                scripts.add(token)
    return sorted(scripts)


class HelpContractTests(unittest.TestCase):
    def test_every_registered_python_entry_has_help(self):
        scripts = manifest_scripts()
        self.assertTrue(scripts)
        for relative in scripts:
            with self.subTest(script=relative):
                result = run_script(relative, "--help")
                self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
                text = (result.stdout + result.stderr).lower()
                self.assertTrue("usage" in text or "toolbox" in text, f"{relative} help is empty")






class ExitCodeTests(unittest.TestCase):
    def test_toolbox_normalizes_child_business_code(self):
        sys.path.insert(0, str(SCRIPTS / "codegen"))
        toolbox = importlib.import_module("toolbox")
        with tempfile.TemporaryDirectory() as temp:
            child = Path(temp) / "child.py"
            child.write_text("import sys\nsys.exit(3)\n", encoding="utf-8")
            err = io.StringIO()
            with mock.patch.dict(toolbox.TOOLS, {"fixture": (str(child), "", "")}), \
                 mock.patch.object(sys, "argv", ["toolbox.py", "fixture"]), \
                 contextlib.redirect_stderr(err):
                code = toolbox.main()
        self.assertEqual(code, 1)
        self.assertIn("3", err.getvalue())

    def test_scripts_do_not_emit_business_exit_codes(self):
        pattern = re.compile(r"(?:sys\.exit|SystemExit)\(\s*([3-9]\d*)\s*\)")
        offenders = []
        for path in sorted(SCRIPTS.rglob("*.py")):
            relative = path.relative_to(ROOT).as_posix()
            if "/tests/" in relative or relative == "scripts/toolchain.py":
                continue
            text = path.read_text(encoding="utf-8", errors="replace")
            if pattern.search(text):
                offenders.append(relative)
        self.assertEqual(offenders, [])




if __name__ == "__main__":
    unittest.main()
