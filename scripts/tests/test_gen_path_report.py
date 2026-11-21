# -*- coding: utf-8 -*-
"""Check reported generator paths and the shared input digest."""

import hashlib
import importlib
import importlib.util
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CODEGEN = ROOT / "scripts" / "codegen"
sys.path.insert(0, str(CODEGEN))
sys.path.insert(0, str(ROOT / "scripts"))

BUILTIN_PRODUCTS = {
    "build-hash": ("gen-build-hash.py", CODEGEN),
    "proto": ("gen_proto.py", CODEGEN),
    "luban": ("gen_luban.py", CODEGEN),
    "sync-code": ("gen_sync_code.py", CODEGEN),
    "refresh-hash": ("refresh-hash.py", CODEGEN),
    "local-chain": ("local-chain.py", ROOT / "scripts" / "local"),
}


def load(name, filename, folder=CODEGEN):
    spec = importlib.util.spec_from_file_location(name, folder / filename)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def fetch_report(module, label):
    """Call path_report() and normalise it, failing on contract violations."""
    reporter = getattr(module, "path_report", None)
    if reporter is None:
        raise AssertionError(f"{label} does not expose path_report()")
    entries = list(reporter())
    if not entries:
        raise AssertionError(f"{label}.path_report() returned no entries")
    normalised = []
    for entry in entries:
        if not isinstance(entry, dict):
            raise AssertionError(f"{label}.path_report() entry is not a dict: {entry!r}")
        path = entry.get("path")
        kind = entry.get("kind")
        if not isinstance(path, str) or not path:
            raise AssertionError(f"{label}.path_report() entry without path: {entry!r}")
        if kind not in ("input", "output"):
            raise AssertionError(f"{label}.path_report() entry with bad kind: {entry!r}")
        if path.startswith("./") or path.startswith("/") or "\\" in path:
            raise AssertionError(
                f"{label}.path_report() path must be repo-relative POSIX: {path!r}")
        if path.endswith("/"):
            raise AssertionError(f"{label}.path_report() path keeps a trailing slash: {path!r}")
        normalised.append({
            "path": path,
            "kind": kind,
            "optional": bool(entry.get("optional", False)),
        })
    return normalised


def tracked_under(paths):
    """Tracked file set for the declared paths (doctor's tracked/untracked layering)."""
    result = subprocess.run(
        ["git", "ls-files", "--", *sorted(paths)],
        cwd=str(ROOT), capture_output=True, text=True, encoding="utf-8",
        errors="replace", timeout=120,
    )
    if result.returncode != 0:
        raise AssertionError(f"git ls-files failed: {result.stderr}")
    return {line.strip() for line in result.stdout.splitlines() if line.strip()}


def is_tracked(path, tracked):
    return path in tracked or any(item.startswith(path + "/") for item in tracked)


class PathReportShapeTests(unittest.TestCase):
    def test_declared_tracked_paths_exist_on_disk(self):
        """A declared non-optional *tracked* path that does not exist is exactly
        the rot doctor must flag. Untracked machine-private inputs
        (deploy/.env, third-party assets) are hints only, so a clean clone must
        not go red for them."""
        reports = {}
        for label, (filename, folder) in BUILTIN_PRODUCTS.items():
            module = load(f"path_report_exists_{label.replace('-', '_')}", filename, folder)
            reports[label] = fetch_report(module, label)
        declared = {entry["path"] for entries in reports.values() for entry in entries}
        tracked = tracked_under(declared)
        for label, entries in reports.items():
            for entry in entries:
                if entry["optional"]:
                    continue
                if not is_tracked(entry["path"], tracked):
                    continue
                with self.subTest(tool=label, path=entry["path"]):
                    self.assertTrue(
                        (ROOT / entry["path"]).exists(),
                        f"{label} declares a missing tracked path: {entry['path']}")


class SharedSingleSourceHelperTests(unittest.TestCase):
    """_codegen + gen-build-hash single-source helpers (UT-3 / UT-8 building blocks)."""

    @classmethod
    def setUpClass(cls):
        cls.codegen = importlib.import_module("_codegen")

    def test_input_digest_is_order_independent_eol_normalized_and_8_hex(self):
        digest = getattr(self.codegen, "input_digest", None)
        self.assertIsNotNone(digest, "_codegen.input_digest() missing")
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            (root / "a.txt").write_bytes(b"alpha\r\nbeta\r\n")
            (root / "b.txt").write_bytes(b"gamma\n")

            first = digest(["b.txt", "a.txt"], root)
            second = digest(["a.txt", "b.txt"], root)
            self.assertEqual(first, second, "digest must be path-order independent")
            self.assertRegex(first, r"^[0-9a-f]{8}$")
            self.assertEqual(first, first.lower())

            # LF clone of the same logical content must produce the same digest.
            (root / "a.txt").write_bytes(b"alpha\nbeta\n")
            self.assertEqual(digest(["a.txt", "b.txt"], root), first,
                             "digest must be line-ending normalized")

            (root / "a.txt").write_bytes(b"alpha\nBETA\n")
            self.assertNotEqual(digest(["a.txt", "b.txt"], root), first)

            expected = hashlib.sha256(
                b"a.txt\x00alpha\nbeta\n" b"b.txt\x00gamma\n").hexdigest()[:8]
            self.assertEqual(first, expected,
                             "digest = sha256 over sorted 'rel\\0normalized content'")


if __name__ == "__main__":
    unittest.main()
