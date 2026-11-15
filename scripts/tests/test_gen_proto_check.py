# -*- coding: utf-8 -*-
"""UT-6: ``proto --check`` staleness semantics.

Contract pinned by this file (tests-first, implementation task T2):

- ``gen_proto.SIDECAR_REL`` == "Packages/com.litegame.sync/Protocol/Proto/Generated/Battle.cs.input";
- sidecar payload is one line ``battle.proto sha256:<8 hex>`` where the digest is
  the line-ending-normalized input digest of ``PROTO_REL`` (same algorithm as
  ``_codegen.input_digest``: sha256 over ``"<rel>\\0<normalized content>"``,
  first 8 hex chars);
- ``gen_proto.check(root, protoc="")`` returns 0 when up to date and 1 when
  stale; with an empty ``protoc`` it runs the stamp mode:
  * Battle.cs missing            -> 1
  * sidecar missing              -> 1
  * sidecar digest mismatch      -> 1
  * .proto CRLF vs sidecar on LF -> 0 (line-ending normalized)
  * check never writes the repo.
"""

import hashlib
import importlib.util
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
CODEGEN = ROOT / "scripts" / "codegen"
sys.path.insert(0, str(CODEGEN))

PROTO_REL = "Packages/com.litegame.sync/Protocol/Proto/battle.proto"
BATTLE_REL = "Packages/com.litegame.sync/Protocol/Proto/Generated/Battle.cs"
SIDECAR_REL = "Packages/com.litegame.sync/Protocol/Proto/Generated/Battle.cs.input"


def load_gen_proto():
    spec = importlib.util.spec_from_file_location("gen_proto_check", CODEGEN / "gen_proto.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def digest_of(root):
    raw = (Path(root) / PROTO_REL).read_bytes()
    normalized = raw.replace(b"\r\n", b"\n").replace(b"\r", b"\n")
    payload = PROTO_REL.encode("utf-8") + b"\x00" + normalized
    return hashlib.sha256(payload).hexdigest()[:8]


def stamp_of(root):
    return f"battle.proto sha256:{digest_of(root)}"


def make_tree(temp, proto_bytes=b"syntax = \"proto3\";\n", battle=True, stamp=True):
    root = Path(temp)
    proto = root / PROTO_REL
    proto.parent.mkdir(parents=True, exist_ok=True)
    proto.write_bytes(proto_bytes)
    generated = root / BATTLE_REL
    generated.parent.mkdir(parents=True, exist_ok=True)
    if battle:
        generated.write_text("// protoc output\n", encoding="utf-8")
    if stamp:
        (root / SIDECAR_REL).write_text(stamp_of(root) + "\n", encoding="utf-8")
    return root


class ProtoStampCheckTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.gen_proto = load_gen_proto()

    def check(self, root):
        checker = getattr(self.gen_proto, "check", None)
        self.assertIsNotNone(checker, "gen_proto.check(root, protoc='') missing")
        return checker(root)

    def test_sidecar_constant_is_the_generated_directory_stamp(self):
        self.assertEqual(getattr(self.gen_proto, "SIDECAR_REL", None), SIDECAR_REL)

    def test_fresh_stamp_passes(self):
        with tempfile.TemporaryDirectory() as temp:
            self.assertEqual(self.check(make_tree(temp)), 0)

    def test_crlf_proto_matches_lf_stamp(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp, proto_bytes=b"syntax = \"proto3\";\n")
            stamp = stamp_of(root)  # LF digest
            (root / PROTO_REL).write_bytes(b"syntax = \"proto3\";\r\n")
            (root / SIDECAR_REL).write_text(stamp + "\n", encoding="utf-8")
            self.assertEqual(self.check(root), 0,
                             "CRLF workspace must not fake a stale proto")

    def test_missing_sidecar_is_stale(self):
        with tempfile.TemporaryDirectory() as temp:
            self.assertEqual(self.check(make_tree(temp, stamp=False)), 1)

    def test_mismatched_sidecar_is_stale(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            (root / SIDECAR_REL).write_text("battle.proto sha256:00000000\n", encoding="utf-8")
            self.assertEqual(self.check(root), 1)

    def test_changed_proto_is_stale(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            (root / PROTO_REL).write_bytes(b"syntax = \"proto3\";\n// changed\n")
            self.assertEqual(self.check(root), 1)

    def test_missing_battle_cs_is_stale_even_with_stamp(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp, battle=False)
            self.assertEqual(self.check(root), 1)

    def test_check_does_not_write_the_tree(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            before = {
                PROTO_REL: (root / PROTO_REL).read_bytes(),
                BATTLE_REL: (root / BATTLE_REL).read_bytes(),
                SIDECAR_REL: (root / SIDECAR_REL).read_bytes(),
            }
            self.check(root)
            for rel, data in before.items():
                self.assertEqual((root / rel).read_bytes(), data, f"{rel} was rewritten by --check")


class ProtoGenerationPublicationTests(unittest.TestCase):
    def setUp(self):
        self.gen = load_gen_proto()

    def generate(self, root, native):
        with mock.patch.object(self.gen, "repo_root", return_value=root), \
             mock.patch.object(self.gen, "resolve_protoc", return_value="protoc.exe"), \
             mock.patch.object(self.gen.subprocess, "run", side_effect=native), \
             mock.patch.object(sys, "argv", ["gen_proto.py", "--protoc", "protoc.exe"]):
            return self.gen.main()

    @staticmethod
    def snapshot(root):
        return {p.relative_to(root).as_posix(): p.read_bytes()
                for p in root.rglob("*") if p.is_file()}

    def test_native_failure_keeps_output_and_stamp_unchanged(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            before = self.snapshot(root)
            with self.assertRaisesRegex(ValueError, "exit 23"):
                self.generate(root, lambda *a, **k: subprocess.CompletedProcess(a, 23))
            self.assertEqual(before, self.snapshot(root))

    def test_success_without_generated_file_keeps_output_and_stamp_unchanged(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            before = self.snapshot(root)
            with self.assertRaisesRegex(ValueError, "did not produce"):
                self.generate(root, lambda *a, **k: subprocess.CompletedProcess(a, 0))
            self.assertEqual(before, self.snapshot(root))

    def test_success_publishes_native_bytes_before_updating_stamp(self):
        native_bytes = b"\xef\xbb\xbf// generated\r\nclass Battle {}\r\n"
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            old = (root / BATTLE_REL).read_bytes()
            (root / SIDECAR_REL).write_bytes(b"old stamp\r\n")
            def native(command, **kwargs):
                generated_dir = Path(next(a.split("=", 1)[1] for a in command
                                          if a.startswith("--csharp_out=")))
                self.assertNotEqual(generated_dir.resolve(), (root / BATTLE_REL).parent.resolve())
                self.assertEqual(old, (root / BATTLE_REL).read_bytes())
                self.assertEqual(b"old stamp\r\n", (root / SIDECAR_REL).read_bytes())
                (generated_dir / "Battle.cs").write_bytes(native_bytes)
                return subprocess.CompletedProcess(command, 0)
            original_stamp = self.gen.write_sidecar
            def stamp(path):
                self.assertEqual(native_bytes, (root / BATTLE_REL).read_bytes())
                original_stamp(path)
            with mock.patch.object(self.gen, "write_sidecar", side_effect=stamp):
                self.assertEqual(0, self.generate(root, native))
            self.assertEqual(native_bytes, (root / BATTLE_REL).read_bytes())
            self.assertEqual((stamp_of(root) + "\n").encode(), (root / SIDECAR_REL).read_bytes())

    def test_copy_failure_does_not_publish_a_new_stamp(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            before = self.snapshot(root)
            def native(command, **kwargs):
                generated_dir = Path(next(a.split("=", 1)[1] for a in command
                                          if a.startswith("--csharp_out=")))
                (generated_dir / "Battle.cs").write_bytes(b"new\r\n")
                return subprocess.CompletedProcess(command, 0)
            with mock.patch.object(self.gen.shutil, "copyfile", side_effect=OSError("copy denied")), \
                 mock.patch.object(self.gen, "write_sidecar") as stamp:
                with self.assertRaisesRegex(OSError, "copy denied"):
                    self.generate(root, native)
                stamp.assert_not_called()
            self.assertEqual(before, self.snapshot(root))

    def test_regeneration_check_is_read_only_and_checks_native_result(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            before = self.snapshot(root)
            with mock.patch.object(self.gen, "resolve_protoc", return_value="protoc.exe"), \
                 mock.patch.object(self.gen.subprocess, "run", return_value=subprocess.CompletedProcess([], 17, stderr="native failed")):
                with self.assertRaisesRegex(ValueError, "exit 17"):
                    self.gen.check(root, "protoc.exe")
            self.assertEqual(before, self.snapshot(root))

    def test_regeneration_check_requires_output_even_on_native_success(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            before = self.snapshot(root)
            with mock.patch.object(self.gen.subprocess, "run", return_value=subprocess.CompletedProcess([], 0)):
                with self.assertRaisesRegex(ValueError, "no Battle.cs"):
                    self.gen.check_regeneration(root, "protoc.exe")
            self.assertEqual(before, self.snapshot(root))

    def test_regeneration_check_normalizes_eol_but_reports_content_stale_without_writes(self):
        with tempfile.TemporaryDirectory() as temp:
            root = make_tree(temp)
            before = self.snapshot(root)
            def native_bytes(value):
                def native(command, **kwargs):
                    generated_dir = Path(next(a.split("=", 1)[1] for a in command
                                              if a.startswith("--csharp_out=")))
                    (generated_dir / "Battle.cs").write_bytes(value)
                    return subprocess.CompletedProcess(command, 0)
                return native
            with mock.patch.object(self.gen.subprocess, "run", side_effect=native_bytes(b"\xef\xbb\xbf// protoc output\r\n")):
                self.assertEqual(0, self.gen.check_regeneration(root, "protoc.exe"))
            with mock.patch.object(self.gen.subprocess, "run", side_effect=native_bytes(b"changed\n")):
                self.assertEqual(1, self.gen.check_regeneration(root, "protoc.exe"))
            self.assertEqual(before, self.snapshot(root))


class ProtoStampRepoTests(unittest.TestCase):
    """IT-2: the committed sidecar must exist and match the live .proto."""

    def test_repo_sidecar_exists_and_matches_the_proto(self):
        sidecar = ROOT / SIDECAR_REL
        self.assertTrue(sidecar.is_file(),
                        f"sidecar missing: {SIDECAR_REL} (run toolbox.py proto --protoc once)")
        text = sidecar.read_text(encoding="utf-8").strip()
        self.assertRegex(text, r"^battle\.proto sha256:[0-9a-f]{8}$")
        self.assertEqual(text, stamp_of(ROOT))

    def test_toolbox_proto_check_is_green(self):
        result = subprocess.run(
            [sys.executable, str(CODEGEN / "toolbox.py"), "proto", "--check"],
            cwd=str(ROOT), capture_output=True, text=True, encoding="utf-8",
            errors="replace", timeout=120,
        )
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()
