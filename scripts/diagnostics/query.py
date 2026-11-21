#!/usr/bin/env python3
"""结构化日志检索（JSONL）。

用途：读客户端 `StructuredLogSink` 产出的 `log-*.jsonl`，按对局/席位/帧/标签/级别/时间/关键字过滤。
入口：`python scripts/logs/query.py <文件或目录> [过滤选项]`；目录默认读最新文件，`--all` 合并全部。
输出：默认表格（尾部 N 条）；`--json` 原样输出 JSON 行；`--stats` 只出汇总。
契约：0 成功（0 命中也是成功）；1 路径/文件不可用；2 用法错误（argparse）。
"""

import argparse
import json
import sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from _common import EXIT_OK, configure_stdio, fail, info, warn  # noqa: E402

TOOL = "logs/query"
LEVELS = {"info": 0, "warning": 1, "error": 2, "fatal": 3}


def parse_args(argv):
    parser = argparse.ArgumentParser(
        prog="logs/query.py",
        description="按关联字段检索结构化日志（JSONL）。",
    )
    parser.add_argument("path", help="日志文件或目录")
    parser.add_argument("--all", action="store_true", help="目录：合并全部 .jsonl（默认只读最新）")
    parser.add_argument("--match", help="对局 id 子串")
    parser.add_argument("--player", type=int, help="本地席位")
    parser.add_argument("--tag", action="append", default=[], help="标签（可重复；任一命中）")
    parser.add_argument("--level", choices=list(LEVELS), help="最低级别")
    parser.add_argument("--frame-min", type=int, dest="frame_min", help="逻辑帧下界（含）")
    parser.add_argument("--frame-max", type=int, dest="frame_max", help="逻辑帧上界（含）")
    parser.add_argument("--contains", help="消息子串（不区分大小写）")
    parser.add_argument("--since", help="时间下界（ISO 前缀，如 2026-10-21T15）")
    parser.add_argument("--limit", type=int, default=50, help="尾部条数（0 = 全部）")
    parser.add_argument("--json", action="store_true", help="输出 JSON 行（原样）")
    parser.add_argument("--stats", action="store_true", help="只出汇总")
    return parser.parse_args(argv)


def resolve_files(args):
    path = Path(args.path)
    if path.is_file():
        return [path]
    if path.is_dir():
        files = sorted(path.glob("*.jsonl"), key=lambda p: p.stat().st_mtime)
        if not files:
            return []
        return files if args.all else [files[-1]]
    return []


def level_of(obj):
    return LEVELS.get(str(obj.get("lvl", "")).lower(), 0)


def matches(obj, args):
    if args.match and args.match not in str(obj.get("mid", "")):
        return False
    if args.player is not None and obj.get("p") != args.player:
        return False
    if args.tag and str(obj.get("tag", "")) not in args.tag:
        return False
    if args.level and level_of(obj) < LEVELS[args.level]:
        return False
    frame = obj.get("f")
    if args.frame_min is not None and (not isinstance(frame, int) or frame < args.frame_min):
        return False
    if args.frame_max is not None and (not isinstance(frame, int) or frame > args.frame_max):
        return False
    if args.contains and args.contains.casefold() not in str(obj.get("msg", "")).casefold():
        return False
    if args.since and str(obj.get("ts", "")) < args.since:
        return False
    return True


def load_rows(files):
    rows = []
    malformed = 0
    for file in files:
        try:
            with file.open("r", encoding="utf-8", errors="replace") as handle:
                for line in handle:
                    line = line.strip()
                    if not line:
                        continue
                    try:
                        rows.append((json.loads(line), line))
                    except json.JSONDecodeError:
                        malformed += 1
        except OSError as exc:
            warn(TOOL, f"读取失败 {file}: {exc}")
    if malformed:
        warn(TOOL, f"跳过 {malformed} 行非法 JSON")
    return rows


def print_table(rows):
    header = f"{'time':23}  {'lvl':7}  {'tag':10}  {'match':6}  {'frame':>7}  {'p':>2}  msg"
    print(header)
    for obj, _ in rows:
        ts = str(obj.get("ts", ""))[:23]
        match = str(obj.get("mid", ""))
        short = match[-6:] if len(match) > 6 else match
        msg = str(obj.get("msg", "")).replace("\n", "\\n")
        if len(msg) > 100:
            msg = msg[:97] + "..."
        print(f"{ts:23}  {str(obj.get('lvl', '')):7}  {str(obj.get('tag', '')):10}  "
              f"{short:6}  {str(obj.get('f', 0)):>7}  {str(obj.get('p', -1)):>2}  {msg}")


def print_stats(rows):
    levels = Counter(str(obj.get("lvl", "")) for obj, _ in rows)
    tags = Counter(str(obj.get("tag", "")) for obj, _ in rows)
    matches = Counter(str(obj.get("mid", "")) for obj, _ in rows)
    info(TOOL, f"条数={len(rows)} 级别={dict(levels)}")
    info(TOOL, f"标签={dict(tags)}")
    if matches:
        info(TOOL, f"对局={dict(matches)}")


def main(argv):
    configure_stdio()
    args = parse_args(argv)
    files = resolve_files(args)
    if not files:
        return fail(TOOL, f"没有可读的 .jsonl：{args.path}")

    rows = [(obj, raw) for obj, raw in load_rows(files) if matches(obj, args)]
    if args.stats:
        print_stats(rows)
        return EXIT_OK
    if args.limit and args.limit > 0:
        rows = rows[-args.limit:]

    if args.json:
        for _, raw in rows:
            print(raw)
        # --json 契约：stdout 纯 JSON，摘要走 stderr
        print(f"[{TOOL}] {len(rows)} 条（文件 {len(files)} 个）", file=sys.stderr)
    else:
        print_table(rows)
        info(TOOL, f"{len(rows)} 条（文件 {len(files)} 个）")
    return EXIT_OK


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
