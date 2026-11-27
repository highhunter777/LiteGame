# -*- coding: utf-8 -*-
"""Local test chain: machine-private keys + Meta/RoomServer launch/status."""

import argparse
import base64
import json
import os
import re
import socket
import subprocess
import sys
import urllib.request
from pathlib import Path
from urllib.parse import urlsplit

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "codegen"))
from _codegen import load_module  # noqa: E402
from _common import EXIT_FAIL, EXIT_OK, configure_stdio, fail, info, repo_root  # noqa: E402
from _server_projects import GAME_ROOM_PROJECT, META_PROJECT, assembly_name  # noqa: E402

# The client constant path comes from gen-build-hash.shared_out_file (single
# source); local-chain never keeps its own copy of the BuildHash location.
GEN_BUILD_HASH = load_module("gen-build-hash")

DEFAULT_ROOM_ID = "lobby-default"
KEYS = ("ENVELOPE_PSK", "AUTH_SIGNING_KEY", "LOBBY_INSTANCE_KEY", "LOBBY_TICKET_KEY", "SETTLEMENT_KEY")


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description="Local test chain", epilog="Commands: init, meta, room, up, status, keys")
    parser.add_argument("command", nargs="?", default="")
    parser.add_argument("--force", action="store_true")
    return parser.parse_args(argv)


def new_key32():
    return base64.b64encode(os.urandom(32)).decode("ascii")


def read_env(path):
    data = {}
    if not path.is_file():
        return data
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        text = line.strip()
        if not text or text.startswith("#") or "=" not in text:
            continue
        key, value = text.split("=", 1)
        data[key.strip()] = value.strip()
    return data


def get_config(env_file):
    if not env_file.is_file():
        raise RuntimeError("deploy/.env not found - run: local-chain.py init")
    return read_env(env_file)


def write_deploy_args(path, envelope_key, meta_url):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(f"-envelope.key={envelope_key}\n-meta.url={meta_url}\n", encoding="utf-8")
    info("env/local-chain", f"deploy.args written: {path} (editor/exe zero-arg startup)")


def start_console(root, args, env=None):
    flags = subprocess.CREATE_NEW_CONSOLE if sys.platform == "win32" else 0
    subprocess.Popen(args, cwd=root, env=env, creationflags=flags)


def ensure_shared_packages(root):
    result = subprocess.run([sys.executable, str(root / "Scripts/build/pack-shared.py"), "--ensure"], cwd=root)
    if result.returncode != 0:
        raise RuntimeError(f"shared package preparation failed (exit {result.returncode})")


def invoke_init(root, env_file, deploy_args, force):
    if env_file.is_file() and not force:
        info("env/local-chain", "deploy/.env already exists (keep machine keys). Re-run with --force to regenerate.")
    else:
        lines = [
            "# machine-private local chain keys - never commit",
            f"ENVELOPE_PSK={new_key32()}",
            f"AUTH_SIGNING_KEY={new_key32()}",
            f"LOBBY_INSTANCE_KEY={new_key32()}",
            f"LOBBY_TICKET_KEY={new_key32()}",
            f"SETTLEMENT_KEY={new_key32()}",
            "# --- machine endpoints/paths (edit to taste) ---",
            "META_BIND=http://127.0.0.1:5000",
            "META_URL=http://127.0.0.1:5000",
            "# 局域网联测把上面两处改成 0.0.0.0 与本机 LAN IP，并置下面为 true",
            "META_ALLOW_NON_LOOPBACK_HTTP=false",
            "MONGO_CONNECTION=mongodb://localhost:27017",
            "MONGO_DB=metadb",
            "ROOM_CONFIG=Config/roomserver.json",
            "ROOM_PORT=17777",
            f"LOBBY_DEFAULT_ROOM_ID={DEFAULT_ROOM_ID}",
        ]
        env_file.parent.mkdir(parents=True, exist_ok=True)
        env_file.write_text("\r\n".join(lines) + "\r\n", encoding="utf-8", newline="")
        info("env/local-chain", f"deploy/.env written: {env_file}")
    cfg = read_env(env_file)
    write_deploy_args(deploy_args, cfg.get("ENVELOPE_PSK", ""), cfg.get("META_URL", ""))
    info("env/local-chain", "Full chain ready-to-run: local-chain.py up (needs local MongoDB)")


def is_truthy(value):
    """deploy/.env 布尔位：接受 1/true/yes/on（大小写不敏感），其余为 False。"""
    return str(value).strip().lower() in ("1", "true", "yes", "on")


def convert_meta_appsettings(cfg, out_path):
    room_id = cfg.get("LOBBY_DEFAULT_ROOM_ID") or DEFAULT_ROOM_ID
    payload = {
        "Meta": {
            "BindAddress": cfg.get("META_BIND", ""),
            "MongoConnectionString": cfg.get("MONGO_CONNECTION", ""),
            "MongoDatabaseName": cfg.get("MONGO_DB", ""),
            "AuthSigningKeyBase64": cfg.get("AUTH_SIGNING_KEY", ""),
            "LobbyInstanceKeyBase64": cfg.get("LOBBY_INSTANCE_KEY", ""),
            "LobbyTicketKeyBase64": cfg.get("LOBBY_TICKET_KEY", ""),
            "LobbyTicketKeyId": "l1",
            "LobbyTicketAudience": "lobby",
            "LobbyDefaultRoomId": room_id,
            "SettlementInstanceKeyBase64": cfg.get("SETTLEMENT_KEY", ""),
            "EnableSampleEndpoints": False,
            # 局域网联测：META_BIND 绑非回环地址时 MetaConfig 会拒启（要求 TLS）。
            # 本机联测走受信内网，由 deploy/.env 的 META_ALLOW_NON_LOOPBACK_HTTP 显式豁免。
            "AllowNonLoopbackHttp": is_truthy(cfg.get("META_ALLOW_NON_LOOPBACK_HTTP", "")),
        }
    }
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(payload, indent=2), encoding="utf-8")


def meta_appsettings_path(root):
    """Meta 运行期配置写面（bin 产物旁）——构建启动与仅写配置两条入口共用同一处。"""
    return (root / META_PROJECT).parent / "bin/Debug/net8.0/appsettings.json"


def invoke_meta_config(root, env_file):
    """只把 deploy/.env 转写进 bin appsettings（不构建、不起进程）。

    GUI 面板各自起进程时用它取配置，避免面板另抄一份 schema——
    漏字段的后果是服务起得来但功能拒答（缺 LobbyDefaultRoomId 时 join-ticket 空房号 400）。
    """
    cfg = get_config(env_file)
    out = meta_appsettings_path(root)
    convert_meta_appsettings(cfg, out)
    info("env/local-chain", f"meta appsettings written: {out}")
    info("env/local-chain", "persistence ON - make sure local MongoDB is running" if cfg.get("MONGO_CONNECTION") else "persistence OFF (Mongo empty in deploy/.env)")


def invoke_meta(root, env_file):
    cfg = get_config(env_file)
    ensure_shared_packages(root)
    project = root / META_PROJECT
    info("env/local-chain", "building MetaServer...")
    result = subprocess.run(["dotnet", "build", str(project), "--nologo", "-v", "q"], cwd=root)
    if result.returncode != 0:
        raise RuntimeError(f"MetaServer build failed (exit {result.returncode})")
    convert_meta_appsettings(cfg, meta_appsettings_path(root))
    info("env/local-chain", "keys applied to bin appsettings.json")
    info("env/local-chain", "persistence ON - make sure local MongoDB is running" if cfg.get("MONGO_CONNECTION") else "persistence OFF (Mongo empty in deploy/.env)")
    start_console(root, ["dotnet", "run", "--no-build", "--project", str(project)])
    info("env/local-chain", "MetaServer starting in new window")


def invoke_room(root, env_file):
    cfg = get_config(env_file)
    ensure_shared_packages(root)
    ticket = cfg.get("LOBBY_TICKET_KEY", "")
    env = dict(os.environ, LITENET_SECURE_ENVELOPE_KEY=cfg.get("ENVELOPE_PSK", ""),
               LITENET_TICKET_KEY=f"l1:{ticket}" if ticket else "",
               LITENET_LOBBY_INSTANCE_KEY=cfg.get("LOBBY_INSTANCE_KEY", ""),
               LITENET_SETTLEMENT_INSTANCE_KEY=cfg.get("SETTLEMENT_KEY", ""))
    start_console(root, ["dotnet", "run", "--project", str(root / GAME_ROOM_PROJECT), "--",
                         "--config", cfg.get("ROOM_CONFIG", "Config/roomserver.json"),
                         "--port", cfg.get("ROOM_PORT", "17777")], env)
    info("env/local-chain", "RoomServer starting in new window; with ticket key configured F9 join is rejected - use login page")


def invoke_keys(cfg):
    for name in (*KEYS, "META_BIND", "META_URL", "MONGO_CONNECTION"):
        print(f"{name:<28} {'(set)' if cfg.get(name) else '(missing)'}")
    for name in ("MONGO_DB", "ROOM_CONFIG", "ROOM_PORT"):
        print(f"{name:<28} {cfg.get(name, '')}")
    print(f"{'LOBBY_DEFAULT_ROOM_ID':<28} {cfg.get('LOBBY_DEFAULT_ROOM_ID') or DEFAULT_ROOM_ID + ' (default)'}")


def path_report():
    """The generated constant this status consumer reads (repo-relative POSIX)."""
    return [{"path": GEN_BUILD_HASH.SHARED_OUT_REL, "kind": "input"}]


def build_hash(root):
    path = Path(GEN_BUILD_HASH.shared_out_file(root))
    if not path.is_file():
        return "(BuildHash.g.cs missing)"
    match = re.search(r'public const string Value = "([0-9a-f]{16})"', path.read_text(encoding="utf-8", errors="replace"))
    return match.group(1) if match else "(BuildHash.g.cs parse failed)"


def tcp_reachable(host, port, timeout=0.5):
    try:
        with socket.create_connection((host, port), timeout=timeout):
            return True
    except OSError:
        return False


def tasklist(name):
    try:
        result = subprocess.run(["tasklist", "/FI", f"IMAGENAME eq {name}", "/NH"], capture_output=True, text=True, encoding="utf-8", errors="replace")
    except OSError:
        return False
    return name in (result.stdout or "")


def invoke_status(root, env_file, deploy_args):
    cfg = get_config(env_file)
    info("env/local-chain", "status")
    info("env/local-chain", "== shared identity ==")
    print(f"BuildHash (client+server, from BuildHash.g.cs) : {build_hash(root)}")
    info("env/local-chain", "== MetaServer ==")
    bind = cfg.get("META_BIND", "")
    live = False
    try:
        with urllib.request.urlopen(f"{bind}/live", timeout=2) as response:
            live = response.status == 200
    except Exception:
        pass
    meta_exe = f"{assembly_name(root / META_PROJECT)}.exe"
    state = "RUNNING (/live 200)" if live else "process alive but /live not answering" if tasklist(meta_exe) else "not running"
    print(f"process /live : {state}")
    mongo = cfg.get("MONGO_CONNECTION", "")
    if mongo:
        state = "configured (TCP probe unavailable for this URI)"
        try:
            parsed = urlsplit(mongo)
            if parsed.scheme == "mongodb" and parsed.hostname and "," not in parsed.netloc.rsplit("@", 1)[-1]:
                state = "TCP reachable" if tcp_reachable(parsed.hostname, parsed.port or 27017) else "NOT reachable"
        except ValueError:
            pass
        print(f"Mongo        : {state}")
    else:
        print("Mongo        : persistence OFF (MongoConnectionString empty)")
    info("env/local-chain", "== RoomServer ==")
    room_port = int(cfg.get("ROOM_PORT", "17777"))
    try:
        netstat = subprocess.run(["netstat", "-ano", "-p", "udp"], capture_output=True, text=True, encoding="utf-8", errors="replace").stdout
    except OSError:
        netstat = ""
    bound = f":{room_port}" in netstat
    room_exe = f"{assembly_name(root / GAME_ROOM_PROJECT)}.exe"
    room_state = f"RUNNING (UDP {room_port} bound)" if bound else "process alive but port not bound" if tasklist(room_exe) else "not running"
    print(f"process /UDP  : {room_state}  [UDP {room_port}]")
    print(f"envelope      : {'PSK set (secure channel on)' if cfg.get('ENVELOPE_PSK') else 'PSK MISSING - server would refuse to start'}")
    print(f"ticket gate   : {'ticket keys exist -> full chain (F9 test join REJECTED)' if cfg.get('LOBBY_TICKET_KEY') else 'no ticket keys -> F9 test join allowed (prototype)'}")
    info("env/local-chain", "== client (baked) ==")
    print("deploy.args   : present" if deploy_args.is_file() else "deploy.args   : not baked (run init)")
    info("env/local-chain", "== keys ==")
    invoke_keys(cfg)


def show_usage():
    info("env/local-chain", "Usage: local-chain.py <init|meta|meta-config|room|up|status|keys> [--force]")
    print("  init   write deploy/.env (5 keys) + editor deploy.args")
    print("  meta   start MetaServer (keys from deploy/.env)")
    print("  meta-config  write bin appsettings only (no build, no process)")
    print("  room   start RoomServer (keys from deploy/.env)")
    print("  up     meta + room")
    print("  status client/server environment overview")
    print("  keys   masked key summary")


def main(argv=None):
    configure_stdio()
    args = parse_args(argv)
    root = repo_root()
    env_file = root / "deploy" / ".env"
    deploy_args = root / "Assets" / "StreamingAssets" / "deploy.args"
    try:
        if not args.command:
            show_usage()
            return EXIT_OK
        if args.command == "init":
            invoke_init(root, env_file, deploy_args, args.force)
        elif args.command == "meta":
            invoke_meta(root, env_file)
        elif args.command == "meta-config":
            invoke_meta_config(root, env_file)
        elif args.command == "room":
            invoke_room(root, env_file)
        elif args.command == "up":
            invoke_meta(root, env_file)
            invoke_room(root, env_file)
        elif args.command == "keys":
            info("env/local-chain", "keys:")
            invoke_keys(get_config(env_file))
        elif args.command == "status":
            invoke_status(root, env_file, deploy_args)
        else:
            fail("env/local-chain", f"unknown command: {args.command}")
            show_usage()
            return 2
        return EXIT_OK
    except RuntimeError as exc:
        return fail("env/local-chain", str(exc))


if __name__ == "__main__":
    sys.exit(main())
