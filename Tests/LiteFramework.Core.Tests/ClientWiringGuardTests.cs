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
        public void RoomClient_协议分发已外提()
        {
            string root = RepoRoot();
            string path = Path.Combine(root, "Packages/com.litegame.sync/Client/Session/RoomClient.cs");
            string text = File.ReadAllText(path);

            Assert.Contains("_inbound.Handle(", text);                  // 入站走分发件
            Assert.Contains("_outbound.", text);                        // 出站走打包件
            Assert.DoesNotContain("switch (type)", text);               // 协议分发表不得回涨到门面类
            Assert.True(File.Exists(Path.Combine(root, "Packages/com.litegame.sync/Client/Wire/RoomInbound.cs")));
            Assert.True(File.Exists(Path.Combine(root, "Packages/com.litegame.sync/Client/Wire/RoomOutbound.cs")));
        }

        [Fact]
        public void 内容缓存清理_先关运行时_仅删在途产物_保留Confirmed()
        {
            string text = File.ReadAllText(Path.Combine(RepoRoot(),
                "Packages/com.litegame.framework/Runtime/Services/Content/Activation/ContentCacheMaintenance.cs"));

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
                "Packages/com.litegame.framework/Runtime/Hosting/Recovery/ErrorRecoveryService.cs"));
            string actions = File.ReadAllText(Path.Combine(root,
                "Assets/LiteGame/App/Lifecycle/AppRecoveryActions.cs"));
            string content = File.ReadAllText(Path.Combine(root,
                "Assets/LiteGame/App/Composition/CompositionRoot.cs"));
            string procedure = File.ReadAllText(Path.Combine(root,
                "Assets/LiteGame/App/Composition/CompositionRoot.cs"));

            Assert.Contains("ClearContentCacheAsync", service);          // 执行器 Recoverable 升级路径
            Assert.Contains("ClearContentCacheAsync", actions);          // 生产动作实现
            Assert.Contains("new ContentCacheMaintenance(", content);    // 内容段构造（清缓存实现面）
            Assert.Contains("AppRecoveryActions(cache: _cacheMaintenance)", procedure);
        }

        [Fact]
        public void 账号重入_401到回登录页单点接线()
        {
            string root = RepoRoot();
            string procedure = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/App/Composition/CompositionRoot.cs"));
            string composition = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/App/AppComposition.cs"));
            string linearRoot = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/App/Composition/CompositionRoot.cs"));
            string pageFlow = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/Lobby/Navigation/PageFlow.cs"));
            string flow = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/Lobby/RoomFlow/ProcedureFlow.cs"));
            string login = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/Account/MetaLoginService.cs"));
            string account = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/Lobby/Http/LobbyAccountSession.cs"));

            // 控制权归流程实现；Meta 退为纯票据源，不再拥有阶段切换/后绑定。
            Assert.Matches(@"class\s+ProcedureFlow\s*:[^{]*\bIRoomFlow\b", flow);
            Assert.Matches(@"class\s+ProcedureFlow\s*:[^{]*\bIAccountLoginControl\b", flow);
            Assert.Contains("public void Logout(", flow);
            Assert.DoesNotContain("IAccountLoginControl", login + account);
            Assert.DoesNotContain("BindFlow", login + account);
            Assert.DoesNotContain("IAppFlow", login + account);

            // 同一 ProcedureFlow 实例注册到两个端口，并交给 AccountReentry（变量名不写死）。
            Match flowDecl = Regex.Match(procedure,
                @"(?:using\s+)?(?:var|ProcedureFlow)\s+(?<flow>\w+)\s*=\s*new\s+ProcedureFlow\s*\(");
            if (!flowDecl.Success)
            {
                // 合法形态：先声明（可空）后赋值，例如 ProcedureFlow flow = null; ... flow = new ProcedureFlow(...)。
                flowDecl = Regex.Match(procedure, @"(?<flow>\w+)\s*=\s*new\s+ProcedureFlow\s*\(");
            }
            Assert.True(flowDecl.Success, "ProcedureSegment 必须构造 ProcedureFlow");
            string flowVar = Regex.Escape(flowDecl.Groups["flow"].Value);
            Assert.Matches($@"_procedureFlow\s*=\s*{flowVar}\s*;", procedure);
            Assert.Matches($@"new\s+AccountReentry\s*\(\s*(?:\w+\s*:\s*)?{flowVar}\s*,", procedure);
            Assert.Contains("internal IRoomFlow Rooms => _procedureFlow", procedure);
            Assert.DoesNotContain("context.Put", procedure);

            // Match/Battle/Flow 必须共用同一生命周期实例（共享占用/清理信号）。
            Match lifetimeDecl = Regex.Match(procedure,
                @"(?:using\s+)?(?:var|RoomFlowLifetime)\s+(?<life>\w+)\s*=\s*new\s+RoomFlowLifetime\s*\(");
            Assert.True(lifetimeDecl.Success, "ProcedureSegment 必须构造共享 RoomFlowLifetime");
            string lifetimeVar = Regex.Escape(lifetimeDecl.Groups["life"].Value);
            Assert.Matches(@"new\s+ProcedureMatch\s*\([^;]*?\b" + lifetimeVar + @"\b", procedure);
            Assert.Matches(@"new\s+ProcedureBattle\s*\([^;]*?\b" + lifetimeVar + @"\b", procedure);
            Assert.Matches(@"new\s+ProcedureFlow\s*\([^;]*?\b" + lifetimeVar + @"\b", procedure);

            // 页面流仍是登录落点单写者；组合根直接读取 IRoomFlow，不再有 BindMetaEntry 后绑定。
            // （页面装配面与联机门面自 B1b 起由线性组合根后绑定阶段产出，故读线性组合根。）
            Assert.Contains(": ILoginSurface", pageFlow);
            Assert.Contains("ShowLogin(", pageFlow);
            Assert.Contains("_procedureFlow = flow;", linearRoot);
            Assert.Contains("reentryProvider: () => _accountReentry", linearRoot);
            Assert.DoesNotContain("context.Require<", linearRoot);
            Assert.DoesNotContain("context.Get<", linearRoot);
            Assert.DoesNotContain("BindMetaEntry", composition);
            Assert.Contains("new LiteGame.Account.AccountLogin(_accountDomain, _metaLogin)", linearRoot);
            Assert.Contains("new LiteGame.Lobby.Http.LobbyAccountSession(lobbyClient, Identity, _accountDomain", linearRoot);
            Assert.Contains("new AccountTicketSource(_accountDomain, _lobbyAccount, _metaLogin)", linearRoot);
            Assert.Contains("new LiteGame.Lobby.LobbySession(Accounts, MetaLogin, _lobbyAccount,", linearRoot);
            string credential = File.ReadAllText(Path.Combine(root, "Assets/LiteGame/Account/AccountSession.cs"));
            Assert.Contains("_reentry.ReturnToLoginAsync(reason)", credential);
            Assert.Contains("account.ObserveFailure(call.Failure)", account);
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
