# -*- coding: utf-8 -*-
"""Contracts for the build preflight CLI (read-only diff -> rebuild plan)."""

import importlib.util
import subprocess
import sys
import unittest
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "Scripts" / "build" / "build-plan.py"


def load_module():
    if not SCRIPT.is_file():
        raise AssertionError(f"build-plan script missing: {SCRIPT}")
    spec = importlib.util.spec_from_file_location("build_plan_under_test", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class BuildPlanTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.mod = load_module()

    def plan(self, paths):
        return self.mod.build_plan(list(paths), base="BASE", head="HEAD")

    def finding(self, plan, path):
        normalized = self.mod.normalize_path(path)
        for item in plan["findings"]:
            if item["path"] == normalized:
                return item
        self.fail(f"finding missing for {path}: {plan['findings']}")

    # ---- AC1 / AC3 / AC9 ----

    def test_shared_link_membership_does_not_require_existing_file(self):
        self.assertTrue(self.mod._is_shared_path(
            "Missing/Link.cs", set(), (), {"Missing/Link.cs"}))

    def test_actions_follow_semantic_order(self):
        plan = self.plan(["Luban/Data/weapons.xlsx"])
        self.assertEqual(plan["delivery"][:5], [
            "regen_luban", "regen_buildhash", "rebuild_content_bundle",
            "rebuild_client_player", "rebuild_server_room",
        ])


    def test_shared_source_requires_hash_client_server_and_publish(self):
        plan = self.plan(["Packages/com.litegame.shared/Runtime/Protocol/Wire.cs"])
        item = self.finding(plan, "Packages/com.litegame.shared/Runtime/Protocol/Wire.cs")
        self.assertEqual(item["area"], "shared")
        self.assertIn("regen_buildhash", item["innerActions"])
        for action in ("rebuild_client_player", "rebuild_server_room", "publish_server"):
            self.assertIn(action, item["deliveryActions"])

    def test_proto(self):
        plan = self.plan(["Packages/com.litegame.shared/Runtime/Protocol/Proto/Wire.proto"])
        item = self.finding(plan, "Packages/com.litegame.shared/Runtime/Protocol/Proto/Wire.proto")
        self.assertEqual(item["area"], "proto")
        self.assertIn("regen_proto", item["innerActions"])
        self.assertIn("publish_server", item["deliveryActions"])

    # ---- server / meta / room kernel ----

    def test_room_hosting_file_reaches_both_apps(self):
        path = "Server/Features/Room/Hosting/JoinTicketFormat.cs"
        item = self.finding(self.plan([path]), path)
        self.assertEqual(item["area"], "meta")
        for action in ("regen_buildhash", "publish_meta", "rebuild_server_room", "publish_server"):
            self.assertIn(action, item["deliveryActions"])

    def test_room_server_host(self):
        plan = self.plan(["Server/Apps/GameRoom/Program.cs"])
        item = self.finding(plan, "Server/Apps/GameRoom/Program.cs")
        self.assertEqual(item["area"], "server")
        self.assertIn("rebuild_server_room", item["deliveryActions"])
        self.assertIn("publish_server", item["deliveryActions"])

    def test_room_kernel_reaches_both_apps_without_touching_client(self):
        path = "Server/Features/Room/Kernel/RoomRuntime.cs"
        plan = self.plan([path])
        item = self.finding(plan, path)
        self.assertEqual(item["area"], "meta")
        self.assertEqual(item["innerActions"], ["regen_buildhash", "run_authoritative_tests"])
        self.assertEqual(item["deliveryActions"], [
            "regen_buildhash", "rebuild_server_room", "publish_server", "publish_meta",
        ])

    # ---- client / content / editor / docs ----

    def test_config_table_values_also_publish_server(self):
        path = "Assets/GameData/Config/Tables/weapon.bytes"
        item = self.finding(self.plan([path]), path)
        self.assertEqual(item["area"], "content")
        self.assertIn("publish_server", item["deliveryActions"])

    # ---- AC4 ----

    def test_unknown_path_is_conservative(self):
        plan = self.plan(["Weird/file.bin"])
        item = self.finding(plan, "Weird/file.bin")
        self.assertEqual(item["area"], "unknown")
        for action in ("regen_buildhash", "rebuild_client_player", "rebuild_server_room", "publish_server"):
            self.assertIn(action, item["deliveryActions"])
        self.assertIn("Weird/file.bin", plan["unknownPaths"])

    def test_drift_is_project_scoped(self):
        build_hash = self.mod._load_build_hash()
        meta_link = "../../../Packages/com.litegame.shared/Runtime/Protocol/MetaWire/JoinTicketInfo.cs"
        drift = self.mod.drift_for_links(
            [meta_link], self.mod.META_PROJECT, registered=set(build_hash.SHARED_LINK_FILES), wildcards=())
        self.assertTrue(drift, drift)
        shared_link = "../../Assets/LiteFramework/Adapters/Newtonsoft/WireJsonSettings.cs"
        drift = self.mod.drift_for_links(
            [shared_link], self.mod.FEATURES_PROJECT, registered=set(build_hash.META_EXTRA_FILES), wildcards=())
        self.assertEqual(drift, [])
        drift = self.mod.drift_for_links(
            ["../../Packages/com.code-philosophy.luban/Runtime/*.cs"], self.mod.FEATURES_PROJECT,
            registered=set(build_hash.SHARED_LINK_FILES), wildcards=self.mod.WILDCARD_WHITELIST)
        self.assertEqual(drift, [])

    def test_mixed_changes_are_deduped_in_semantic_order(self):
        plan = self.plan([
            "Packages/com.litegame.shared/Runtime/Protocol/Wire.cs",
            "Assets/LiteGame/App/GameFlow/Battle/ProcedureMatch.cs",
            "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Lobby.prefab",
            "Docs/项目说明/11-联机测试流程.md",
        ])
        self.assertEqual(plan["delivery"], [
            "regen_buildhash", "rebuild_content_bundle", "rebuild_client_player",
            "rebuild_server_room", "publish_server", "publish_meta",
        ])

    # ---- AC7 matrix ----

    # ---- AC5 JSON ----

    # ---- AC9 normalization ----

    # ---- AC4 drift ----

    def test_csproj_links_are_all_registered(self):
        text = (ROOT / self.mod.FEATURES_PROJECT).read_text(encoding="utf-8")
        links = self.mod.parse_csproj(text)
        self.assertIn("../../Assets/GameData/Generated/**/*.cs", links)
        self.assertFalse(any(link.endswith("MapTableProjection.cs") for link in links), links)
        plan = self.mod.build_plan([], base="BASE", head="HEAD")
        self.assertEqual(plan["manifestDrift"], [])

    def test_csproj_drift_injected_unknowns(self):
        text = (
            '<ItemGroup><Compile Include="..\\..\\Assets\\NewFile.cs" Link="New.cs" />'
            '<Compile Include="..\\..\\Elsewhere\\**\\*.cs" Link="Else\\%(Filename)" /></ItemGroup>'
        )
        links = self.mod.parse_csproj(text)
        drift = self.mod.drift_for_links(links, self.mod.FEATURES_PROJECT)
        self.assertTrue(any(entry["path"].endswith("NewFile.cs") for entry in drift), drift)
        self.assertTrue(any("*" in entry["path"] for entry in drift), drift)

    # ---- read-only CLI ----

    def test_cli_readonly_worktree(self):
        before = subprocess.run(["git", "status", "--porcelain"], cwd=str(ROOT), capture_output=True, text=True, encoding="utf-8", errors="replace")
        result = subprocess.run(
            [sys.executable, str(SCRIPT), "--base", "HEAD", "--json"],
            cwd=str(ROOT), capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=120,
        )
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        after = subprocess.run(["git", "status", "--porcelain"], cwd=str(ROOT), capture_output=True, text=True, encoding="utf-8", errors="replace")
        self.assertEqual(before.stdout, after.stdout)


if __name__ == "__main__":
    unittest.main()
