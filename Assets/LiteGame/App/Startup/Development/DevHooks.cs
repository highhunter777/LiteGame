using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.World.View.Presentation.Assembly;
using System;
using System.Collections.Generic;
using LiteNet.Transport;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Entity;
using LiteFramework.Services.Scene;
using LiteGame.HotFramework.UI.Runtime;
using LiteSim.Match;

namespace LiteGame.App.Startup.Development
{
    /// <summary>开发装饰句柄：随根作用域释放，并按帧驱动开发侧本地测试进退请求。</summary>
    public interface IDevDecoration : IDisposable
    {
        void Tick();
    }

    /// <summary>
    /// 开发装配端口（由 `LiteGame.Dev` 实现；产品程序集只认本接口，不引用开发程序集）。
    /// </summary>
    public interface IDevAssembly
    {
        /// <summary>绑定引导宿主以读取编辑态挂载的启动/作弊配置组件。</summary>
        void BindHost(UnityEngine.GameObject host);

        /// <summary>启动配置是否启用直入本地测试（用于跳过首屏登录/离线页）。</summary>
        bool IsDirectLocalBattleEnabled { get; }

        /// <summary>可选激光表现覆写（非测试模式返回 null，回落武器定义策略）。</summary>
        Func<bool?> LaserSightOverride { get; }

        /// <summary>可选伤害数字显隐开关。</summary>
        Func<bool> DamageNumbersEnabled { get; }

        /// <summary>为外部 Room 对局播种开发态客户端规则（发布形态为 null）。</summary>
        MatchTestRules SeedClientMatchRules();

        /// <summary>对局规则实例绑定通知（供运行内调试投影读取）。</summary>
        void AttachMatchRules(MatchTestRules rules);

        /// <summary>对局规则实例解绑通知。</summary>
        void DetachMatchRules(MatchTestRules rules);

        LocalBattleSimulationFactory CreateLocalBattleSimulation { get; }

        /// <summary>装配开发命令、弱网、调试内核与本地测试生命周期驱动。</summary>
        IDevDecoration Decorate(CommandBus commands, ISceneService scenes,
            InputService input, global::LiteGame.Battle.Combat.Config.Logic.SimParamsOverrides simParams,
            BattleLogContext battleLogContext, IReadOnlyList<IModuleStats> stats,
            Func<LocalBattleRequest, BattleLaunchResult> startLocalBattle = null,
            Action leaveMatch = null, Func<bool> isInLocalBattle = null, Func<bool> isInMain = null);

        /// <summary>包装本局传输（弱网注入装饰器）：输入测试房标记与原传输，返回装饰后的传输。</summary>
        Func<bool, IClientTransport, IClientTransport> WrapTransport { get; }

        /// <summary>对局诊断登记端口（DevHud/控制台读口）。</summary>
        IBattleDevDiagnostics BattleDiagnostics { get; }

        /// <summary>建对局开发叠加层（爆头诊断绘制/自瞄验证；每次进局一件）。</summary>
        IBattleDevOverlay CreateBattleOverlay();

        /// <summary>注入宿主上的开发运行期调节件（DebugRuntimeTuner；未挂载 = no-op）。</summary>
        void InjectRuntimeTuners(UnityEngine.GameObject host, IWorldClock worldClock, IUIClock uiClock,
            EventBus events, CommandBus commands);

        /// <summary>武装命令行测试探针（-memloop / -inputmodal；未带参数时 no-op）。</summary>
        void ArmProbes(EntityService entities, PrefabLeaseCache leases, InputService input, UIService ui);
    }

    /// <summary>
    /// 开发装配钩子（产品侧唯一静态缝）：`LiteGame.Dev` 在 `RuntimeInitializeOnLoadMethod(BeforeSceneLoad)` 绑定，早于场景引导。
    /// </summary>
    public static class DevHooks
    {
        private static IDevAssembly s_current;

        /// <summary>当前开发装配（null = 发布形态/Dev 未绑定）。</summary>
        public static IDevAssembly Current => s_current;

        /// <summary>对局诊断端口（null = 发布形态）。</summary>
        public static IBattleDevDiagnostics Diagnostics => s_current != null ? s_current.BattleDiagnostics : null;

        /// <summary>绑定实现（Dev 程序集引导期调用一次）。</summary>
        public static void Bind(IDevAssembly assembly) => s_current = assembly;

        /// <summary>解绑（编辑器域重载/测试收尾）。</summary>
        public static void Unbind() => s_current = null;
    }
}
