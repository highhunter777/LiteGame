#!/usr/bin/env python3
"""将最新构建的 YooAsset DefaultPackage 产物同步到节点 A 静态 CDN（:8080）。"""

import argparse
import subprocess
import sys
import tarfile
import tempfile
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def find_latest_package_dir(platform: str, package: str) -> Path:
    base = ROOT / "Bundles" / platform / package
    if not base.is_dir():
        raise FileNotFoundError(f"未找到 YooAsset 输出目录：{base}")
    candidates = [
        p for p in base.iterdir()
        if p.is_dir() and p.name not in ("OutputCache", "Simulate")
        and any(p.glob("*.version"))
    ]
    if not candidates:
        raise FileNotFoundError(f"目录下无含 .version 的构建版本：{base}")
    candidates.sort(key=lambda p: p.stat().st_mtime, reverse=True)
    return candidates[0]


def main() -> int:
    parser = argparse.ArgumentParser(description="发布 YooAsset 热更包到云主机静态 CDN")
    parser.add_argument("--ssh-host", default="huawei")
    parser.add_argument("--remote-dir", default="/srv/stack/litegame/cdn/DefaultPackage")
    parser.add_argument("--verify-url", default="http://139.9.90.217:8080/DefaultPackage")
    parser.add_argument("--platform", default="StandaloneWindows64")
    parser.add_argument("--package", default="DefaultPackage")
    parser.add_argument("--source-dir", default="")
    args = parser.parse_args()

    src = Path(args.source_dir).resolve() if args.source_dir else find_latest_package_dir(args.platform, args.package)
    version_files = list(src.glob("*.version"))
    if not version_files:
        print(f"[publish-cdn] FAILED: 缺少 .version 文件：{src}", file=sys.stderr)
        return 1

    all_files = [p for p in src.iterdir() if p.is_file() and not p.name.endswith(".report") and not p.name.endswith(".json")]
    probe = subprocess.run(
        ["ssh", "-o", "ConnectTimeout=15", args.ssh_host, f"mkdir -p '{args.remote_dir}' && ls -1 '{args.remote_dir}'"],
        capture_output=True,
        text=True,
        check=False,
    )
    existing = set(probe.stdout.splitlines()) if probe.returncode == 0 else set()
    files = [
        f for f in all_files
        if f.name.endswith(".version") or f.name.endswith(".bytes") or f.name.endswith(".hash") or f.name not in existing
    ]
    print(f"[publish-cdn] 源目录：{src}（总计 {len(all_files)} 个，增量上传 {len(files)} 个）")

    with tempfile.NamedTemporaryFile(suffix=".tar.gz", delete=False) as tmp:
        tar_path = Path(tmp.name)

    try:
        with tarfile.open(tar_path, "w:gz") as tf:
            for f in files:
                tf.add(f, arcname=f.name)

        remote_cmd = (
            f"mkdir -p '{args.remote_dir}' && "
            f"tar -xzf - -C '{args.remote_dir}' && "
            f"chmod -R a+rX '{args.remote_dir}'"
        )
        with tar_path.open("rb") as fh:
            res = subprocess.run(
                ["ssh", "-o", "ConnectTimeout=15", args.ssh_host, remote_cmd],
                stdin=fh,
                check=False,
            )
        if res.returncode != 0:
            print(f"[publish-cdn] FAILED: ssh 上传失败 exit={res.returncode}", file=sys.stderr)
            return res.returncode
    finally:
        tar_path.unlink(missing_ok=True)

    ver_name = version_files[0].name
    expected_ver = version_files[0].read_text(encoding="utf-8").strip()
    check_url = f"{args.verify_url.rstrip('/')}/{ver_name}"
    actual_ver = urllib.request.urlopen(check_url, timeout=10).read().decode("utf-8").strip()
    if actual_ver != expected_ver:
        print(f"[publish-cdn] FAILED: 远端版本不匹配 expected={expected_ver} actual={actual_ver}", file=sys.stderr)
        return 1

    print(f"[publish-cdn] OK: {check_url} => {actual_ver}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
