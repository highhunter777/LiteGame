using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Fsm;
using LiteFramework.Services.Boot;
using LiteFramework.Services.Recovery;
using LiteGame.App.Flow.Battle;
using LiteGame.App.Flow.Recovery;
using LiteGame.App.Flow.Stages;
using LiteGame.App.Domains;
using LiteGame.App.Boot;
using LiteGame.App.UI;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.HotFramework.Audio;

namespace LiteGame.App.Boot.Steps
{
    /// <summary>步骤 4：按三层域顺序装配 AccountDomain、UI、BattleDomain、主流程与页面，并激活帧循环。</summary>
    internal sealed class InitSystemsStep : IBootStep
    {
        private readonly BootContext _ctx;

        public InitSystemsStep(BootContext ctx) => _ctx = ctx;

        public string Name => "Systems";
        public float Weight => 0.25f;

        public UniTask ExecuteAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            // 1. AccountDomain（账号与大厅域）
            MetaEntryConfig deploy = _ctx.Deploy ?? MetaDeployConfig.Load(Environment.GetCommandLineArgs(), _ctx.DeployBake.ReadArgs());
            _ctx.Account = new AccountDomain(_ctx.RootScope, deploy, _ctx.Infrastructure.Json,
                _ctx.Identity, _ctx.Content, _ctx.Config, _ctx.Events);
            _ctx.Own(_ctx.Account);

            // 2. Audio & UIRuntime（进程级 UI 域）
            _ctx.Audio = new AudioService(effectProxies: 10, uiProxies: 4);
            _ctx.Audio.BindClocks(_ctx.WorldClock, _ctx.UIClock);
            _ctx.Shutdown.Own(() => _ctx.Audio.Shutdown());

            _ctx.Ui = new UIRuntime(_ctx.Content, _ctx.Config, _ctx.GameSettings, _ctx.UIClock, _ctx.Events, _ctx.Audio);
            _ctx.Own(_ctx.Ui);

            // 3. BattleDomain（战斗与对局域）
            _ctx.Battle = new BattleDomain(
                _ctx.RootScope,
                () => _ctx.Account.Accounts.IsOpen ? _ctx.Account.Accounts.Scope : _ctx.RootScope,
                deploy, _ctx.Content, _ctx.WorldClock, _ctx.Audio, _ctx.Infrastructure.Commands,
                _ctx.Events, _ctx.Camera.Service, _ctx.Config, _ctx.Map, _ctx.Identity,
                _ctx.BattleLogContext, _ctx.Look, _ctx.CreateInput(), DevHooks.Current);
            _ctx.Own(_ctx.Battle);

            _ctx.Battle.Input.RegisterBlocker(
                new InputBlocker.BlockerKey("ui.modal", "模态 UI 打开——游戏意图被拦截"),
                () => _ctx.Ui.UI.IsModalOpen);

            _ctx.Identity.BindContent(() => (
                _ctx.ContentPackageVersion,
                _ctx.Config.GameplayDigestBase,
                _ctx.Battle.RootMotionDigest));

            // 4. 主流程状态机、页面注册与帧循环
            BuildProcedureAndPages();
            return UniTask.CompletedTask;
        }

        private void BuildProcedureAndPages()
        {
            CancellationToken rootToken = _ctx.RootScope.Token;
            _ctx.PageFlow = new PageFlow(_ctx.Ui.UI, _ctx.Battle.Settlement);
            var recovery = new ErrorRecoveryService(new AppRecoveryActions(cache: _ctx.CacheMaintenance));

            var roomLifetime = new RoomFlowLifetime(rootToken);
            var roomRecovery = new RoomRecoveryFlow(_ctx.PageFlow, _ctx.Ui.Feedback, rootToken);
            roomLifetime.RecoveryStep = roomRecovery.RecoverAsync;

            BattleFlowController flow = null;
            try
            {
                _ctx.ProcedureBattle = new ProcedureBattle(new ProcedureBattleDeps
                {
                    Input = _ctx.Battle.Input,
                    Camera = _ctx.Camera.Service,
                    Views = _ctx.Battle.Views,
                    MatchSessions = _ctx.Battle.MatchSessions,
                    Lifetime = roomLifetime,
                    RootToken = rootToken,
                    RequireCamera = true,
                    Runs = _ctx.Battle.Runs,
                    Pages = _ctx.PageFlow,
                    Scenes = _ctx.Scenes,
                    Maps = _ctx.Map,
                    Feedback = _ctx.Ui.Feedback,
                    OfflineTraining = new OfflineTrainingFactory(_ctx.RootScope, _ctx.Map, _ctx.Config.TableCombatValues,
                        _ctx.Config.Weapons, _ctx.Config.Strategy.Rules, DevHooks.Current?.CreateLocalBattleSimulation),
                    Events = _ctx.Events,
                });

                _ctx.Procedures = new StageMachine<ProcedureId, ProcedureArgs>("Procedure",
                    (ProcedureId.Main, new ProcedureMain(rootToken)),
                    (ProcedureId.Battle, _ctx.ProcedureBattle),
                    (ProcedureId.Error, new ProcedureError(rootToken, recovery)));

                flow = new BattleFlowController(_ctx.Procedures, _ctx.Account.Lobby, roomLifetime, rootToken);
                _ctx.Own(flow);
            }
            catch
            {
                if (flow != null) flow.Dispose();
                else roomLifetime.Dispose();
                throw;
            }

            _ctx.ProcedureFlow = flow;
            var reentry = new AccountReentry(flow, flow, _ctx.Account.Accounts, _ctx.PageFlow, _ctx.Events);
            _ctx.Own(reentry);
            _ctx.Shutdown.Own(_ctx.PageFlow.InvalidateRecovery);

            _ctx.Pages = new UIPageBootstrap(
                _ctx.Ui, _ctx.Audio, _ctx.Content, _ctx.Config, _ctx.Settings, _ctx.GameSettings,
                _ctx.Look, _ctx.Events, _ctx.Map, _ctx.Account.Accounts, _ctx.Account.Login,
                _ctx.Account.Lobby, _ctx.Account.Loadout, _ctx.Account.WeaponCatalog, _ctx.ProcedureFlow,
                _ctx.PageFlow, _ctx.Procedures, _ctx.ProcedureBattle);
            _ctx.Own(_ctx.Pages);

            _ctx.Stats.Capture(rootToken,
                _ctx.Infrastructure.Dispatcher as IModuleStats,
                _ctx.WorldClock, _ctx.UIClock, _ctx.TimelineRunner,
                _ctx.Ui.UI, _ctx.Audio, _ctx.Battle.Vfx, _ctx.Procedures);

            _ctx.DevDecoration = DevHooks.Current?.Decorate(
                _ctx.Infrastructure.Commands, _ctx.Scenes, _ctx.Battle.Input, _ctx.SimParamsOverrides,
                _ctx.BattleLogContext, _ctx.Stats.View,
                startLocalBattle: request => _ctx.ProcedureFlow.StartLocal(request),
                leaveMatch: () => _ctx.ProcedureFlow.LeaveMatch(),
                isInLocalBattle: () => _ctx.ProcedureFlow.HasLocalBattle,
                isInMain: () => _ctx.Procedures.Current == ProcedureId.Main);
            _ctx.Own(_ctx.DevDecoration);

            _ctx.ActivateFrameLoop(new Action<float>[]
            {
                _ctx.Infrastructure.Dispatcher.Tick,
                _ctx.WorldClock.Tick,
                _ctx.UIClock.Tick,
                _ctx.Ui.ClockDriver.Tick,
                _ctx.Ui.UI.Tick,
                _ctx.TimelineRunner.Tick,
                _ctx.Battle.Vfx.Tick,
                _ctx.Ui.Feedback.Tick,
                _ctx.Pages.Tick,
                _ctx.Procedures.Tick,
            });
        }
    }
}
