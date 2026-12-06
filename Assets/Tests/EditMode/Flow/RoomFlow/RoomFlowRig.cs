using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Lobby.Rooms.Logic;
using LiteGame.Business.Lobby.Rooms.Logic.Http;
using LiteGame.App.Flow.Battle;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Battle.Session.Entry;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame.HotFramework.UI.Feedback;
using LiteSim.Config;
using LiteGame.Battle.World.Map;

using NUnit.Framework;



using LiteGame.App.Flow.Stages;
using LiteGame.App.Flow.Recovery;
using LiteGame.Battle.Session;
using LiteGame.App.UI;
using LiteFramework.Core.Event;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Identity;
using LiteFramework.Services.Scene;



namespace LiteGame.Tests.EditMode
{
    /// <summary>当前生产接线：真实 StageMachine/ProcedureMatch/Battle/BattleFlowController + 账户域/门面/票据源。</summary>
    internal sealed class RoomFlowRig
    {
        public readonly ClientScope RootScope = new ClientScope("Root");
        public readonly EventBus Events = new EventBus();
        public readonly ControlledMetaClient Client = new();
        public readonly ControlledAccountReentry ReentryPort = new();
        public readonly ControlledMatchSessionFactory Accounts;
        public readonly ControlledBattleRunFactory Runs = new();
        public readonly ControlledViewGroupFactory Views = new();
        public readonly ControlledSceneService Scenes = new();
        public readonly NoopStage Main = new("Main");
        public readonly NoopStage Error = new("Error");
        public readonly RoomFlowLifetime Lifetime;
        public readonly ProcedureBattle Battle;
        public readonly StageMachine<ProcedureId, ProcedureArgs> Machine;
        public readonly AccountService Domain;
        public readonly MetaLoginService LoginService;
        public readonly LobbyAccountSession Tickets;
        public readonly global::LiteGame.Business.Lobby.Rooms.Logic.LobbySession Session;
        public readonly BattleFlowController Flow;
        public IBattleTerminator BattleTerminator => Flow;
        public readonly RecordingLoginSurface Surface = new();
        public readonly AccountReentry Reentry;

        /// <summary>默认装配全用本类假件；feedback/pages/scenes 非空时替换对应生产接线（反馈面/页面流/场景组）。</summary>
        public RoomFlowRig(ControlledMatchSessionFactory accounts = null, FeedbackService feedback = null,
            PageFlow pages = null, ISceneService scenes = null, CancellationToken rootToken = default)
        {
            Lifetime = new RoomFlowLifetime(rootToken);
            LoginService = new MetaLoginService(Client, () => "device-roomflow", "http://meta.test", Identity());
            Domain = new AccountService(RootScope, LoginService, Events);
            RootScope.Register(Events);
            RootScope.Register(Domain);
            Events.Subscribe<LiteGame.Business.Account.Login.Logic.Contracts.AccountAuthLostEvent>(
                evt => ReentryPort.ReturnToLoginAsync(evt.Reason));
            var lobbyAccount = new LobbyAccountSession(Client, Identity(), Domain);
            Tickets = lobbyAccount;

            Accounts = accounts ?? new ControlledMatchSessionFactory(RootScope);
            Battle = new ProcedureBattle(new ProcedureBattleDeps
            {
                Views = Views,
                MatchSessions = Accounts,
                Lifetime = Lifetime,
                Runs = Runs,
                Pages = pages,
                Scenes = scenes ?? Scenes,
                Maps = new ControlledMapProvider(),
                Feedback = feedback,
            });
            Machine = new StageMachine<ProcedureId, ProcedureArgs>("RoomFlowTest",
                (ProcedureId.Main, Main),
                (ProcedureId.Error, Error),
                (ProcedureId.Battle, Battle));
            Machine.Start(ProcedureId.Main);

            Flow = new BattleFlowController(Machine, Tickets, Lifetime, rootToken);
            Session = new global::LiteGame.Business.Lobby.Rooms.Logic.LobbySession(Domain, lobbyAccount, Flow);
            Reentry = new AccountReentry(Flow, Flow, Domain, Surface, Events);
            RootScope.Register(Reentry);
        }

        public void Login()
        {
            Domain.GuestLoginAsync().GetAwaiter().GetResult();                 // 真实门面登录路径
            if (!Domain.IsOpen) Domain.Open("acc-roomflow", "tok-roomflow");    // 账户域直开（装配等价于登录收口）
            Assert.IsTrue(Domain.IsOpen, "登录后账户域必须开启（前置）");
        }

        public void EnterMatch()
        {
            Session.QuickEnterAsync().GetAwaiter().GetResult();
            Machine.Advance();
        }

        public void AdvanceUntilNoPending(int max = 8)
        {
            for (int i = 0; i < max && Machine.HasPending; i++) Machine.Advance();
        }

        public void LeaveToMain()
        {
            if (!Machine.Started || Machine.Current == ProcedureId.Main) return;
            Machine.Request(ProcedureId.Main);
            Machine.Advance();
        }

        public static ClientIdentity Identity() => new ClientIdentity(
            LiteProtocol.BuildHash.Value, "0.1.0", "WindowsPlayer");
    }

    internal sealed class NoopStage : IStage<ProcedureId, ProcedureArgs>
    {
        public NoopStage(string name) { }
        public int Enters;

        public void OnInit(IStageHost<ProcedureId, ProcedureArgs> m) { }
        public void OnEnter(IStageHost<ProcedureId, ProcedureArgs> m, in ProcedureArgs req) => Enters++;
        public void OnUpdate(IStageHost<ProcedureId, ProcedureArgs> m, float elapseSeconds) { }
        public void OnLeave(IStageHost<ProcedureId, ProcedureArgs> m) { }
    }

    internal static class RoomFlowTestSupport
    {
        /// <summary>把已完成的可控任务收口；取消是允许的观测结果，成功/忙结果原样通过。</summary>
        public static void Drain(UniTask task, string message)
        {
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status, message);
            try { task.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
        }
    }
}
