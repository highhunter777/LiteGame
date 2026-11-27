#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""服务端分层架构守卫：层目录准入 / 过渡棘轮 / 域登记 / 单向下行 / 出口单源 / 无归属容器。

规则（权威定义见 .workflow/active/server-arch-s1/plan.md「守卫（`server-arch.py`）」）：
  L1  层目录准入：仅 LAYERED 部署物判层，顶层只允许 Apps/Features/Core 与过渡目录
      Application/Diagnostics 及工程属性目录 Properties；**只判超纲，不判必需层缺失**。
  L1b 过渡目录棘轮：Application 的 .cs 数 <= 12、Diagnostics <= 6（只减不增；
      Properties/ 白名单放行，不计入棘轮）。
  L1c Features 一级登记表：只允许登记过的域目录（FEATURE_DOMAINS）。
  G1  单向下行：Core 不引用 Features/Apps，Features 不引用 Apps；
      检查新旧命名空间、ServerHost 和四个分层项目之间的直接 ProjectReference。
  G2  出口单源：Core/** 零 Console.；Features/** 除 Logging/Metrics 域外零 Console.。
  G3  无归属容器：Features/** 任意深度不得出现 Utils/Common/Helpers/Services 目录。

判定面是「剥掉注释与字符串后的文本」（单遍字符状态机，见 strip_code）：
注释/字符串/verbatim/插值/raw string 里的词不算引用；bin/obj/.vs/.dotnet 全层排除。

用法：
  python scripts/gate/server-arch.py                      # 判整个仓库
  python scripts/gate/server-arch.py --root <DIR>          # 判指定根（测试/临时树）
  python scripts/gate/server-arch.py --json out.json       # 违规清单落盘

退出码：0 通过；1 有违规；2 用法错误。
"""
import argparse
import json
import os
import re
import sys
from pathlib import Path
from xml.etree import ElementTree

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from _common import EXIT_FAIL, EXIT_OK, EXIT_USAGE, configure_stdio, info, repo_root  # noqa: E402
from _server_projects import (CORE_PROJECT, FEATURES_PROJECT, GAME_ROOM_PROJECT,  # noqa: E402
                              META_PROJECT, RETIRED_ROOM_PACKAGES)

TOOL = "quality/server-arch"

# ---------------------------------------------------------------- 规则数据（唯一判定来源）
# 只有登记在此的部署物参与分层规则判定；其余部署物不做 L1/G1/G2/G3。
# ---- 全局三层（B4 起）：Server/{Apps,Features,Core} 唯一一份，所有进程共用 ----
LAYER_ROOT = "Server"
LAYER_DIRS = ("Apps", "Features", "Core")

# Server/ 顶层除三层外的合法条目：工程文件与构建产物所在目录，不算层
NON_LAYER_DIRS = ("bin", "obj", ".vs", ".dotnet", "Properties")
SKIP_DIRS = frozenset({"bin", "obj", ".vs", ".dotnet"})

# 旧宿主目录可能保留未跟踪的构建产物，源码与部署工程不得回流。
TRANSITION_DIRS = {
    "RoomServer": 0,   # 旧房间服工程（搬 Apps/GameRoom）
    "MetaServer": 0,   # 旧局外服工程（搬 Apps/Meta）
    "ReplayTool": 999,   # 重放 CLI（独立部署物，见方案 §3.6，不搬三层）
}

# Apps/ 下的进程清单：新增进程须在此登记
APP_PROCESSES = frozenset({
    "GameRoom",   # 房间服：权威循环 + 快照/回溯/Ops
    "Meta",       # 局外服：Auth/Lobby/Profile + 持久化
    "LocalDev",   # 本地单进程组合入口，不作为生产部署物
})

# Features/ 下的一级能力域（严格准入：≥2 进程在用，或承载跨进程抽象件）
FEATURE_DOMAINS = frozenset({
    "Hosting", "Logging", "Metrics", "Actor",
    "Storage", "Access", "Diagnostics", "Contracts", "Room",
})

CONSOLE_OUTLETS = frozenset({"Logging", "Metrics"})  # Features 下允许 Console. 的域
FORBIDDEN_CONTAINERS = frozenset({"Utils", "Common", "Helpers", "Services"})

# G1 口径＝上层「类型名」零出现（不宣称抓得住无类型名的回调）。
# Core 不得见 Features/Apps 命名空间与宿主类型名；Features 不得见 Apps 命名空间与宿主类型名。
CORE_UPWARD = re.compile(r"\b(?:Server|RoomServer)\s*\.\s*(?:Features|Apps)\b|\b(?:GameRoomHost|ServerHost)\b")
# Apps 是顶层，理论上不该上行引用；保留判据占位（当前永不匹配），将来 Apps 内再分层时改这里。
APP_UPWARD = re.compile(r"(?!)")  # 永不匹配
FEATURE_UPWARD = re.compile(r"\b(?:Server|RoomServer)\s*\.\s*Apps\b|\b(?:GameRoomHost|ServerHost)\b")
PROJECT_LAYERS = {
    CORE_PROJECT: 0,
    FEATURES_PROJECT: 1,
    GAME_ROOM_PROJECT: 2,
    META_PROJECT: 2,
    "Server/Apps/LocalDev/LocalDev.csproj": 3,  # 仅组合入口可引用部署宿主
}
RETIRED_PROJECTS = ("Server/RoomServer/RoomServer.csproj", "Server/MetaServer/MetaServer.csproj")
CONSOLE_EXIT = re.compile(r"Console\.")

# Apps 面允许的「控制台基础设施调用形态」——逐条整调用匹配，不能只按成员名：
# Console.Error.WriteLine(...) 的成员名是 Error，按名字豁免会放过真正的日志调用。
CONSOLE_INFRA_PATTERNS = (
    re.compile(r"Console\.OutputEncoding\s*="),
    re.compile(r"Console\.SetOut\s*\("),
    re.compile(r"Console\.SetError\s*\("),
    re.compile(r"Console\.OpenStandardOutput\s*\("),
    re.compile(r"Console\.OpenStandardError\s*\("),
    re.compile(r"Console\.CancelKeyPress\s*\+="),
)

RULE_TEXT = {
    "L1": "顶层目录超纲（只允许 Apps/Features/Core + 过渡 Application/Diagnostics + Properties）",
    "L1b": "过渡目录 .cs 数超上限",
    "L1c": "一级子目录未登记（Apps 须为进程、Features 须为能力域）",
    "G1": "上行引用上层类型名（单向下行被破坏）",
    "G2": "出口不单源（Console. 只允许出现在 Features/Logging 与 Features/Metrics）",
    "G3": "无归属容器目录（Utils/Common/Helpers/Services）",
}


# ---------------------------------------------------------------- 剥注释与字符串
def strip_code(text: str) -> str:
    """单遍字符状态机：注释与字符串内容替换为空格，换行保留（行号不变）。

    覆盖 //、/* */、"…"、@"…"、$"…"、$@"…"/@$"…"、\"\"\"…\"\"\"（raw string）。
    字符串先于 `/` 判定：`"/*"`、`"//"` 这类文本不会被当成注释开头。
    """
    out = list(text)
    n = len(text)

    def blank(start: int, end: int) -> None:
        for k in range(start, min(end, n)):
            if out[k] != "\n":
                out[k] = " "

    i = 0
    while i < n:
        ch = text[i]
        if ch == "/" and i + 1 < n and text[i + 1] == "/":
            j = i
            while j < n and text[j] != "\n":
                j += 1
            blank(i, j)
            i = j
            continue
        if ch == "/" and i + 1 < n and text[i + 1] == "*":
            j = i + 2
            while j < n:
                if text[j] == "*" and j + 1 < n and text[j + 1] == "/":
                    j += 2
                    break
                j += 1
            blank(i, j)
            i = j
            continue
        if ch in ('"', "$", "@"):
            p = i
            while p < n and text[p] in ("$", "@"):
                p += 1
            if p < n and text[p] == '"':
                verbatim = "@" in text[i:p]
                if text.startswith('"""', p):
                    q = p + 3
                    while q < n and not text.startswith('"""', q):
                        q += 1
                    end = min(q + 3, n)
                elif verbatim:
                    q = p + 1
                    while q < n:
                        if text[q] == '"':
                            if q + 1 < n and text[q + 1] == '"':
                                q += 2
                                continue
                            q += 1
                            break
                        q += 1
                    end = q
                else:
                    q = p + 1
                    while q < n:
                        c = text[q]
                        if c == "\\":
                            q += 2
                            continue
                        if c == '"':
                            q += 1
                            break
                        if c == "\n":
                            break
                        q += 1
                    end = q
                blank(i, end)
                i = end
                continue
        i += 1
    return "".join(out)


def first_hit(text: str, pattern: re.Pattern):
    """返回首个命中的 (行号, 命中文本)；无命中返回 None。"""
    for lineno, line in enumerate(text.splitlines(), 1):
        m = pattern.search(line)
        if m:
            return lineno, m.group(0)
    return None


# ---------------------------------------------------------------- 文件遍历
def iter_cs_files(base: Path, root: Path):
    """产出 base 下所有 .cs 的 (abs_path, 仓库相对 posix 路径)，跳过构建产物目录。"""
    for dirpath, dirnames, filenames in os.walk(base):
        dirnames[:] = sorted(d for d in dirnames
                            if d not in SKIP_DIRS and not d.startswith("."))
        for name in sorted(filenames):
            if not name.endswith(".cs"):
                continue
            path = Path(dirpath) / name
            yield path, path.relative_to(root).as_posix()


def count_cs(base: Path) -> int:
    return sum(1 for _ in iter_cs_files(base, base))


def subdirs(path: Path):
    if not path.is_dir():
        return []
    return sorted(d for d in os.listdir(path)
                  if (path / d).is_dir() and d not in SKIP_DIRS and not d.startswith("."))


# ---------------------------------------------------------------- 判定
def violation(rule: str, file: str, line: int, detail: str = ""):
    return {"rule": rule, "file": file, "line": line,
            "message": detail or RULE_TEXT[rule]}


def check_layers(root: Path, items, stats) -> None:
    """L1：Server/ 顶层只允许 Apps/Features/Core（+ 工程/产物目录）。只报超纲，不报缺失。"""
    base = root / LAYER_ROOT
    if not base.is_dir():
        stats["missing"].append(LAYER_ROOT)
        return
    allowed = set(LAYER_DIRS) | set(NON_LAYER_DIRS) | set(TRANSITION_DIRS)
    for name in subdirs(base):
        if name in allowed:
            continue
        items.append(violation("L1", f"{LAYER_ROOT}/{name}", 0,
                               f"{RULE_TEXT['L1']}：{name}/ 不在准入表内"))
    # 过渡目录轮（B4 起表为空，逻辑保留）
    for name, limit in sorted(TRANSITION_DIRS.items()):
        count = count_cs(base / name)
        if count > limit:
            items.append(violation("L1b", f"{LAYER_ROOT}/{name}", 0,
                                   f"{RULE_TEXT['L1b']}（{count} > {limit}）"))


def check_layer_children(root: Path, items) -> None:
    """L1c：Apps/ 一级＝进程（须登记）；Features/ 一级＝能力域（须登记）。"""
    apps = root / LAYER_ROOT / "Apps"
    for name in subdirs(apps):
        if name not in APP_PROCESSES:
            items.append(violation("L1c", f"{LAYER_ROOT}/Apps/{name}", 0,
                                   f"{RULE_TEXT['L1c']}：进程 {name}/ 未在 APP_PROCESSES 登记"))

    features = root / LAYER_ROOT / "Features"
    for name in subdirs(features):
        if name in NON_LAYER_DIRS:
            continue          # Properties/ 是工程属性目录，不是能力域
        if name not in FEATURE_DOMAINS:
            items.append(violation("L1c", f"{LAYER_ROOT}/Features/{name}", 0,
                                   f"{RULE_TEXT['L1c']}：能力域 {name}/ 未在 FEATURE_DOMAINS 登记"))


def check_containers(root: Path, items) -> None:
    """G3：Features/ 与 Apps/ 任意深度不得出现无归属容器目录。"""
    for layer in ("Features", "Apps"):
        base = root / LAYER_ROOT / layer
        if not base.is_dir():
            continue
        for dirpath, dirnames, _ in os.walk(base):
            dirnames[:] = sorted(d for d in dirnames
                                 if d not in SKIP_DIRS and not d.startswith("."))
            rel = Path(dirpath).relative_to(root).as_posix()
            for name in dirnames:
                if name in FORBIDDEN_CONTAINERS:
                    items.append(violation("G3", f"{rel}/{name}", 0,
                                           f"{RULE_TEXT['G3']}：{name}/ 是无归属容器"))


def console_exit_outside_infra(text: str):
    """返回不在「控制台基础设施形态」内的首个 Console. 命中 (行号, 文本)。

    Apps 面只允许 OutputEncoding= / SetOut( / SetError( / OpenStandard*( / CancelKeyPress+=；
    其余（尤其 Console.WriteLine、Console.Error.WriteLine、Console.Out.WriteLine）一律视为日志输出。

    **按每次调用判定，不按整行**：同一行里混写基础设施调用与日志（如
    `Console.SetOut(null); Console.WriteLine("x");`）必须报 G2，否则可绕过。
    """
    for idx, line in enumerate(text.split("\n"), 1):
        for m in CONSOLE_EXIT.finditer(line):
            tail = line[m.start():]
            if any(p.match(tail) for p in CONSOLE_INFRA_PATTERNS):
                continue
            return idx, m.group(0)
    return None


def check_file(root: Path, path: Path, rel: str, deployment: str, items) -> None:
    """G1 / G2：按文件所在层判定单向下行与出口单源。"""
    tail = rel[len(deployment) + 1:] if rel.startswith(deployment + "/") else rel
    dirs = tail.split("/")[:-1]
    if not dirs:
        return
    layer = dirs[0]
    try:
        raw = path.read_text(encoding="utf-8-sig", errors="replace")
    except OSError as exc:  # 读不动不静默跳过：按违规暴露
        items.append(violation("G1", rel, 0, f"文件不可读：{exc}"))
        return
    text = strip_code(raw)

    if layer == "Core":
        hit = first_hit(text, CORE_UPWARD)
        if hit:
            items.append(violation("G1", rel, hit[0],
                                   f"{RULE_TEXT['G1']}：Core 出现 {hit[1]}"))
        hit = first_hit(text, CONSOLE_EXIT)
        if hit:
            items.append(violation("G2", rel, hit[0],
                                   f"{RULE_TEXT['G2']}：Core 出现 {hit[1]}"))
    elif layer == "Apps":
        hit = first_hit(text, APP_UPWARD)
        if hit:
            items.append(violation("G1", rel, hit[0],
                                   f"{RULE_TEXT['G1']}：Apps 出现 {hit[1]}"))
        hit = console_exit_outside_infra(text)
        if hit:
            items.append(violation("G2", rel, hit[0],
                                   f"{RULE_TEXT['G2']}：Apps 出现 {hit[1]}（非控制台基础设施调用）"))
    elif layer == "Features":
        hit = first_hit(text, FEATURE_UPWARD)
        if hit:
            items.append(violation("G1", rel, hit[0],
                                   f"{RULE_TEXT['G1']}：Features 出现 {hit[1]}"))
        domain = dirs[1] if len(dirs) > 1 else ""
        if domain not in CONSOLE_OUTLETS:
            hit = first_hit(text, CONSOLE_EXIT)
            if hit:
                items.append(violation("G2", rel, hit[0],
                                       f"{RULE_TEXT['G2']}：Features/{domain or '?'} 出现 {hit[1]}"))


def check_project_references(root: Path, items) -> None:
    for rel in RETIRED_PROJECTS:
        if (root / rel).is_file():
            items.append(violation("L1", rel, 0, "旧部署工程不得复活"))

    layers = {(root / rel).resolve(): layer for rel, layer in PROJECT_LAYERS.items()}
    replay_project = "Server/ReplayTool/ReplayTool.csproj"
    apps_root = (root / LAYER_ROOT / "Apps").resolve()
    projects = (*PROJECT_LAYERS, replay_project)
    for rel in projects:
        path = root / rel
        if not path.is_file():
            continue
        try:
            project = ElementTree.parse(path)
        except (OSError, ElementTree.ParseError) as exc:
            items.append(violation("G1", rel, 0, f"工程不可读：{exc}"))
            continue
        for ref in project.iter("PackageReference"):
            package = ref.get("Include", ref.get("Update", ""))
            if package.strip().lower() in RETIRED_ROOM_PACKAGES:
                items.append(violation("G1", rel, 0, f"不得引用退役房间包：{package}"))
        layer = PROJECT_LAYERS.get(rel)
        for ref in project.iter("ProjectReference"):
            include = ref.get("Include", "")
            for target in include.split(";"):
                dest = (path.parent / target.strip().replace("\\", "/")).resolve()
                if rel == replay_project and apps_root in dest.parents:
                    items.append(violation("G1", rel, 0, f"回放工具不得引用部署入口：{target}"))
                elif layer is not None and dest in layers and layers[dest] >= layer:
                    items.append(violation("G1", rel, 0,
                                           f"{RULE_TEXT['G1']}：ProjectReference {target}"))


def scan(root: Path):
    items, stats = [], {"files": 0, "missing": []}
    check_layers(root, items, stats)
    check_layer_children(root, items)
    check_containers(root, items)
    check_project_references(root, items)

    base = root / LAYER_ROOT
    if base.is_dir():
        for path, rel in iter_cs_files(base, root):
            stats["files"] += 1
            check_file(root, path, rel, LAYER_ROOT, items)

    items.sort(key=lambda item: (item["file"], item["rule"], item["line"]))
    return items, stats


def print_items(items, max_print: int) -> None:
    for item in items[:max_print]:
        where = item["file"] if item["line"] <= 0 else f"{item['file']}:{item['line']}"
        print(f"[{TOOL}] FAIL: {where} 违反 {item['rule']} — {item['message']}")
    if len(items) > max_print:
        print(f"[{TOOL}] ... {len(items) - max_print} more (use --json)")


def main(argv=None) -> int:
    configure_stdio()
    ap = argparse.ArgumentParser(
        description="服务端分层架构守卫（L1/L1b/L1c/G1/G2/G3）")
    ap.add_argument("--root", default=None, help="仓库根（默认当前仓库）")
    ap.add_argument("--json", default=None, help="违规清单落盘路径")
    ap.add_argument("--max-print", type=int, default=50, help="最多打印多少条违规")
    try:
        args = ap.parse_args(argv)
    except SystemExit as exc:  # argparse 的 --help 是 0，参数错误是 2
        return EXIT_OK if exc.code in (0, None) else EXIT_USAGE

    root = Path(args.root).resolve() if args.root else repo_root()
    items, stats = scan(root)

    if args.json:
        target = Path(args.json)
        if target.parent and not target.parent.exists():
            target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(json.dumps(items, ensure_ascii=False, indent=1) + "\n",
                          encoding="utf-8", newline="\n")

    for deployment in stats["missing"]:
        info(TOOL, f"跳过缺失部署物 {deployment}（不判必需层缺失）")

    if items:
        print_items(items, args.max_print)
        info(TOOL, f"FAILED: {stats['files']} file(s) scanned, {len(items)} violation(s)")
        return EXIT_FAIL

    info(TOOL, f"OK: {stats['files']} file(s) scanned, 0 violation")
    return EXIT_OK


if __name__ == "__main__":
    sys.exit(main())
