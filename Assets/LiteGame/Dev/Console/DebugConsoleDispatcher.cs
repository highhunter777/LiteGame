#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using System.Text;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Hosting.Diagnostics;
using LiteGame.Dev.Cheats;
using LiteGame.Dev.Kernel;
using LiteGame.Dev.Tunables;
using LiteGame.Dev.UI.Hud;
using LiteProtocol.Diagnostics;
using UnityEngine;

namespace LiteGame.Dev.Console
{
    /// <summary>
    /// 运行期控制台命令路由与输出格式化器：纯派发逻辑，不持 MonoBehaviour、热键或 UI 宿主。
    /// </summary>
    internal sealed class DebugConsoleDispatcher
    {
        private const string RequestUsage = "request <enter|exit>";

        private readonly Action<string> _append;
        private readonly Action _clear;
        private readonly Func<DevHud> _findHud;
        private readonly Func<AssemblyReport> _findAssemblyReport;
        private readonly Dictionary<string, string> _statsBuffer = new Dictionary<string, string>(32);

        public DebugConsoleDispatcher(Action<string> append, Action clear,
            Func<DevHud> findHud = null, Func<AssemblyReport> findAssemblyReport = null)
        {
            _append = append ?? throw new ArgumentNullException(nameof(append));
            _clear = clear ?? throw new ArgumentNullException(nameof(clear));
            _findHud = findHud;
            _findAssemblyReport = findAssemblyReport;
        }

        public void Execute(DebugKernel kernel, string line)
        {
            if (!DebugConsoleCommand.TryParse(line, out string verb, out string[] args)) return;
            _append("> " + line);

            if (kernel == null)
            {
                AppendError("调试内核未装配（非开发包或装配失败）");
                return;
            }

            try
            {
                Dispatch(kernel, verb, args);
            }
            catch (Exception ex)
            {
                AppendError(ex.GetType().Name + ": " + ex.Message);
            }
        }

        private void Dispatch(DebugKernel kernel, string verb, string[] args)
        {
            switch (verb)
            {
                case "help":
                    AppendHelp();
                    break;
                case "commands":
                    AppendCommands(kernel);
                    break;
                case "run":
                    if (!Require(args, 1, "run <命令名>")) break;
                    if (kernel.TryExecute(args[0], out CommandResult result, out string executeError))
                        _append(result.Ok ? $"OK：{result.Detail}" : $"拒绝（{result.Reason}）：{result.Detail}");
                    else
                        AppendError(executeError);
                    break;
                case "audit":
                    AppendAudit(kernel, TakeCount(args, 8));
                    break;
                case "options":
                    AppendOptions(kernel);
                    break;
                case "option":
                    if (!Require(args, 2, "option <Id> <on|off>")) break;
                    if (!TryParseBool(args[1], out bool value)) { AppendError("值需为 on/off/true/false/1/0"); break; }
                    if (kernel.TrySetOption(args[0], value, out string optionError, clientOnly: true))
                        _append($"{args[0]} = {(value ? "开" : "关")}");
                    else
                        AppendError(optionError);
                    break;
                case "stats":
                    AppendStats(kernel, args.Length > 0 ? args[0] : null);
                    break;
                case "log":
                    AppendLogs(kernel, TakeCount(args, 10));
                    break;
                case "diag":
                    AppendDiag(kernel, TakeCount(args, 8));
                    break;
                case "battle":
                    AppendBattle(kernel);
                    break;
                case "assembly":
                    AppendAssembly();
                    break;
                case "tune":
                    DispatchTune(kernel, args);
                    break;
                case "request":
                    if (!Require(args, 1, RequestUsage)) break;
                    Request(kernel, args[0]);
                    break;
                case "weak":
                    if (!Require(args, 1, "weak <none|lan|mobile|lossy>")) break;
                    if (kernel.TrySetWeakNetPreset(args[0], out string weakError))
                        _append("weak = " + args[0]);
                    else
                        AppendError(weakError);
                    break;
                case "net":
                    DispatchNet(kernel, args);
                    break;
                case "hud":
                    DispatchHud(args);
                    break;
                case "undo":
                    _append(kernel.Undo() ? "Undo 已执行" : "无可撤销命令");
                    break;
                case "redo":
                    _append(kernel.Redo() ? "Redo 已执行" : "无可重做命令");
                    break;
                case "clear":
                    _clear();
                    break;
                default:
                    AppendError($"未知命令：{verb}（help 查看）");
                    break;
            }
        }

        private void AppendHelp()
        {
            _append("help                       本帮助");
            _append("commands                   列出已注册命令");
            _append("run <命令名>               执行无参命令（类型名或唯一后缀）");
            _append("audit [n]                  最近审计（默认 8）");
            _append("options                    客户端作弊与调试开关与当前值");
            _append("option <Id> <on|off>       设置客户端作弊与调试开关");
            _append("stats [模块名]             模块统计列表/单模块读数");
            _append("log [n]                    最近日志（默认 10）");
            _append("diag [n]                   DiagTrace（默认 8）");
            _append("battle                     对局诊断描述");
            _append("assembly                   装配地图（真实构造顺序）");
            _append("tune                       列出可调参数（或 tune list [scope]）");
            _append("tune <id>                  查看单项当前值/默认值/范围");
            _append("tune <id> <value>          设置数值或 on/off");
            _append("tune <id> reset            复位单项；tune resetall 复位全部");
            _append("weak <none|lan|mobile|lossy> 切换弱网预设");
            _append("net                        会话网络状态（相位/RTT/丢包/弱网）");
            _append("net drop                   强制断线（断后自动重连）");
            _append("net reconnect              强制重连（仅 SuspectedLost 有效）");
            _append("net auto on|off            抑制/恢复自动重连（抑制后断线停在 SuspectedLost）");
            _append("hud stats                  模块 Stats 段白名单（开/关）");
            _append("hud stats on|off <模块名>   按需显隐单个模块段");
            _append("hud stats all|none         全部显示/全部隐藏");
            _append(RequestUsage.PadRight(27) + "进入或退出本地测试");
            _append("undo / redo                命令撤销/重做");
            _append("clear                      清空输出");
            _append("F3 / Esc                   关闭控制台");
        }

        private void AppendCommands(DebugKernel kernel)
        {
            IReadOnlyList<CommandInfo> commands = kernel.Commands;
            if (commands.Count == 0) { _append("(无注册命令)"); return; }
            for (int i = 0; i < commands.Count; i++)
            {
                CommandInfo info = commands[i];
                bool parameterless = info.CommandType.GetConstructor(Type.EmptyTypes) != null;
                string prefix = info.GmOnly ? "[DEV] " : "";
                string hint = parameterless ? "" : " [需参数]";
                _append($"{prefix}{info.CommandType.Name}{hint}  {info.Description}");
            }
        }

        private void AppendAudit(DebugKernel kernel, int count)
        {
            IReadOnlyList<CommandAuditEntry> audit = kernel.Audit;
            if (audit.Count == 0) { _append("(无审计)"); return; }
            int from = Mathf.Max(0, audit.Count - count);
            for (int i = from; i < audit.Count; i++)
            {
                CommandAuditEntry entry = audit[i];
                _append($"#{entry.Seq} {entry.CommandType?.Name} {(entry.Ok ? "OK" : "拒:" + entry.Reason)} {entry.Detail}");
            }
        }

        private void AppendOptions(DebugKernel kernel)
        {
            IReadOnlyList<TestModeOptions.Info> options = kernel.Options;
            for (int i = 0; i < options.Count; i++)
            {
                TestModeOptions.Info option = options[i];
                _append($"{option.Id} = {(kernel.GetOption(option.Id) ? "开" : "关")}  {option.Label}");
            }
        }

        private void AppendStats(DebugKernel kernel, string statsName)
        {
            if (string.IsNullOrEmpty(statsName))
            {
                IReadOnlyList<IModuleStats> stats = kernel.Stats;
                if (stats.Count == 0) { _append("(无统计模块)"); return; }
                for (int i = 0; i < stats.Count; i++) _append(stats[i].StatsName);
                return;
            }

            if (!kernel.TrySnapshotStats(statsName, _statsBuffer, out string error))
            {
                AppendError(error);
                return;
            }
            _append("── " + statsName + " ──");
            foreach (KeyValuePair<string, string> pair in _statsBuffer)
                _append("  " + pair.Key + ": " + pair.Value);
        }

        private void AppendLogs(DebugKernel kernel, int count)
        {
            IReadOnlyList<LogEntry> logs = kernel.RecentLogs;
            if (logs.Count == 0) { _append("(无日志)"); return; }
            int from = Mathf.Max(0, logs.Count - Mathf.Clamp(count, 1, 32));
            for (int i = from; i < logs.Count; i++)
            {
                LogEntry entry = logs[i];
                _append($"[{entry.Level}][{entry.Tag}] {entry.Message}");
            }
        }

        private void AppendDiag(DebugKernel kernel, int count)
        {
            IReadOnlyList<DiagEvent> diag = kernel.RecentDiag;
            if (diag.Count == 0) { _append("(无 DiagTrace)"); return; }
            int from = Mathf.Max(0, diag.Count - count);
            for (int i = from; i < diag.Count; i++) _append(DiagTrace.Line(diag[i]));
        }

        private void AppendBattle(DebugKernel kernel)
        {
            string[] lines = kernel.DescribeBattle();
            if (lines.Length == 0) { _append("(无对局)"); return; }
            for (int i = 0; i < lines.Length; i++) _append(lines[i]);
        }

        private void AppendAssembly()
        {
            AssemblyReport report = _findAssemblyReport != null ? _findAssemblyReport() : null;
            if (report == null) { AppendError("装配报告未就绪（未完成装配或当前场景不含引导件）"); return; }
            string[] lines = report.ToText().Split('\n');
            for (int i = 0; i < lines.Length; i++) _append(lines[i]);
        }

        private void Request(DebugKernel kernel, string action)
        {
            switch (action)
            {
                case "enter": kernel.RequestEnterTestMode(); _append("已请求进入本地测试"); break;
                case "exit": kernel.RequestExitTestMode(); _append("已请求退出本地测试"); break;
                default: AppendError("用法：" + RequestUsage); break;
            }
        }

        private void DispatchNet(DebugKernel kernel, string[] args)
        {
            if (args == null || args.Length == 0)
            {
                if (kernel.Network == null) { AppendError("网络调试未装配"); return; }
                var sb = new StringBuilder(160);
                kernel.Network.AppendLines(sb);
                _append(sb.ToString());
                return;
            }

            string action = args[0];
            if (string.Equals(action, "auto", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Length < 2)
                {
                    _append("自动重连抑制 = " + (kernel.Network != null && kernel.Network.SuppressAutoReconnect ? "开" : "关"));
                    return;
                }
                if (!TryParseBool(args[1], out bool suppressed)) { AppendError("值需为 on/off/true/false/1/0"); return; }
                _append(kernel.TrySetSuppressAutoReconnect(suppressed, out string autoError)
                    ? "自动重连 = " + (suppressed ? "抑制（断线后停住）" : "恢复")
                    : "拒绝：" + autoError);
                return;
            }
            if (string.Equals(action, "drop", StringComparison.OrdinalIgnoreCase))
            {
                _append(kernel.TryForceDisconnect(out string error) ? "已断线（等待自动重连）" : "拒绝：" + error);
                return;
            }
            if (string.Equals(action, "reconnect", StringComparison.OrdinalIgnoreCase))
            {
                _append(kernel.TryBeginReconnect(out string error) ? "已发起重连" : "拒绝：" + error);
                return;
            }
            AppendError("net 参数需为 auto on|off / drop / reconnect（留空看状态）");
        }

        private void DispatchHud(string[] args)
        {
            if (args == null || args.Length == 0
                || !string.Equals(args[0], "stats", StringComparison.OrdinalIgnoreCase))
            {
                AppendError("hud stats [on|off <模块名>|all|none]");
                return;
            }

            DevHud hud = _findHud != null ? _findHud() : null;
            if (hud == null) { AppendError("DevHUD 不在场（F1 打开后重试）"); return; }

            if (args.Length == 1)
            {
                IReadOnlyList<string> names = hud.StatsSectionNames;
                if (names.Count == 0) { _append("(无统计模块)"); return; }
                for (int i = 0; i < names.Count; i++)
                    _append((hud.IsStatsSectionVisible(names[i]) ? "[开] " : "[关] ") + names[i]);
                return;
            }

            string action = args[1];
            if (string.Equals(action, "all", StringComparison.OrdinalIgnoreCase)
                || string.Equals(action, "none", StringComparison.OrdinalIgnoreCase))
            {
                bool visible = string.Equals(action, "all", StringComparison.OrdinalIgnoreCase);
                hud.SetAllStatsSectionsVisible(visible);
                _append(visible ? "模块 Stats 段已全部显示" : "模块 Stats 段已全部隐藏");
                return;
            }

            if ((string.Equals(action, "on", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(action, "off", StringComparison.OrdinalIgnoreCase)) && args.Length >= 3)
            {
                bool visible = string.Equals(action, "on", StringComparison.OrdinalIgnoreCase);
                hud.SetStatsSectionVisible(args[2], visible);
                _append($"{args[2]} = {(visible ? "显示" : "隐藏")}");
                return;
            }

            AppendError("hud stats on|off <模块名>（或 all/none）");
        }

        private void DispatchTune(DebugKernel kernel, string[] args)
        {
            if (args == null || args.Length == 0)
            {
                AppendTunables(kernel, null);
                return;
            }

            string first = args[0];
            if (string.Equals(first, "list", StringComparison.OrdinalIgnoreCase))
            {
                AppendTunables(kernel, args.Length > 1 ? args[1] : null);
                return;
            }
            if (string.Equals(first, "resetall", StringComparison.OrdinalIgnoreCase))
            {
                IReadOnlyList<DebugTunable> all = kernel.Tunables;
                int ok = 0;
                for (int i = 0; i < all.Count; i++)
                    if (kernel.ResetTunable(all[i].Id, out _)) ok++;
                _append($"调参已复位 {ok}/{all.Count} 项");
                return;
            }

            if (!TryFindTunable(kernel, first, out DebugTunable tunable))
            {
                AppendError("未找到调参项：" + first + "（tune 查看清单）");
                return;
            }
            if (args.Length == 1)
            {
                AppendTunableDetail(tunable);
                return;
            }
            if (string.Equals(args[1], "reset", StringComparison.OrdinalIgnoreCase))
            {
                if (kernel.ResetTunable(tunable.Id, out string resetError))
                    _append($"{tunable.Id} 已复位 = {DebugTunableText.Format(tunable, tunable.Get())}");
                else
                    AppendError(resetError);
                return;
            }
            if (!DebugTunableText.TryParse(tunable, args[1], out float value, out string parseError))
            {
                AppendError(parseError);
                return;
            }
            if (kernel.TrySetTunable(tunable.Id, value, out string setError))
                _append($"{tunable.Id} = {DebugTunableText.Format(tunable, tunable.Get())}");
            else
                AppendError(setError);
        }

        private void AppendTunables(DebugKernel kernel, string scopeText)
        {
            DebugTunableScope? scope = ParseScope(scopeText);
            if (scopeText != null && scope == null)
            {
                AppendError("scope 需为 sandbox/presentation/product");
                return;
            }

            IReadOnlyList<DebugTunable> all = kernel.Tunables;
            int shown = 0;
            string group = null;
            for (int i = 0; i < all.Count; i++)
            {
                DebugTunable tunable = all[i];
                if (scope.HasValue && tunable.Scope != scope.Value) continue;
                if (!string.Equals(group, tunable.Group, StringComparison.Ordinal))
                {
                    group = tunable.Group;
                    _append("── " + group + " ──");
                }
                _append("  " + tunable.Id + " = " + DebugTunableText.Format(tunable, tunable.Get())
                    + "  [" + ScopeName(tunable.Scope) + "] " + tunable.Label);
                shown++;
            }
            if (shown == 0) _append(scope.HasValue ? "（该 scope 下无参数）" : "（无调参项）");
        }

        private void AppendTunableDetail(DebugTunable tunable)
        {
            _append("── " + tunable.Id + " ──");
            _append("  分组: " + tunable.Group + " / " + tunable.Label);
            _append("  当前: " + DebugTunableText.Format(tunable, tunable.Get())
                + "  默认: " + DebugTunableText.Format(tunable, tunable.Default));
            _append("  范围: " + DebugTunableText.Format(tunable, tunable.Min)
                + " .. " + DebugTunableText.Format(tunable, tunable.Max));
            _append("  scope: " + ScopeName(tunable.Scope)
                + (tunable.RuntimeVisible ? " / 运行期可见" : " / 仅编辑器"));
        }

        private static bool TryFindTunable(DebugKernel kernel, string id, out DebugTunable tunable)
        {
            IReadOnlyList<DebugTunable> all = kernel.Tunables;
            for (int i = 0; i < all.Count; i++)
                if (string.Equals(all[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    tunable = all[i];
                    return true;
                }
            tunable = null;
            return false;
        }

        private static DebugTunableScope? ParseScope(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            switch (text.Trim().ToLowerInvariant())
            {
                case "sandbox": return DebugTunableScope.Sandbox;
                case "presentation": return DebugTunableScope.Presentation;
                case "product": return DebugTunableScope.Product;
                default: return null;
            }
        }

        private static string ScopeName(DebugTunableScope scope)
        {
            switch (scope)
            {
                case DebugTunableScope.Presentation: return "表现";
                case DebugTunableScope.Product: return "产品";
                default: return "沙箱";
            }
        }

        private void AppendError(string line) => _append("[!] " + line);

        private bool Require(string[] args, int count, string usage)
        {
            if (args != null && args.Length >= count) return true;
            AppendError("用法：" + usage);
            return false;
        }

        private static int TakeCount(string[] args, int fallback)
            => args != null && args.Length > 0 && int.TryParse(args[0], out int value)
                ? Mathf.Clamp(value, 1, 32)
                : fallback;

        private static bool TryParseBool(string text, out bool value)
        {
            value = false;
            if (string.Equals(text, "on", StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)
                || text == "1")
            {
                value = true;
                return true;
            }
            if (string.Equals(text, "off", StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, "false", StringComparison.OrdinalIgnoreCase)
                || text == "0")
            {
                return true;
            }
            return false;
        }
    }
}
#endif
