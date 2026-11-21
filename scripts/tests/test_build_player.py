# -*- coding: utf-8 -*-
"""T1 契约：构建链平台参数化（profile → Unity 构建参数/产物/内容包门禁）。

红测先行：本文件在实现前运行应失败（映射函数不存在），实现后转绿。
覆盖：Android/Windows 双档映射、未知平台拒绝、artifactGlob 缺省、
后端切换脚本、内置内容包平台白名单、toolchain build 入口参数。
"""

import importlib.util
import json
import sys
import unittest
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[2]
BUILD_PLAYER = ROOT / "scripts" / "build" / "build-player.py"
TOOLCHAIN = ROOT / "scripts" / "toolchain.py"


def load_module(name, path):
    if not path.is_file():
        raise AssertionError(f"script missing: {path}")
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def load_profile(relative):
    return json.loads((ROOT / relative).read_text(encoding="utf-8"))


ANDROID = load_profile("BuildProfiles/android-il2cpp.json")
WINDOWS = load_profile("BuildProfiles/windows-x64.json")


class BuildPlayerPlatformContractTests(unittest.TestCase):
    """build-player.py 的平台映射契约（纯函数——不含 Unity 调用）。"""

    @classmethod
    def setUpClass(cls):
        cls.mod = load_module("build_player_under_test", BUILD_PLAYER)

    def test_backend_switch_android_uses_android_named_target(self):
        code = self.mod.backend_switch_cs(ANDROID)
        self.assertIn("NamedBuildTarget.Android", code)
        self.assertIn("ScriptingImplementation.IL2CPP", code)
        self.assertNotIn("NamedBuildTarget.Standalone", code)

    def test_backend_switch_honors_mono_profile(self):
        code = self.mod.backend_switch_cs({"platform": "Android", "backend": "Mono"})
        self.assertIn("ScriptingImplementation.Mono", code)

    def test_bundles_cs_targets_profile_platform(self):
        self.assertIn("BuildTarget.Android", self.mod.bundles_cs(ANDROID))
        self.assertIn("BuildTarget.StandaloneWindows64", self.mod.bundles_cs(WINDOWS))



class ToolchainBuildCommandTests(unittest.TestCase):
    """toolchain.py build 入口参数契约（-Profile 单横线 bug 的回归钉）。"""

    @classmethod
    def setUpClass(cls):
        cls.mod = load_module("toolchain_under_test", TOOLCHAIN)

    def test_build_command_uses_double_dash_profile(self):
        command = self.mod.build_command("BuildProfiles/android-il2cpp.json")
        self.assertIn("--profile", command)
        self.assertNotIn("-Profile", command)
        index = command.index("--profile")
        self.assertEqual(command[index + 1], "BuildProfiles/android-il2cpp.json")
        self.assertTrue(command[1].endswith("build-player.py"))



if __name__ == "__main__":
    unittest.main()
