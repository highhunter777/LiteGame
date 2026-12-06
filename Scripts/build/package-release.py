# -*- coding: utf-8 -*-
"""Package a direct-connect Windows release zip (no VPN / no per-tester config)."""

import argparse
import datetime
import re
import sys
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from _common import EXIT_OK, configure_stdio, fail, info, repo_root  # noqa: E402

SKIP_DIR_SUFFIXES = (
    "_BurstDebugInformation_DoNotShip",
    "_BackUpThisFolder_ButDontShipItWithYourGame",
)


def read_shared_build_hash(repo: Path) -> str:
    path = repo / "Packages/com.litegame.shared/Runtime/Protocol/BuildHash.g.cs"
    if not path.is_file():
        return "unknown"
    text = path.read_text(encoding="utf-8", errors="replace")
    m = re.search(r'Value\s*=\s*"([0-9a-fA-F]+)"', text)
    return m.group(1)[:8] if m else "unknown"


def find_game_exe(game_dir: Path) -> Path:
    exes = [
        p for p in game_dir.glob("*.exe")
        if not p.name.startswith("UnityCrashHandler")
    ]
    if not exes:
        raise RuntimeError(f"游戏构建目录缺少可执行文件：{game_dir}")
    return exes[0]


def update_deploy_args_text(existing: str, server_url: str, invite_code: str) -> str:
    lines = [ln.strip() for ln in existing.splitlines() if ln.strip()]
    def upsert(key: str, val: str):
        nonlocal lines
        if not val:
            return
        prefix = f"-{key}="
        lines = [ln for ln in lines if not ln.lower().startswith(prefix.lower())]
        lines.append(f"{prefix}{val}")
    upsert("meta.url", server_url.rstrip("/") if server_url else "")
    upsert("meta.invite", invite_code.strip() if invite_code else "")
    return ("\n".join(lines) + "\n") if lines else ""


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description="Package a direct-connect release zip for testers")
    parser.add_argument("--game-build", default="BuildOut/Builds/StandaloneWindows64-release")
    parser.add_argument("--out-dir", default="BuildOut/Dist")
    parser.add_argument("--name", default="")
    parser.add_argument("--server-url", default="", help="可选：覆盖 deploy.args 里的 -meta.url（公网须 https://）")
    parser.add_argument("--invite-code", default="", help="可选：写入 deploy.args 里的 -meta.invite")
    parser.add_argument("--allow-http", action="store_true", help="显式豁免非回环明文 http://（仅排障破窗）")
    parser.add_argument("--check-only", action="store_true")
    return parser.parse_args(argv)


def main(argv=None):
    configure_stdio()
    args = parse_args(argv)
    repo = repo_root()
    game_dir = Path(args.game_build)
    if not game_dir.is_absolute():
        game_dir = repo / game_dir
    out_dir = Path(args.out_dir)
    if not out_dir.is_absolute():
        out_dir = repo / out_dir

    try:
        if not game_dir.is_dir():
            return fail("build/package", f"构建目录不存在：{game_dir}")
        exe = find_game_exe(game_dir)
        data_dir = game_dir / f"{exe.stem}_Data"
        deploy_args_rel = Path(f"{exe.stem}_Data") / "StreamingAssets" / "deploy.args"
        deploy_args_abs = game_dir / deploy_args_rel

        existing_args = deploy_args_abs.read_text(encoding="utf-8") if deploy_args_abs.is_file() else ""
        server_url = args.server_url.strip()
        if not server_url and not existing_args:
            server_txt = repo / "Deploy" / "server.txt"
            if server_txt.is_file():
                server_url = server_txt.read_text(encoding="utf-8").strip().splitlines()[0].strip()

        final_args = update_deploy_args_text(existing_args, server_url, args.invite_code)
        if not final_args:
            return fail("build/package", "缺少公网 Meta 地址：请传入 --server-url 或在构建档位中烙入 deploy.args")
        m_url = re.search(r"(?im)^-meta\.url=(.+)$", final_args)
        effective_url = m_url.group(1).strip() if m_url else ""
        if effective_url.lower().startswith("http://") and not args.allow_http:
            if not re.match(r"^http://(127\.0\.0\.1|localhost)(:|/|$)", effective_url, re.I):
                return fail("build/package", f"公网直连包必须前置 HTTPS（当前为明文：{effective_url}）；确需破窗请加 --allow-http")

        stamp = datetime.datetime.now().strftime("%Y%m%d")
        build_hash = read_shared_build_hash(repo)
        pkg_name = args.name.strip() or f"LiteGame-{stamp}-{build_hash}"
        zip_path = out_dir / f"{pkg_name}.zip"

        info("build/package", f"源构建：{game_dir}（{exe.name}）")
        info("build/package", f"目标包：{zip_path}")
        if args.check_only:
            info("build/package", "check-only 通过（未写盘）")
            return EXIT_OK

        out_dir.mkdir(parents=True, exist_ok=True)
        count = 0
        with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
            for item in sorted(game_dir.rglob("*")):
                if not item.is_file():
                    continue
                rel = item.relative_to(game_dir)
                if any(part.endswith(SKIP_DIR_SUFFIXES) for part in rel.parts):
                    continue
                if rel == deploy_args_rel:
                    continue
                zf.write(item, arcname=(Path(pkg_name) / rel).as_posix())
                count += 1
            zf.writestr((Path(pkg_name) / deploy_args_rel).as_posix(), final_args.encode("utf-8"))
            count += 1

        size_mb = zip_path.stat().st_size / (1024 * 1024)
        info("build/package", f"完成：{zip_path}（{count} 文件，{size_mb:.1f} MB；解压即玩，无需 VPN）")
        return EXIT_OK
    except RuntimeError as exc:
        return fail("build/package", str(exc))


if __name__ == "__main__":
    sys.exit(main())
