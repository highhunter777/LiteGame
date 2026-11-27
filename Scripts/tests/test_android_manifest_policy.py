# -*- coding: utf-8 -*-
"""Android 主清单明文（cleartext）通道策略契约。

源码清单是**安全默认**（不放明文）；development 通道出包时由构建链注入，收尾还原；
其它通道出包前断言清单干净——明文泄漏必须让出包失败，而不是静默出包。
"""

import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Scripts" / "build"))
sys.path.insert(0, str(ROOT / "Scripts"))

import importlib.util  # noqa: E402

SPEC = importlib.util.spec_from_file_location("build_player_manifest", ROOT / "Scripts" / "build" / "build-player.py")
MOD = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MOD)

MANIFEST = ROOT / MOD.ANDROID_MANIFEST

CLEAN = """<?xml version="1.0" encoding="utf-8"?>
<manifest xmlns:android="http://schemas.android.com/apk/res/android">
    <application>
        <activity android:name="com.unity3d.player.UnityPlayerActivity" />
    </application>
</manifest>
"""


class SourceManifestTests(unittest.TestCase):
    def test_source_manifest_has_no_cleartext(self):
        self.assertFalse(MOD.manifest_allows_cleartext(MANIFEST.read_text(encoding="utf-8")),
                         "源码清单必须保持不放明文（安全默认）——明文只在 development 出包时注入")

    def test_source_manifest_keeps_required_declarations(self):
        text = MANIFEST.read_text(encoding="utf-8")
        self.assertIn("android.permission.INTERNET", text)
        self.assertIn("com.unity3d.player.UnityPlayerActivity", text)
        self.assertIn("android:screenOrientation=\"landscape\"", text)




class ChannelTests(unittest.TestCase):
    def test_release_rejects_leftover_cleartext(self):
        with self.assertRaises(RuntimeError):
            MOD.assert_cleartext_absent(MOD.apply_cleartext(CLEAN, True))



class SyncTests(unittest.TestCase):
    def _project(self, text):
        temp = tempfile.TemporaryDirectory()
        path = Path(temp.name) / MOD.ANDROID_MANIFEST
        path.parent.mkdir(parents=True)
        path.write_text(text, encoding="utf-8", newline="\n")
        return temp, path

    def test_development_sync_injects_and_returns_backup(self):
        temp, path = self._project(CLEAN)
        with temp:
            backup = MOD.sync_android_cleartext(Path(temp.name), {"channel": "development"})
            self.assertTrue(MOD.manifest_allows_cleartext(path.read_text(encoding="utf-8")))
            self.assertEqual(CLEAN, backup)

    def test_development_sync_on_patched_file_is_noop(self):
        temp, path = self._project(MOD.apply_cleartext(CLEAN, True))
        with temp:
            self.assertIsNone(MOD.sync_android_cleartext(Path(temp.name), {"channel": "development"}))

    def test_restore_puts_source_back(self):
        temp, path = self._project(CLEAN)
        with temp:
            backup = MOD.sync_android_cleartext(Path(temp.name), {"channel": "development"})
            MOD.restore_android_cleartext(Path(temp.name), backup)
            self.assertEqual(CLEAN, path.read_text(encoding="utf-8"))



if __name__ == "__main__":
    unittest.main()
