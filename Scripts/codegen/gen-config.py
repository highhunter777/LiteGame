# -*- coding: utf-8 -*-
"""Project Config/*.json into deploy/ and BuildProfiles/."""

import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from _common import EXIT_FAIL, EXIT_OK, repo_root  # noqa: E402

CONFIG_PROJECTIONS = {
    "Config/roomserver.deploy.json": {
        "container": "deploy/roomserver.container.json",
        "windows": "deploy/roomserver.windows.json",
    },
    "Config/windows-build.profiles.json": {
        "development": "BuildProfiles/windows-x64.json",
        "next-verify": "BuildProfiles/windows-x64-next-verify.json",
        "release": "BuildProfiles/windows-x64-release.json",
    },
}


def _merge(shared, overrides):
    result = dict(shared)
    for key, value in overrides.items():
        if isinstance(result.get(key), dict) and isinstance(value, dict):
            result[key] = _merge(result[key], value)
        else:
            result[key] = value
    return result


def projected_configs(root):
    for source, outputs in CONFIG_PROJECTIONS.items():
        data = json.loads((root / source).read_text(encoding="utf-8"))
        shared, profiles = data["shared"], data["profiles"]
        for name, output in outputs.items():
            config = _merge(shared, profiles[name])
            text = json.dumps(
                {"$comment": f"Generated from {source} ({name}); do not edit.", **config},
                indent=2,
                ensure_ascii=False,
            ) + "\n"
            yield output, text


def main(argv=None):
    parser = argparse.ArgumentParser(description="Generate deploy and build profile configs")
    parser.add_argument("--check", action="store_true", help="Fail if generated outputs are stale")
    args = parser.parse_args(argv)
    root = repo_root()
    stale = []
    for rel, expected in projected_configs(root):
        path = root / rel
        current = path.read_text(encoding="utf-8") if path.is_file() else None
        if current != expected:
            if args.check:
                stale.append(rel)
            else:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text(expected, encoding="utf-8", newline="\n")
                print(f"[gen-config] wrote {rel}")
    if stale:
        print(f"[gen-config] STALE: {', '.join(stale)}", file=sys.stderr)
        return EXIT_FAIL
    print("[gen-config] OK")
    return EXIT_OK


if __name__ == "__main__":
    sys.exit(main())
