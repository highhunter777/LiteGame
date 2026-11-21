# -*- coding: utf-8 -*-
"""Lay out a candidate into the CDN layout and produce the signed envelope."""

import argparse
import base64
import hashlib
import re
import shutil
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from _common import EXIT_OK, configure_stdio, fail, info, repo_root  # noqa: E402
sys.path.insert(0, str(Path(__file__).resolve().parent))
from _local_cdn import load_config  # noqa: E402

DEFAULT_KEY = Path.home() / ".unitylib-content-signing" / "release-key-2026-09-26.xml"
DEFAULT_ANCHORS = "Assets/LiteGame/Bootstrap/Content/ContentTrustAnchors.cs"


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description="Publish a content candidate into the local/CDN layout")
    parser.add_argument("--content-dir", required=True)
    parser.add_argument("--cdn-root", default="")
    parser.add_argument("--release-id", default="rel-local-001")
    parser.add_argument("--revision", type=int, default=1)
    parser.add_argument("--expires-in-days", type=int, default=30)
    parser.add_argument("--bundle-source", default="")
    parser.add_argument("--config-path", default=None)
    parser.add_argument("--key-path", default=None)
    parser.add_argument("--anchors-cs", default=None)
    parser.add_argument("--key-id", default="release-key-2026-09-26")
    parser.add_argument("--platform", default="")
    parser.add_argument("--required-capability", action="append", default=[], help="候选要求的 Bridge 能力键（可重复）")
    return parser.parse_args(argv)


def esc(value):
    if value is None:
        return '""'
    text = str(value)
    text = text.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t")
    return '"' + text + '"'


def collect_entries(content_dir):
    root = Path(content_dir).resolve()
    entries = []
    skipped = 0
    for path in root.rglob("*"):
        if not path.is_file():
            continue
        relative = path.relative_to(root).as_posix()
        controlled = (
            relative.startswith("config/")
            or relative.startswith("bundle/")
        )
        if not controlled:
            skipped += 1
            continue
        data = path.read_bytes()
        entries.append(
            {
                "path": relative,
                "length": len(data),
                "sha256": hashlib.sha256(data).hexdigest(),
            }
        )
    entries.sort(key=lambda entry: entry["path"].casefold())
    return entries, skipped


def canonical_manifest(entries, release_id, revision, platform, created, expires, key_id,
                      required_capabilities=None):
    parts = [
        '{"SchemaVersion":1',
        ',"ReleaseId":',
        esc(release_id),
        ',"Revision":',
        str(int(revision)),
        ',"Platform":',
        esc(platform),
        ',"Channel":""',
        ',"Compatibility":{}',
        ',"Dependencies":[]',
        ',"RequiredCapabilities":[',
    ]
    for index, capability in enumerate(required_capabilities or []):
        if index:
            parts.append(",")
        parts.append(esc(capability))
    parts.extend(
        [
            "]",
            ',"Files":[',
        ]
    )
    for index, entry in enumerate(entries):
        if index:
            parts.append(",")
        parts.extend(
            [
                '{"Path":',
                esc(entry["path"]),
                ',"Length":',
                str(int(entry["length"])),
                ',"Sha256":',
                esc(entry["sha256"]),
                "}",
            ]
        )
    parts.extend(
        [
            "]",
            ',"CreatedAtUnix":',
            str(int(created)),
            ',"ExpiresAtUnix":',
            str(int(expires)),
            ',"KeyId":',
            esc(key_id),
            ',"Signature":""',
            ',"EffectWindow":0',
            ',"Revoked":false',
            ',"Note":""',
            "}",
        ]
    )
    return "".join(parts)


def _b64int(text):
    return int.from_bytes(base64.b64decode(text), "big")


def load_private_key(path):
    root = ET.fromstring(Path(path).read_text(encoding="utf-8"))
    required = ("Modulus", "Exponent", "P", "Q", "DP", "DQ", "InverseQ", "D")
    values = {}
    for name in required:
        node = root.find(name)
        if node is None or not node.text:
            raise ValueError(f"RSA key missing {name}: {path}")
        values[name] = _b64int(node.text)
    from cryptography.hazmat.primitives.asymmetric import rsa

    public = rsa.RSAPublicNumbers(values["Exponent"], values["Modulus"])
    private = rsa.RSAPrivateNumbers(
        values["P"], values["Q"], values["D"], values["DP"], values["DQ"], values["InverseQ"], public
    )
    return private.private_key()


def anchor_modulus(path):
    text = Path(path).read_text(encoding="utf-8")
    match = re.search(r'FromBase64String\("([^"]{100,})"\)', text)
    if not match:
        raise ValueError(f"cannot extract anchor modulus: {path}")
    return _b64int(match.group(1))


def sign_candidate(content, args):
    key_path = Path(args.key_path).resolve() if args.key_path else DEFAULT_KEY
    if not key_path.is_file():
        raise ValueError(f"private key missing: {key_path}")
    anchors = Path(args.anchors_cs).resolve() if args.anchors_cs else repo_root() / DEFAULT_ANCHORS
    if not anchors.is_file():
        raise ValueError(f"anchor table missing: {anchors}")

    entries, skipped = collect_entries(content)
    if not entries:
        raise ValueError(f"no controlled content in {content} (need config/** or bundle/**); skipped {skipped}")

    now = int(time.time())
    expires = now + int(args.expires_in_days) * 86400
    canonical = canonical_manifest(entries, args.release_id, args.revision, args.platform, now, expires,
                                    args.key_id, args.required_capability)
    canonical_bytes = canonical.encode("utf-8")

    try:
        from cryptography.hazmat.primitives import hashes
        from cryptography.hazmat.primitives.asymmetric import padding, rsa

        private_key = load_private_key(key_path)
        signature = private_key.sign(canonical_bytes, padding.PKCS1v15(), hashes.SHA256())
        public_key = rsa.RSAPublicNumbers(65537, anchor_modulus(anchors)).public_key()
        public_key.verify(signature, canonical_bytes, padding.PKCS1v15(), hashes.SHA256())
    except Exception as exc:
        raise ValueError(f"signing/self-check failed: {exc}") from exc

    envelope = '{"manifest":' + canonical + ',"signature":"' + base64.b64encode(signature).decode("ascii") + '"}'
    return envelope.encode("utf-8"), len(entries), skipped


def copy_tree_contents(source, destination, parent):
    target = destination.resolve()
    if (target != destination or target.parent != parent
            or target.is_relative_to(source) or source.is_relative_to(target)):
        raise ValueError(f"unsafe copy destination: {destination} (source: {source})")
    if destination.exists():
        shutil.rmtree(destination)
    shutil.copytree(source, destination)


def main(argv=None):
    configure_stdio()
    args = parse_args(argv)
    if args.release_id.casefold() == "candidate.json":
        return fail("content/publish-candidate", "release id is reserved for the CDN envelope: candidate.json")
    content = Path(args.content_dir).resolve()
    if not content.is_dir():
        return fail("content/publish-candidate", f"candidate dir missing: {content}")

    if args.bundle_source:
        bundle_source = Path(args.bundle_source).resolve()
        if not bundle_source.is_dir():
            return fail("content/publish-candidate", f"bundle source missing: {bundle_source}")
        bundle_dst = content / "bundle"
        try:
            copy_tree_contents(bundle_source, bundle_dst, content)
        except (OSError, ValueError) as exc:
            return fail("content/publish-candidate", str(exc))
        info("content/publish-candidate", f"bundle segment mirrored: {bundle_dst}")

    try:
        config = load_config(args.config_path)
    except (OSError, ValueError) as exc:
        return fail("content/publish-candidate", str(exc))
    cdn_root = Path(args.cdn_root) if args.cdn_root else config.directory
    if not cdn_root.is_absolute():
        cdn_root = repo_root() / cdn_root
    cdn_root = cdn_root.resolve()

    try:
        envelope, count, skipped = sign_candidate(content, args)
    except (OSError, ValueError) as exc:
        return fail("content/publish-candidate", str(exc))

    release_dir = cdn_root / args.release_id
    envelope_path = cdn_root / "candidate.json"
    try:
        copy_tree_contents(content, release_dir, cdn_root)
        envelope_path.write_bytes(envelope)
    except (OSError, ValueError) as exc:
        return fail("content/publish-candidate", str(exc))
    info("content/publish-candidate", f"files laid out: {release_dir}")
    info("content/publish-candidate", f"signed {count} entries (skipped {skipped}): {envelope_path}")

    print("")
    info("content/publish-candidate", f"publish done: {cdn_root}")
    info("content/publish-candidate", f"serve: python scripts/content/serve-cdn.py (config: {config.config_path})")
    info("content/publish-candidate", f"consume: Test.exe -content.cdnUrl=http://{config.bind}:{config.port}")
    return EXIT_OK


if __name__ == "__main__":
    sys.exit(main())
