# -*- coding: utf-8 -*-
"""Deploy the cloud MetaServer (build-hash -> publish -> tar -> stop -> upload -> start -> /ready)."""

import argparse
import os
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from _common import EXIT_OK, configure_stdio, fail, info, repo_root  # noqa: E402
from _server_projects import META_PROJECT, assembly_name  # noqa: E402
sys.path.insert(0, str(Path(__file__).resolve().parent))
from _ssh_host import resolve_ssh_host  # noqa: E402
from _remote import ensure_remote_ready, run_remote_checked  # noqa: E402


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description="Deploy the cloud MetaServer")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--skip-publish", action="store_true")
    parser.add_argument("--ssh-host", default="")
    return parser.parse_args(argv)


def run_checked(command, label):
    result = subprocess.run(command)
    if result.returncode != 0:
        raise RuntimeError(f"{label} failed (exit {result.returncode})")


def main(argv=None):
    configure_stdio()
    args = parse_args(argv)
    repo = Path(args.project_path).resolve() if args.project_path else repo_root()
    server_root = repo / "BuildOut" / "Builds" / "win-server"
    meta_dir = server_root / "meta"
    tgz = server_root / "meta.tgz"
    project = repo / META_PROJECT

    try:
        run_checked(
            [sys.executable, str(repo / "Scripts/codegen/toolbox.py"), "build-hash", "--check"],
            "check shared & meta build hashes",
        )
        if not args.skip_publish:
            info("deploy/meta", "确保共享包 feed（BuildOut/LocalPackages/）...")
            run_checked(
                [sys.executable, str(repo / "Scripts/build/pack-shared.py"), "--ensure"],
                "pack shared packages",
            )
            info("deploy/meta", "dotnet publish（win-x64 自包含）...")
            run_checked(
                [
                    "dotnet", "publish", str(project),
                    "-c", "Release", "-r", "win-x64", "--self-contained", "true",
                    "-o", str(meta_dir), "--nologo", "-v", "q",
                ],
                "dotnet publish",
            )

        apphost = f"{assembly_name(project)}.exe"
        if not all((meta_dir / name).is_file() for name in (apphost, f"{assembly_name(project)}.dll")):
            return fail("deploy/meta", f"{meta_dir} 缺现行 win-x64 发布产物；请重新发布 Meta")

        ssh_host = args.ssh_host.strip() or resolve_ssh_host()
        info("deploy/meta", "打包 meta.tgz ...")
        server_root.mkdir(parents=True, exist_ok=True)
        tar_exe = Path(os.environ.get("SystemRoot", r"C:\Windows")) / "System32" / "tar.exe"
        tar = str(tar_exe) if tar_exe.is_file() else "tar"
        run_checked([tar, "-czf", str(tgz), "-C", str(server_root), "meta"], "tar meta")

        ensure_remote_ready(ssh_host)

        info("deploy/meta", "停服 ...")
        run_remote_checked(ssh_host, "meta-stop", label="stop meta service")

        info("deploy/meta", "上传产物 ...")
        run_checked(["scp", "-q", str(tgz), f"{ssh_host}:C:/litegame/meta.tgz"], "scp meta")

        info("deploy/meta", "解压并起服 ...")
        run_remote_checked(ssh_host, "meta-start", label="start meta service")
        info("deploy/meta", "完成：判据 = task=Running + process=RUNNING + ready=200")
        return EXIT_OK
    except RuntimeError as exc:
        return fail("deploy/meta", str(exc))


if __name__ == "__main__":
    sys.exit(main())
