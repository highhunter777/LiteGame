using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.World.View.Presentation.Assembly;
using System;
using System.Collections.Generic;
using LiteFramework;

using LiteGame;
using LiteNet.Transport;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Services.Scene;


namespace LiteGame.App.Composition.Development
{
    /// <summary>
    /// 开发装配端口（由 `LiteGame.Dev` 实现；产品程序集只认本接口，不引用开发程序集）。
    /// 能力面 = 会话实现 / 开发装饰（GM/弱网/调试内核装配）/ 传输包装 / 对局诊断登记 / 对局开发叠加层。
    /// </summary>
    public interface IDevAssembly
    {
        /// <summary>建开发会话（发布形态不走本接口——空实现直接 `NullDevSession`）。</summary>
        IDevSession CreateSession(UnityEngine.GameObject host);

        LocalBattleSimulationFactory CreateLocalBattleSimulation { get; }

        /// <summary>装配 GM 命令、弱网与调试内核；返回的句柄负责注销并清理本次装饰的运行期读口。</summary>
        IDisposable Decorate(CommandBus commands, IDevSession session, ISceneService scenes,
            InputService input, global::LiteGame.Battle.Combat.Config.Logic.SimParamsOverrides simParams, BattleLogContext battleLogContext,
            IReadOnlyList<IModuleStats> stats);

        /// <summary>包装本局传输（弱网注入装饰器）：输入测试房标记与原传输，返回装饰后的传输。
        /// **只认传输本身**（<c>IClientTransport</c>）——本局规则实例由会话域持有、不经开发面下发；
        /// 这样开发端口不认识会话域类型，两边程序集可以互不引用。</summary>
        Func<bool, IClientTransport, IClientTransport> WrapTransport { get; }

        /// <summary>对局诊断登记端口（DevHud/GM 页读口）。</summary>
        IBattleDevDiagnostics BattleDiagnostics { get; }

        /// <summary>建对局开发叠加层（爆头诊断绘制/自瞄验证；每次进局一件）。</summary>
        IBattleDevOverlay CreateBattleOverlay();

        /// <summary>注入宿主上的开发运行期调节件（DebugRuntimeTuner；未挂载 = no-op）。</summary>
        void InjectRuntimeTuners(UnityEngine.GameObject host, IWorldClock worldClock, IUIClock uiClock,
            EventBus events, CommandBus commands);
    }
}
