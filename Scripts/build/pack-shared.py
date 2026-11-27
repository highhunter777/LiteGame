#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""共享包打包：把服务端与 Unity 共编的库打成 NuGet 包，落 LocalPackages/。

包的集合与顺序见 _server_projects.SHARED_PACKAGE_PROJECTS（下游依赖上游）。

版本单源：SharedPackages.props 的 <LiteGameSharedVersion>；PackageId 写在各自 csproj（命令行 -p:PackageId
会让含 ProjectReference 的工程在 restore 阶段报 "Ambiguous project name"）。
客户端不受影响：Unity 仍按 asmdef 编同一份源码（双轨），本脚本只服务 dotnet 侧消费。

用法：
    python scripts/build/pack-shared.py            # 打包 + 校验
    python scripts/build/pack-shared.py --check    # 只校验 feed 里的包版本与源单源一致
"""
from __future__ import annotations

import argparse
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path
from xml.etree import ElementTree

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from _common import repo_root  # noqa: E402
from _server_projects import SHARED_PACKAGE_PROJECTS  # noqa: E402

ROOT = repo_root()
FEED = ROOT / "BuildOut" / "LocalPackages"
PROPS = ROOT / "SharedPackages.props"


def read_version() -> str:
    text = PROPS.read_text(encoding="utf-8-sig")
    m = re.search(r"<LiteGameSharedVersion>([^<]+)</LiteGameSharedVersion>", text)
    if not m:
        raise SystemExit("SharedPackages.props 缺少 <LiteGameSharedVersion>")
    return m.group(1).strip()


def dotnet() -> str:
    exe = shutil.which("dotnet")
    if not exe:
        raise SystemExit("dotnet 不在 PATH")
    return exe


def pack(version: str, configuration: str) -> None:
    FEED.mkdir(parents=True, exist_ok=True)
    exe = dotnet()
    for package_id, rel in SHARED_PACKAGE_PROJECTS:
        project = ROOT / rel
        if not project.exists():
            raise SystemExit(f"缺工程：{rel}")
        print(f"[pack] {package_id} {version} <- {rel}")
        proc = subprocess.run(
            [
                exe, "pack", str(project),
                "--configuration", configuration,
                "--nologo",
                f"-p:Version={version}",
                f"-p:PackageOutputPath={FEED}",
                "--verbosity", "minimal",
            ],
            cwd=str(ROOT),
        )
        if proc.returncode != 0:
            raise SystemExit(f"打包失败：{package_id}（exit {proc.returncode}）")
    purge_nuget_cache(version)
    print(f"[pack] 完成：{len(SHARED_PACKAGE_PROJECTS)} 个包 -> {FEED}")


def newest_source(rel: str) -> float:
    """Return the latest timestamp from the project, shared props and linked sources."""
    project = ROOT / rel
    base = project.parent
    props = next(directory / "Directory.Build.props" for directory in project.parents
                 if (directory / "Directory.Build.props").is_file())
    newest = max(project.stat().st_mtime, props.stat().st_mtime, PROPS.stat().st_mtime)
    for dp, dn, fns in os.walk(base):
        dn[:] = [name for name in dn if name not in {'.dotnet', 'obj', 'bin'}]
        for f in fns:
            if f.endswith(('.cs', '.csproj', '.props', '.proto')):
                newest = max(newest, os.path.getmtime(os.path.join(dp, f)))
    for item in ElementTree.parse(project).iter("Compile"):
        include = item.get("Include")
        if include:
            for source in base.glob(include.replace("\\", "/")):
                newest = max(newest, source.stat().st_mtime)
    return newest


def purge_nuget_cache(version: str) -> None:
    """同版本号重打包后，NuGet 全局包目录里的旧解压件不会自动刷新——不清理就会用到旧 DLL。"""
    base = Path(os.environ.get("NUGET_PACKAGES") or (Path.home() / ".nuget" / "packages"))
    for package_id, _ in SHARED_PACKAGE_PROJECTS:
        target = base / package_id.lower() / version
        if target.is_dir():
            shutil.rmtree(target, ignore_errors=True)
            print(f"[pack] 清理 NuGet 缓存 {target}")


def check(version: str) -> int:
    if not FEED.exists():
        print(f"[pack] feed 不存在：{FEED}（先运行 python scripts/build/pack-shared.py）")
        return 1
    problems = []
    for package_id, rel in SHARED_PACKAGE_PROJECTS:
        if not (ROOT / rel).is_file():
            problems.append(f"缺工程：{rel}")
            continue
        nupkg = FEED / f"{package_id}.{version}.nupkg"
        if not nupkg.is_file():
            problems.append(f"缺包 {package_id} {version}")
            continue
        src = newest_source(rel)
        if src > nupkg.stat().st_mtime:
            problems.append(f"{package_id} 落后于源码（{nupkg.name} 比源旧）")
    if problems:
        print("[pack] 过期：")
        for p in problems:
            print("  -", p)
        return 1
    print(f"[pack] OK：{len(SHARED_PACKAGE_PROJECTS)} 个包均为 {version}")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="共享包打包 / 校验")
    parser.add_argument("--check", action="store_true", help="只校验 feed 与源单源版本一致")
    parser.add_argument("--ensure", action="store_true", help="缺包或版本过期时才重新打包（门禁/CI 用）")
    parser.add_argument("--configuration", default="Release")
    args = parser.parse_args()

    version = read_version()
    if args.check:
        return check(version)
    if args.ensure:
        if check(version) == 0:
            return 0
        print("[pack] feed 缺件或过期 → 重新打包")
    pack(version, args.configuration)
    return check(version)


if __name__ == "__main__":
    sys.exit(main())
