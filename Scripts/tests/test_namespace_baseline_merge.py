# -*- coding: utf-8 -*-
"""`scripts/gate/namespace-path.py --merge-baseline` 契约（B1）：并入不删。

背景：HEAD 基线 854 条 / 实算 182 条，差 672 条是**已合法解决**的条目。若用
`--update-baseline`（按现状重写、只允许缩小）重采，这 672 条历史记录会**静默消失**，
日后同型违规重新出现时基线挡不住。`--merge-baseline` 的语义是**并集**：
旧条目一条不删 + 当前扫描新增条目并入。

同时钉住 `--update-baseline` 的「只缩小」语义**未被改动**（拒绝新增、接受缩小）。

做法：在 `tempfile.TemporaryDirectory()` 里造一套最小假仓库（`Assets/LiteGame/**` 几个
`.cs` + `arch/namespace-path-baseline.json`），用 `--root <tmp>` 驱动**真实脚本**。
不复制生产脚本——复制的副本不能证明仓库里那份被改对。
"""

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "Scripts" / "gate" / "namespace-path.py"
BASELINE_REL = Path("Config") / "namespace-path-baseline.json"

# 当前树里真实存在的两个违规文件（命名空间与目录不逐段相等）
LIVE_A = "Assets/LiteGame/Live/Alpha.cs"
LIVE_B = "Assets/LiteGame/Live/Beta.cs"
# 旧基线里有、当前树里已不存在（= 已合法解决，合并后必须仍在文件里）
RESOLVED_C = "Assets/LiteGame/Gone/Gamma.cs"
RESOLVED_D = "Assets/LiteGame/Gone/Delta.cs"


def src(root, rel, text):
    path = Path(root) / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8", newline="\n")
    return path


def ns_item(rel, expected, actual):
    return {"kind": "namespace", "file": rel, "expected": expected, "actual": actual}


def key(item):
    return (item["kind"], item["file"])


class NamespaceBaselineMergeTests(unittest.TestCase):
    def require_script(self):
        if not SCRIPT.is_file():
            self.fail(f"命名空间守卫脚本缺失：{SCRIPT}")

    def run_script(self, root, *extra):
        return subprocess.run(
            [sys.executable, str(SCRIPT), "--root", str(root), *extra],
            cwd=str(ROOT),
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=180,
        )

    @staticmethod
    def output(result):
        return result.stdout + result.stderr

    def make_repo(self, temp):
        """最小假仓库：两个**现存**违规 + 基线里四条（两条已解决）。"""
        root = Path(temp)
        src(root, LIVE_A, "namespace LiteGame.WrongA\n{\n    internal sealed class Alpha\n    {\n    }\n}\n")
        src(root, LIVE_B, "namespace LiteGame.WrongB\n{\n    internal sealed class Beta\n    {\n    }\n}\n")
        baseline = {
            "rule": "AR1 路径 = 命名空间",
            "guard": "python scripts/gate/namespace-path.py",
            "generator": "python scripts/gate/namespace-path.py --update-baseline",
            "version": 1,
            "generatedAt": "2026-01-01T00:00:00+08:00",
            "gitHead": None,
            "dirty": None,
            "scope": ["Assets/LiteGame", "Assets/LiteTesting", "Assets/Tests",
                      "Assets/LiteFramework", "Packages/com.litegame.shared/Runtime/Sim",
                      "Packages/com.litegame.shared/Runtime/Net",
                      "Packages/com.litegame.shared/Runtime/Protocol",
                      "Packages/com.litegame.shared/Runtime/Codec",
                      "Packages/com.litegame.shared/Editor"],
            "counts": {"filesScanned": 4, "total": 4,
                       "namespace": 4, "no-namespace": 0,
                       "dir-name": 0, "path-segment": 0},
            "items": [
                # 与当前扫描重叠（同一条违规仍在）
                ns_item(LIVE_A, "LiteGame.Live", "LiteGame.WrongA"),
                # 已合法解决：当前树里文件已不存在
                ns_item(RESOLVED_C, "LiteGame.Gone", "LiteGame.LegacyC"),
                ns_item(RESOLVED_D, "LiteGame.Gone", "LiteGame.LegacyD"),
                # 与当前扫描重叠的第二条
                ns_item(LIVE_B, "LiteGame.Live", "LiteGame.WrongB"),
            ],
        }
        src(root, BASELINE_REL.as_posix(), json.dumps(baseline, ensure_ascii=False, indent=1) + "\n")
        return root

    def read_baseline(self, root):
        return json.loads((Path(root) / BASELINE_REL).read_text(encoding="utf-8"))

    # ---- 1) 并集语义：旧 4 条（2 重叠 + 2 已解决）+ 1 条新增 = 5 条 ----

    def test_merge_is_union_and_keeps_resolved_entries(self):
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = self.make_repo(temp)

            # 先确认脚本确实扫到了那两条现存违规（否则下面的「合并」是空操作，用例会假绿）
            probe_json = Path(temp) / "probe.json"
            probe = self.run_script(root, "--all", "--strict", "--json", str(probe_json))
            self.assertEqual(1, probe.returncode, self.output(probe))
            probed = json.loads(probe_json.read_text(encoding="utf-8"))
            self.assertEqual({("namespace", LIVE_A), ("namespace", LIVE_B)},
                             {key(item) for item in probed},
                             f"假仓库未产生预期的 2 条违规：{probed}")

            src(root, "Assets/LiteGame/Live/Fresh.cs",
                "namespace LiteGame.WrongFresh\n{\n    internal sealed class Fresh\n    {\n    }\n}\n")

            merged = self.run_script(root, "--merge-baseline")
            self.assertEqual(0, merged.returncode, self.output(merged))
            payload = self.read_baseline(root)

        items = payload["items"]
        keys = {key(item) for item in items}
        self.assertEqual(4 + 1, len(items), f"并集应为 5 条：{sorted(keys)}")
        self.assertIn(("namespace", LIVE_A), keys)          # 重叠项仍在
        self.assertIn(("namespace", LIVE_B), keys)          # 重叠项仍在
        self.assertIn(("namespace", "Assets/LiteGame/Live/Fresh.cs"), keys)   # 新增项并入
        self.assertIn(("namespace", RESOLVED_C), keys)      # 已解决项不得删
        self.assertIn(("namespace", RESOLVED_D), keys)      # 已解决项不得删

    # ---- 2) 已解决条目（旧有、新无）不得删除 ----

    # ---- 3) 合并后 old ⊆ new 且 --update-baseline 的「只缩小」语义未变 ----

    def test_after_merge_old_subset_new_and_update_baseline_still_shrinks_only(self):
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = self.make_repo(temp)
            old_keys = {key(item) for item in self.read_baseline(root)["items"]}

            merged = self.run_script(root, "--merge-baseline")
            self.assertEqual(0, merged.returncode, self.output(merged))
            merged_keys = {key(item) for item in self.read_baseline(root)["items"]}
            self.assertTrue(old_keys.issubset(merged_keys),
                            f"合并后 old ⊄ new，丢失：{sorted(old_keys - merged_keys)}")

            # (a) --update-baseline 在「当前扫描 ⊆ 基线」时仍接受（缩小合法）
            shrink = self.run_script(root, "--update-baseline")
            self.assertEqual(0, shrink.returncode, self.output(shrink))
            shrunk_keys = {key(item) for item in self.read_baseline(root)["items"]}
            self.assertEqual({("namespace", LIVE_A), ("namespace", LIVE_B)}, shrunk_keys,
                             "「只缩小」应把基线收紧到当前扫描集合（这正是 --merge-baseline 要避免的丢历史形态）")

            # (b) 出现基线外新违规时仍必须拒绝（只允许缩小，不许扩大）
            src(root, "Assets/LiteGame/Live/Brand.cs",
                "namespace LiteGame.WrongBrand\n{\n    internal sealed class Brand\n    {\n    }\n}\n")
            refuse = self.run_script(root, "--update-baseline")
            self.assertEqual(1, refuse.returncode, self.output(refuse))
            self.assertIn("REFUS", self.output(refuse))


if __name__ == "__main__":
    unittest.main()
