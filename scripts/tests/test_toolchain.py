# -*- coding: utf-8 -*-
"""Toolchain platform contract tests (manifest / CLI / generated docs / surfaces).

Red-first intent: these assertions describe the target contract before the
manifest v2 and scripts/toolchain.py exist. Run with:
  python -m unittest discover -s scripts/tests -p "test_toolchain*.py" -v
"""

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLI = ROOT / "scripts" / "toolchain.py"
MANIFEST = ROOT / "scripts" / "gate" / "toolchain.json"
DOC_INDEX = ROOT / "Docs" / "说明" / "工具索引.md"


def run_cli(*args, timeout=60):
    return subprocess.run(
        [sys.executable, str(CLI), *args],
        cwd=str(ROOT),
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=timeout,
    )


class ManifestContractTests(unittest.TestCase):
    def load(self):
        self.assertTrue(MANIFEST.is_file(), f"manifest missing: {MANIFEST}")
        return json.loads(MANIFEST.read_text(encoding="utf-8"))

    def load_v2(self):
        manifest = self.load()
        for field in ("schemaVersion", "categories", "tools", "surfaces"):
            self.assertIn(field, manifest, f"manifest v2 field missing: {field}")
        return manifest

    def test_tool_ids_and_handlers_are_unique(self):
        manifest = self.load_v2()
        tools = manifest["tools"]
        ids = [tool.get("id") for tool in tools]
        self.assertEqual(len(ids), len(set(ids)), f"duplicate tool ids: {ids}")
        handlers = [tool["handler"] for tool in tools if tool.get("handler")]
        self.assertEqual(len(handlers), len(set(handlers)), f"duplicate handlers: {handlers}")
        menus = [tool["menu"] for tool in tools if tool.get("menu")]
        self.assertEqual(len(menus), len(set(menus)), f"duplicate menus: {menus}")

    def test_artifact_contract(self):
        kinds = {"generated", "source", "data", "asset", "binary", "report", "distribution"}
        interactive = {"page", "window"}
        manifest = self.load_v2()
        with_artifacts = 0
        for tool in manifest["tools"]:
            tool_id = tool.get("id")
            outputs = tool.get("outputs") or []
            if outputs:
                with_artifacts += 1
            for output in outputs:
                self.assertIn(output.get("kind"), kinds, f"bad output kind on {tool_id}: {output.get('kind')}")
                path = str(output.get("path", ""))
                self.assertFalse(path.startswith("/") or ":" in path, f"output path must be repo-relative: {tool_id}")
            writes_project = [scope for scope in (tool.get("writes") or []) if scope != "none"]
            if writes_project and tool.get("kind") not in interactive:
                self.assertTrue(outputs, f"{tool_id} writes project files but declares no artifact")
        self.assertGreater(with_artifacts, 20, "artifact registration must cover the writers")

    def test_gates_declare_evidence_artifacts(self):
        by_id = {tool["id"]: tool for tool in self.load_v2()["tools"]}
        for tool_id in ("quality.l1", "quality.l2", "quality.l3", "quality.doc", "env.nightly"):
            kinds = {output.get("kind") for output in by_id[tool_id].get("outputs") or []}
            self.assertIn("report", kinds, f"{tool_id} must declare its evidence artifacts")

    def test_plane_contract(self):
        planes = {"editor", "runtime", "external", "none"}
        requires = {"play", "player", "unity-batch"}
        manifest = self.load_v2()
        for tool in manifest["tools"]:
            tool_id = tool.get("id")
            plane = tool.get("plane")
            declared = tool.get("requires") or []
            kind = tool.get("kind")
            self.assertIn(plane, planes, f"bad plane on {tool_id}: {plane}")
            self.assertTrue(set(declared) <= requires, f"bad requires on {tool_id}: {declared}")
            if kind == "docs":
                self.assertEqual(plane, "none", f"{tool_id} docs must be plane=none")
            if plane == "none":
                self.assertEqual(kind, "docs", f"{tool_id} plane=none must be docs")
            if plane == "editor":
                self.assertEqual(declared, [], f"{tool_id} plane=editor cannot declare requires")
            if plane == "runtime":
                self.assertTrue(set(declared) & {"play", "player"}, f"{tool_id} runtime needs play/player")
            if plane == "external" and kind != "page":
                self.assertTrue(tool.get("command"), f"{tool_id} external needs a command")
            if kind == "hud":
                self.assertEqual(plane, "runtime", f"{tool_id} hud must be runtime")
                self.assertTrue(set(declared) & {"play", "player"}, f"{tool_id} hud needs play/player")

    def test_migrated_actions_declare_outputs_and_safety(self):
        manifest = self.load_v2()
        by_id = {tool["id"]: tool for tool in manifest["tools"]}
        for tool_id in ("baking.body", "baking.muzzle", "baking.grip", "baking.root-motion", "baking.map", "codegen.sim-trig"):
            self.assertIn(tool_id, by_id)
            tool = by_id[tool_id]
            self.assertEqual(tool.get("kind"), "action")
            self.assertTrue(tool.get("outputs"), f"{tool_id} outputs missing")
            self.assertEqual(tool.get("safety", {}).get("dryRun"), "supported", tool_id)
            self.assertEqual(tool.get("safety", {}).get("undo"), "file", tool_id)









class CliContractTests(unittest.TestCase):
    def test_runtime_hud_is_neither_openable_nor_runnable(self):
        for verb in ("open", "run"):
            result = run_cli(verb, "debug.devhud")
            self.assertNotEqual(result.returncode, 0, verb + ": " + result.stdout + result.stderr)
            self.assertIn("runtime", result.stdout + result.stderr)

    def test_check_passes_on_repo_manifest(self):
        result = run_cli("check")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

    def test_check_catches_missing_command_path(self):
        manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
        self.assertIn("tools", manifest, "manifest v2 tools missing")
        self.assertIn("categories", manifest, "manifest v2 categories missing")
        manifest["tools"].append(
            {
                "id": "fixture.missing",
                "title": "Fixture missing",
                "category": manifest["categories"][0]["id"],
                "kind": "cli",
                "plane": "external",
                "summary": "fixture",
                "docs": "scripts/toolchain.py",
                "command": [sys.executable, "scripts/no-such-tool.py"],
                "writes": ["none"],
            }
        )
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "toolchain.json"
            path.write_text(json.dumps(manifest, ensure_ascii=False), encoding="utf-8")
            result = run_cli("check", "--manifest", str(path))
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("no-such-tool.py", result.stdout + result.stderr)



class GeneratedDocsTests(unittest.TestCase):
    def test_generated_doc_is_current(self):
        result = run_cli("docs", "--check")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertTrue(DOC_INDEX.is_file(), f"generated index missing: {DOC_INDEX}")
        text = DOC_INDEX.read_text(encoding="utf-8")
        self.assertIn("DO NOT EDIT", text)
        self.assertIn("baking.toolbox", text)
        self.assertIn("baking.body", text)
        self.assertIn("预览", text)
        self.assertIn("nightly-task", text)



class SurfaceTests(unittest.TestCase):
    def test_ci_script_references_exist(self):
        workflow = (ROOT / ".github" / "workflows" / "ci.yml").read_text(encoding="utf-8")
        for line in workflow.splitlines():
            for token in line.replace("\"", " ").replace("'", " ").split():
                token = token.strip("$,;()[]{}")
                if token.startswith("scripts/") and token.endswith((".ps1", ".py")):
                    self.assertTrue((ROOT / token).is_file(), f"CI references missing script: {token}")



if __name__ == "__main__":
    unittest.main()
