# -*- coding: utf-8 -*-
"""`scripts/gate/server-arch.py` 架构守卫契约（B4 全局三层）：违规必红 / 误报陷阱必绿。

守卫是**文本扫描器**，唯一可靠的验证方式是「在临时树上注入违规，看它是否红」——
只信「脚本写出来了」会让扫描静默失效无法被发现（本仓库已有同类先例）。
因此每条用例都 `subprocess` 驱动**真实脚本**在 `tempfile.TemporaryDirectory()` 里跑，
不 import 被测模块：测试与实现不共享同一份错误假设。

被测结构（B4 起）：`Server/` 下唯一一份三层，所有进程共用——

  Server/Apps/<进程>/     一级＝登记进程（APP_PROCESSES：GameRoom / Meta）
  Server/Features/<域>/   一级＝登记能力域（FEATURE_DOMAINS：Hosting/Logging/Metrics/...）
  Server/Core/<机制>/     机制层，零出口、零上行

断言一律报**规则号 + 文件:行**，不只看退出码。
"""

import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GUARD = ROOT / "scripts" / "gate" / "server-arch.py"
LAYERED = "Server"

# ---------------------------------------------------------------- 临时树素材（全绿基线）

CLOCK_PORTS = """using System;

namespace RoomServer.Core.Clock
{
    /// <summary>单调时钟端口（纯端口：无出口、无下行引用）。</summary>
    public interface IMonotonicClock
    {
        long Timestamp { get; }
    }
}
"""

SERVER_LOOP = """using System;

namespace RoomServer.Features.Hosting
{
    public sealed class ServerLoop
    {
        public int TickRate { get; }

        public ServerLoop(Action pump, int tickRate = 60)
        {
            TickRate = tickRate;
        }
    }
}
"""

HOST_LOG = """namespace RoomServer.Features.Logging
{
    /// <summary>日志出口门面。</summary>
    public static class HostLog
    {
        public static void Info(string message)
        {
        }
    }
}
"""

METRICS_LISTENER = """using System;

namespace RoomServer.Features.Metrics
{
    public sealed class MetricsHttpListener : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
"""

GAMEROOM_ENTRY = """namespace RoomServer.Apps.GameRoom
{
    /// <summary>房间服入口（进程层：自身不出口，日志走 Features/Logging）。</summary>
    internal static class GameRoomEntry
    {
        internal static int Run()
        {
            return 0;
        }
    }
}
"""

META_ENTRY = """namespace RoomServer.Apps.Meta
{
    /// <summary>局外服入口（进程层）。</summary>
    internal static class MetaEntry
    {
        internal static int Run()
        {
            return 0;
        }
    }
}
"""


def src(root, rel, text):
    """在临时树里造一个源文件（父目录按需创建）。"""
    path = Path(root) / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8", newline="\n")
    return path


def make_layered_tree(root, apps=True):
    """合法全局三层：Server/Core/Clock + Server/Features/{Hosting,Logging,Metrics}
    + Server/Apps/{GameRoom,Meta}（apps=False 时省掉 Apps/，验「只判超纲不判缺失」）。"""
    src(root, f"{LAYERED}/Core/Clock/ClockPorts.cs", CLOCK_PORTS)
    src(root, f"{LAYERED}/Features/Hosting/ServerLoop.cs", SERVER_LOOP)
    src(root, f"{LAYERED}/Features/Logging/HostLog.cs", HOST_LOG)
    src(root, f"{LAYERED}/Features/Metrics/MetricsHttpListener.cs", METRICS_LISTENER)
    if apps:
        src(root, f"{LAYERED}/Apps/GameRoom/GameRoomEntry.cs", GAMEROOM_ENTRY)
        src(root, f"{LAYERED}/Apps/Meta/MetaEntry.cs", META_ENTRY)


# 6 类误报陷阱：全部落在 `Server/Core/**`（G1/G2 的扫描面），正确实现必须一条都不报。
TRAPS = {
    "行注释 // Console.": 'namespace RoomServer.Core.Clock\n{\n    internal static class TrapLine\n    {\n'
                        '        // Console.WriteLine("以前这么写过");\n'
                        '        // RoomServer.Features.Hosting.ServerLoop 与 ServerHost 都不该被读到\n'
                        '    }\n}\n',
    "块注释 /* RoomServer.Features */": '/* RoomServer.Features.Hosting.ServerLoop\n'
                                        '   Console.WriteLine("块注释里的引用不算引用")\n'
                                        '   ServerHost */\n'
                                        'namespace RoomServer.Core.Clock\n{\n'
                                        '    internal static class TrapBlock\n    {\n    }\n}\n',
    '字符串 "/*" 与 "//"': 'namespace RoomServer.Core.Clock\n{\n'
                          '    internal static class TrapStrings\n    {\n'
                          '        internal const string CommentOpen = "/*";\n'
                          '        internal const string CommentLine = "//";\n'
                          '        internal const string ExitText = "Console.WriteLine(\\"x\\")";\n'
                          '        internal const string UpText = "RoomServer.Apps.GameRoom";\n'
                          '    }\n}\n',
    'verbatim @"Console."': 'namespace RoomServer.Core.Clock\n{\n'
                           '    internal static class TrapVerbatim\n    {\n'
                           '        internal const string ExitText = @"Console.WriteLine(""x"");";\n'
                           '        internal const string UpText = @"RoomServer.Features.Hosting";\n'
                           '    }\n}\n',
    'interpolated $"…"': 'namespace RoomServer.Core.Clock\n{\n'
                        '    internal static class TrapInterpolated\n    {\n'
                        '        internal static string Exit(int x) => $"Console.{x}";\n'
                        '        internal static string ExitVerbatim(int x) => $@"Console.{x}";\n'
                        '    }\n}\n',
    'raw string """…"""': 'namespace RoomServer.Core.Clock\n{\n'
                         '    internal static class TrapRaw\n    {\n'
                         '        internal const string Text = """\n'
                         'ServerHost\nConsole.WriteLine\nRoomServer.Features.Hosting\n'
                         '""";\n'
                         '    }\n}\n',
}


class ServerArchGuardTests(unittest.TestCase):
    def require_script(self):
        if not GUARD.is_file():
            self.fail(f"架构守卫脚本缺失：{GUARD}（B1 要先落地 scripts/gate/server-arch.py）")

    def run_guard(self, root, *extra):
        return subprocess.run(
            [sys.executable, str(GUARD), "--root", str(root), *extra],
            cwd=str(ROOT),
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=180,
        )

    def run_clean(self, root):
        return self.run_guard(root)

    @staticmethod
    def output(result):
        return result.stdout + result.stderr

    def assert_violation(self, result, rule, where=None, count=1):
        """断言：退出码 1 + 至少一条 `违反 <规则号>` + 定位（文件或 文件:行）+ 条数精确。"""
        output = self.output(result)
        self.assertEqual(1, result.returncode, output)
        self.assertIn(f"违反 {rule} ", output, output)
        if where:
            self.assertIn(where, output, output)
        hits = [line for line in output.splitlines() if "违反 " in line]
        self.assertEqual(count, len(hits), f"期望 {count} 条违规，实际：\n{output}")
        return hits

    def assert_clean(self, result, why=""):
        output = self.output(result)
        self.assertEqual(0, result.returncode, f"{why}\n{output}")
        self.assertNotIn("FAIL", output, f"{why}\n{output}")
        self.assertNotIn("违反", output, f"{why}\n{output}")

    # ---- 1) 合法三层布局：exit 0（且 bin/obj/.vs/.dotnet 不参与扫描）----

    def test_legal_three_layer_layout_passes(self):
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            clean = self.run_clean(root)
            self.assert_clean(clean, "合法全局三层布局被误判")

            # 构建产物/工程目录（bin/obj/.vs/.dotnet，任意层级）里的同名违规不得被算作违规
            src(root, f"{LAYERED}/Core/obj/Generated.cs",
                'namespace RoomServer.Core.obj\n{\n    internal static class Gen\n    {\n'
                '        internal static void P() => Console.WriteLine("gen");\n    }\n}\n')
            src(root, f"{LAYERED}/obj/Debug/Copy.cs", 'internal static class Copy { }\n')
            src(root, f"{LAYERED}/bin/Release/Copy.cs", 'internal static class Copy2 { }\n')
            src(root, f"{LAYERED}/.vs/cache/Copy.cs", 'internal static class Copy3 { }\n')
            src(root, f"{LAYERED}/.dotnet/cache/Copy.cs", 'internal static class Copy4 { }\n')
            # Apps/ 下未登记进程名也不该把构建产物当进程判 L1c
            src(root, f"{LAYERED}/Apps/bin/Skip.cs", 'internal static class SkipBin { }\n')
            noisy = self.run_guard(root)
        self.assert_clean(noisy, "构建产物目录被纳入判定")

    # ---- 2) Core → Features 类型名：G1 ----

    def test_core_referencing_features_reports_g1(self):
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            src(root, f"{LAYERED}/Core/Clock/ClockReader.cs",
                'namespace RoomServer.Core.Clock\n{\n    internal sealed class ClockReader\n    {\n'
                '        private readonly RoomServer.Features.Hosting.ServerLoop _loop = null;\n'
                '    }\n}\n')
            result = self.run_guard(root)
        hits = self.assert_violation(result, "G1", f"{LAYERED}/Core/Clock/ClockReader.cs:5")
        self.assertNotIn("G2", hits[0])

    # ---- 3) Features → Apps 类型名：G1 ----

    def test_features_referencing_bare_host_type_reports_g1(self):
        """Features 直接引用宿主类型名（不经 RoomServer.Apps. 限定）也必须报 G1。

        代码评审发现：原实现 FEATURE_UPWARD 只匹配 `RoomServer.Apps.`，
        裸 `ServerHost` 漏报——这正是「命名空间环」会悄悄长回来的口子。
        """
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            src(root, f"{LAYERED}/Features/Hosting/HostPump.cs",
                'namespace RoomServer.Features.Hosting\n{\n    internal sealed class HostPump\n    {\n'
                '        private readonly RoomServer.ServerHost _host = null;\n'
                '    }\n}\n')
            result = self.run_guard(root)
        self.assert_violation(result, "G1", f"{LAYERED}/Features/Hosting/HostPump.cs:5")

    # ---- 4) Apps 面日志级 Console：G2 ----

    def test_apps_console_infra_on_same_line_does_not_whitelist_log(self):
        """同一行里混写「基础设施调用 + 日志」必须报 G2。

        守卫若按「整行」判定，只要该行出现 Console.SetOut( 之类的白名单调用，
        同行所有 Console. 都会被放行 —— 日志可以借此绕过 G2。本用例钉住「按每次调用判定」。
        """
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            src(root, f"{LAYERED}/Apps/GameRoom/Boot.cs",
                'namespace RoomServer.Apps.GameRoom\n{\n    internal static class Boot\n    {\n'
                '        internal static void Run()\n        {\n'
                '            System.Console.SetOut(null); System.Console.WriteLine("真日志");\n'
                '        }\n    }\n}\n')
            result = self.run_guard(root)
        self.assertEqual(1, result.returncode, self.output(result))
        self.assertIn("G2", self.output(result))

    # ---- 5) Core 出现 Console.：G2 ----

    # ---- 6) Features 非 Logging/Metrics 域出现 Console.：G2 ----

    def test_features_non_logging_console_reports_g2(self):
        """Realtime 是登记域（不报 L1c），但不是出口域 ⇒ 只报 G2。"""
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            src(root, f"{LAYERED}/Features/Realtime/RealtimePump.cs",
                'namespace RoomServer.Features.Realtime\n{\n    internal static class RealtimePump\n    {\n'
                '        internal static void Shout() => Console.WriteLine("Realtime 域不该自己出口");\n'
                '    }\n}\n')
            result = self.run_guard(root)
        self.assert_violation(result, "G2", f"{LAYERED}/Features/Realtime/RealtimePump.cs:5")

    # ---- 7) Features/<域>/Utils：G3 无归属容器 ----

    def test_features_utils_dir_reports_g3(self):
        """`Features/Utils` 同时越两条线：G3（无归属容器）与 L1c（Utils 非登记域）。"""
        self.require_script()
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            src(root, f"{LAYERED}/Features/Utils/Misc.cs",
                'namespace RoomServer.Features.Utils\n{\n    internal static class Misc\n    {\n    }\n}\n')
            result = self.run_guard(root)
        output = self.output(result)
        self.assert_violation(result, "G3", f"{LAYERED}/Features/Utils", count=2)
        self.assertIn("L1c", output, output)

    # ---- 7b) Apps/<进程>/…/Utils：G3（任意深度）----

    # ---- 8) Server/ 顶层非三层目录：L1 ----

    # ---- 9) Apps/Features 一级未登记：L1c ----

    def test_unregistered_process_and_domain_report_l1c(self):
        """L1c 两个方向：Apps 一级必须是登记进程，Features 一级必须是登记能力域。"""
        self.require_script()

        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            src(root, f"{LAYERED}/Apps/UnknownProc/X.cs",
                'namespace RoomServer.Apps.UnknownProc\n{\n    internal static class X\n    {\n    }\n}\n')
            unknown_proc = self.run_guard(root)
        self.assert_violation(unknown_proc, "L1c", f"{LAYERED}/Apps/UnknownProc")
        self.assertIn("APP_PROCESSES", self.output(unknown_proc))

        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            make_layered_tree(root)
            src(root, f"{LAYERED}/Features/UnknownDomain/X.cs",
                'namespace RoomServer.Features.UnknownDomain\n{\n    internal static class X\n    {\n    }\n}\n')
            unknown_domain = self.run_guard(root)
        self.assert_violation(unknown_domain, "L1c", f"{LAYERED}/Features/UnknownDomain")
        self.assertIn("FEATURE_DOMAINS", self.output(unknown_domain))

    # ---- 10) 6 类误报陷阱：逐条独立绿 ----

    def test_false_positive_traps_all_pass(self):
        self.require_script()
        for label, text in TRAPS.items():
            with self.subTest(trap=label):
                with tempfile.TemporaryDirectory() as temp:
                    root = Path(temp)
                    make_layered_tree(root)
                    src(root, f"{LAYERED}/Core/Clock/Trap.cs", text)
                    result = self.run_guard(root)
                self.assert_clean(result, f"误报陷阱「{label}」被误判")

    # ---- 11) CLI 契约 + 正向不误报 ----


if __name__ == "__main__":
    unittest.main()
