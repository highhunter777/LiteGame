# -*- coding: utf-8 -*-
"""Offline contracts for the Python Player smoke gate (P4) + Android channel (T5)."""

import importlib.util
import re
import sys
import unittest
from pathlib import Path
from unittest import mock

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "scripts" / "build" / "player-smoke.py"


def load_module(name, path):
    if not path.is_file():
        raise AssertionError(f"script missing: {path}")
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class PlayerSmokeAndroidContractTests(unittest.TestCase):
    """T5 契约：android 冒烟通道（参数/寻址/包名/标记判定/日志工件）。

    红测先行：本类在实现前运行应失败（平台参数与辅助函数不存在），实现后转绿。
    """

    @classmethod
    def setUpClass(cls):
        cls.mod = load_module("player_smoke_under_test", SCRIPT)

    def test_android_package_name_matches_project_settings(self):
        text = (ROOT / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8", errors="replace")
        match = re.search(r"applicationIdentifier:\s*\n\s*Android:\s*(\S+)", text)
        self.assertIsNotNone(match, "ProjectSettings.asset 缺 Android applicationIdentifier")
        self.assertEqual(self.mod.android_package_name(ROOT), match.group(1))


class FakeAdb:
    """纯 Python fake adb：记录命令序列并按预设页返回 logcat。"""

    def __init__(self, abilist="x86_64,arm64-v8a", logcat_pages=None, install_code=0, start_code=0):
        self.abilist = abilist
        self.pages = list(logcat_pages or ["nothing yet"])
        self.install_code = install_code
        self.start_code = start_code
        self.calls = []

    def __call__(self, adb, serial, args, timeout=180):
        self.calls.append(list(args))
        if args[:3] == ["shell", "getprop", "ro.product.cpu.abilist"]:
            return self._result(0, self.abilist + "\n")
        if args[0] == "install":
            return self._result(self.install_code, "Success" if self.install_code == 0 else "Failure [INSTALL_FAILED]")
        if args[0] == "logcat" and args[1] == "-d":
            page = self.pages.pop(0) if len(self.pages) > 1 else self.pages[0]
            return self._result(0, page + "\n")
        if args[0] == "logcat" and args[1] == "-c":
            return self._result(0, "")
        if args[:2] == ["shell", "am"] and "start" in args:
            return self._result(self.start_code, "Starting: Intent")
        if args[0] == "uninstall":
            return self._result(0, "Success")
        return self._result(0, "")

    @staticmethod
    def _result(code, text):
        return type("R", (), {"returncode": code, "stdout": text, "stderr": ""})()


class AndroidSmokeFlowTests(unittest.TestCase):
    """android 通道的流程契约（fake adb：安装/清缓冲/启动/轮询/工件/卸载）。"""

    @classmethod
    def setUpClass(cls):
        cls.mod = load_module("player_smoke_flow", SCRIPT)

    def _run(self, fake, pages=None, extra_args=None, abilist="x86_64,arm64-v8a", install_code=0):
        import tempfile

        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        project = Path(temp.name)
        apk = project / "Test.apk"
        apk.write_bytes(b"apk")
        logs = list(pages or ["[Asset] ready package=DefaultPackage"])
        fake.abilist = abilist
        fake.pages = logs
        fake.install_code = install_code
        artifact = project / "TestResults" / "android-smoke" / "session.log"
        args = self.mod.parse_args([
            "--platform", "android",
            "--apk-path", str(apk),
            "--package-name", "com.litegame.dev",
            "--timeout-sec", "5",
            *(extra_args or []),
        ])
        with mock.patch.object(self.mod, "resolve_adb", return_value="adb"), \
                mock.patch.object(self.mod, "adb_run", fake):
            code = self.mod.run_android_smoke(args, project, artifact)
        return code, fake, artifact

    def test_happy_path_installs_clears_launches_and_uninstalls(self):
        fake = FakeAdb()
        code, fake, artifact = self._run(fake, pages=["booting", "[Asset] ready package=DefaultPackage"])

        self.assertEqual(code, 0)
        commands = [tuple(call) for call in fake.calls]
        self.assertEqual(commands[0], ("shell", "getprop", "ro.product.cpu.abilist"))
        self.assertEqual(commands[1][0], "install")
        self.assertIn("-t", commands[1])
        self.assertIn("-r", commands[1])
        self.assertEqual(commands[2], ("logcat", "-c"))              # 先清缓冲，防上一局残留假绿
        self.assertEqual(commands[3], ("shell", "am", "force-stop", "com.litegame.dev"))
        self.assertEqual(commands[4], ("shell", "am", "start", "-n",
                                       "com.litegame.dev/com.unity3d.player.UnityPlayerActivity"))
        self.assertEqual(commands[-1], ("uninstall", "com.litegame.dev"))
        self.assertTrue(artifact.is_file(), "会话日志工件必须落盘")
        self.assertIn("[Asset] ready", artifact.read_text(encoding="utf-8"))

    def test_bootstrap_error_is_a_failure(self):
        code, _, _ = self._run(FakeAdb(), pages=["BootstrapError 预载失败"])
        self.assertEqual(code, 1)

    def test_no_marker_times_out_as_failure(self):
        code, _, _ = self._run(FakeAdb(), pages=["nothing relevant"])
        self.assertEqual(code, 1)

    def test_arm_preflight_blocks_install_without_arm64(self):
        code, fake, _ = self._run(FakeAdb(), abilist="x86_64,x86")
        self.assertEqual(code, 1)
        self.assertEqual([tuple(c) for c in fake.calls],
                         [("shell", "getprop", "ro.product.cpu.abilist")],
                         "无 ARM 翻译时必须 fail-fast，不尝试安装")

    def test_install_failure_fails_and_still_skips_uninstall(self):
        code, fake, _ = self._run(FakeAdb(), install_code=1)
        self.assertEqual(code, 1)
        self.assertNotIn(("uninstall", "com.litegame.dev"), [tuple(c) for c in fake.calls])


if __name__ == "__main__":
    unittest.main()
