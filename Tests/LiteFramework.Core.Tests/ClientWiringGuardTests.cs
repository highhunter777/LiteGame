using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;
namespace LiteFramework.Core.Tests
{
    /// <summary>
    /// 接线守卫：RoomClient 拆分形态（协议分发不在门面类）与恢复动作/账号重入
    /// 的生产接线不得静默断开（“注册了但没人调”= 红）。文本守卫——只钉结构与调用点，不重复行为用例。
    /// </summary>
    public sealed class ClientWiringGuardTests
    {
        [Fact]
        public void 内容缓存清理_先关运行时_仅删在途产物_保留Confirmed()
        {
            string text = File.ReadAllText(Path.Combine(RepoRoot(),
                "Assets/LiteFramework/Services/Content/Patch/ContentCacheMaintenance.cs"));

            int shutdown = text.IndexOf("ShutdownAsync(", StringComparison.Ordinal);
            int delete = text.IndexOf("DeleteDirectory(root)", StringComparison.Ordinal);
            int abandon = text.IndexOf("AbandonCandidate(", StringComparison.Ordinal);

            Assert.True(shutdown > 0 && delete > shutdown, "必须先释放运行时句柄再删在途产物");
            Assert.True(abandon > delete, "必须先删在途产物再放弃在途记录");
            Assert.Contains("ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, pending)", text);
            Assert.Contains("string.Equals(pending, confirmed, StringComparison.Ordinal)", text);
            Assert.DoesNotContain("RollbackToBuiltin(", text);
            Assert.DoesNotContain("DeleteDirectory(ReleaseLayout.CandidateRootRelative", text);
        }

        [Fact]
        public void 恢复动作_清缓存已接执行器与生产动作()
        {
            string root = RepoRoot();
            string service = File.ReadAllText(Path.Combine(root,
                "Assets/LiteFramework/Hosting/Recovery/ErrorRecoveryService.cs"));
            string actions = File.ReadAllText(Path.Combine(root,
                "Assets/LiteGame/App/GameFlow/Recovery/AppRecoveryActions.cs"));
            string content = File.ReadAllText(Path.Combine(root,
                "Assets/LiteGame/App/Startup/CompositionRoot.cs"));
            string procedure = File.ReadAllText(Path.Combine(root,
                "Assets/LiteGame/App/Startup/CompositionRoot.cs"));

            Assert.Contains("ClearContentCacheAsync", service);          // 执行器 Recoverable 升级路径
            Assert.Contains("ClearContentCacheAsync", actions);          // 生产动作实现
            Assert.Contains("new ContentCacheMaintenance(", content);    // 内容段构造（清缓存实现面）
            Assert.Contains("AppRecoveryActions(cache: _cacheMaintenance)", procedure);
        }

        [Fact]
        public void 账号重入与房间流程共用流程实例和房间生命周期()
        {
            string procedure = File.ReadAllText(Path.Combine(RepoRoot(), "Assets/LiteGame/App/Startup/CompositionRoot.cs"));

            // 同一 BattleFlowController 实例注册到两个端口，并交给 AccountReentry（变量名不写死）。
            Match flowDecl = Regex.Match(procedure,
                @"(?:using\s+)?(?:var|BattleFlowController)\s+(?<flow>\w+)\s*=\s*new\s+BattleFlowController\s*\(");
            if (!flowDecl.Success)
            {
                // 合法形态：先声明（可空）后赋值，例如 BattleFlowController flow = null; ... flow = new BattleFlowController(...)。
                flowDecl = Regex.Match(procedure, @"(?<flow>\w+)\s*=\s*new\s+BattleFlowController\s*\(");
            }
            Assert.True(flowDecl.Success, "ProcedureSegment 必须构造 BattleFlowController");
            string flowVar = Regex.Escape(flowDecl.Groups["flow"].Value);
            Assert.Matches($@"_procedureFlow\s*=\s*{flowVar}\s*;", procedure);
            Assert.Matches($@"new\s+AccountReentry\s*\(\s*{flowVar}\s*,\s*{flowVar}\s*,\s*Accounts\s*,", procedure);
            Assert.Contains("internal IBattleLauncher BattleLauncher => _procedureFlow", procedure);
            Assert.Matches(@"new\s+(?:global::)?(?:LiteGame\.Lobby\.)?LobbySession\s*\([^;]*\b_procedureFlow\b", procedure);
            Assert.Matches(@"LobbyPageServices\.RegisterPages\s*\([^;]*\b_procedureFlow\b", procedure);
            Assert.Matches(@"SettingsPageServices\.RegisterPage\s*\([^;]*\b_procedureFlow\b", procedure);

            // Match/Battle/Flow 必须共用同一生命周期实例（共享占用/清理信号）。
            Match lifetimeDecl = Regex.Match(procedure,
                @"(?:using\s+)?(?:var|RoomFlowLifetime)\s+(?<life>\w+)\s*=\s*new\s+RoomFlowLifetime\s*\(");
            Assert.True(lifetimeDecl.Success, "ProcedureSegment 必须构造共享 RoomFlowLifetime");
            string lifetimeVar = Regex.Escape(lifetimeDecl.Groups["life"].Value);
            Assert.Matches(@"new\s+ProcedureMatch\s*\([^;]*?\b" + lifetimeVar + @"\b", procedure);
            Assert.Matches(@"new\s+ProcedureBattle\s*\([^;]*?\b" + lifetimeVar + @"\b", procedure);
            Assert.Matches(@"new\s+BattleFlowController\s*\([^;]*?\b" + lifetimeVar + @"\b", procedure);
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Tests", "Tests.slnx")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }
    }
}
