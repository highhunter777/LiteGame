using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Adapters.YooAsset.Scene;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Identity;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Hosting.Recovery;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Entity;
using LiteFramework.Services.Scene;
using LiteFramework.Services.Settings;
using LiteFramework.Services.UI.Anim;
using LiteFramework.Services.UI.Service;
using LiteGame.Account;
using LiteGame.Account.Presentation;
using LiteGame.App.Content;
using LiteGame.App.Content.Config;
using LiteGame.App.Deployment;
using LiteGame.App.Development;
using LiteGame.App.Diagnostics;
using LiteGame.App.Diagnostics.Logging;
using LiteGame.App.Lifecycle;
using LiteGame.App.Pages;
using LiteGame.Battle;
using LiteGame.Battle.Camera;
using LiteGame.Battle.Config;
using LiteGame.Battle.Input;
using LiteGame.Battle.Map;
using LiteGame.Battle.Offline.Presentation;
using LiteGame.Battle.Session;
using LiteGame.Battle.Session.Entry;
using LiteGame.Battle.Session.Network;
using LiteGame.Battle.Session.Room;
using LiteGame.Battle.Session.Runtime;
using LiteGame.Battle.Session.Transport;
using LiteGame.Battle.Settlement.Presentation;
using LiteGame.Battle.View.Assembly;
using LiteGame.Battle.View;
using LiteGame.Bootstrap.Content;
using LiteGame.Lobby;
using LiteGame.Lobby.Presentation;
using LiteGame.Battle.Session.RoomFlow;
using LiteGame.Lobby.Http;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Modules.Config;
using LiteGame.Settings;
using LiteGame.Settings.Presentation;
using LiteSim.Map;
using UnityEngine;

namespace LiteGame.App.Composition
{
    /// <summary>
    /// 产品组合根：按 <see cref="BuildAsync"/> 所列顺序构造，<see cref="WireAsync"/> 接线完成后才推进帧。
    /// 正常关闭先逆序执行优雅关闭步骤，再逆序释放所拥有的资源；构造失败或强制关闭只走同步释放。
    /// </summary>
    internal sealed class CompositionRoot : IClientCompositionRoot
    {
        private readonly CompositionLifetime _lifetime = new CompositionLifetime();
        private readonly BattleLogContext _battleLogContext = new BattleLogContext();
        private readonly ClientStats _stats = new ClientStats();
        private readonly List<string> _steps = new List<string>();

        private readonly SimParamsOverrides _simParamsOverrides = new SimParamsOverrides();
        private readonly Func<IFileStore, (IContentService Content, ISceneService Scenes)> _createContent;
        private readonly Func<IIntentSource> _createInput;

        private ClientScope _rootScope;
        private ClientCamera _camera;
        private ClientContent _content;
        private ClientUi _ui;
        private BattleServices _battle;
        private IContentCacheMaintenance _cacheMaintenance;
        private MetaLoginService _metaLogin;
        private AccountDomain _accountDomain;
        private LiteGame.Account.AccountLogin _accountLogin;
        private LiteGame.Lobby.Http.LobbyAccountSession _lobbyAccount;
        private IRoomTicketSource _roomTickets;
        private IRoomSessionBridge _roomBridge;
        private IAccountReentry _accountReentry;
        private PageFlow _pageFlow;
        private ProcedureFlow _procedureFlow;
        private ProcedureBattle _procedureBattle;

        private ITimelineRunner _timelineRunner;
        private StageMachine<ProcedureId, ProcedureArgs> _machine;
        private Action<float>[] _frameSteps;

        internal CompositionRoot(
            Func<IFileStore, (IContentService Content, ISceneService Scenes)> createContent = null,
            Func<IIntentSource> createInput = null)
        {
            _createContent = createContent ?? CreateContent;
            _createInput = createInput ?? (() => new NewInputIntentSource());
        }

        private static (IContentService, ISceneService) CreateContent(IFileStore files)
        {
            var content = new YooAssetContentService(files);
            try { return (content, new SceneService(content)); }
            catch { content.Dispose(); throw; }
        }

        public IReadOnlyList<string> Steps => _steps;
        internal IReadOnlyList<IModuleStats> Stats => CanTick ? _stats.View : Array.Empty<IModuleStats>();
        internal FrameworkInfrastructure Infrastructure { get; private set; }
        internal EventBus Events { get; private set; }
        internal IWorldClock WorldClock { get; private set; }
        internal IUIClock UIClock { get; private set; }
        internal SettingService Settings { get; private set; }
        internal LookPreferences Look { get; private set; }
        internal ICameraService Camera => _camera?.Service;
        internal IContentService Content => _content?.Service;
        internal ISceneService Scenes => _content?.Scenes;
        internal IConfigService Config { get; private set; }
        internal InputService Input { get; private set; }
        internal UIPageDirectory PageDirectory => _ui?.Directory;
        internal UIService UI => _ui?.UI;
        internal MetaLoginService MetaLogin => _metaLogin;
        internal AccountDomain Accounts => _accountDomain;
        internal EntityService Entities => _battle is { IsBuilt: true } ? _battle.Entities : null;
        internal PrefabLeaseCache PrefabLeases => _battle is { IsBuilt: true } ? _battle.PrefabLeases : null;
        internal StageMachine<ProcedureId, ProcedureArgs> Procedures => _machine;
        internal IBattleLauncher BattleLauncher => _procedureFlow;
        internal IBattleViewGroupFactory BattleViews => _battle is { IsBuilt: true } ? _battle.Views : null;
        internal MatchSessionFactory MatchSessions { get; private set; }

        private DeployBake DeployBake { get; } = new DeployBake();
        private ActivationTransactionStore Activation => _content.Activation;
        private IDevSession DevSession { get; set; }
        private IdentityContext Identity { get; set; }
        private GameSettings GameSettings { get; set; }
        private IMapProvider Map { get; set; }
        private MetaEntryConfig MetaEntry { get; set; }

        /// <inheritdoc />
        public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct)
        {
            if (_lifetime.IsClosing) throw new ObjectDisposedException(nameof(CompositionRoot));
            if (_rootScope != null) throw new InvalidOperationException("组合根已开始构造");
            _rootScope = rootScope ?? throw new ArgumentNullException(nameof(rootScope));
            return BuildGuardedAsync(ct);
        }

        private async UniTask BuildGuardedAsync(CancellationToken ct)
        {
            using var build = CancellationTokenSource.CreateLinkedTokenSource(ct, _rootScope.Token);
            ct = build.Token;
            try
            {
                ThrowIfUnavailable(ct);
                BuildPlatformInfrastructure();
                _steps.Add("Events");
                Events = FrameworkEvents.Create(DevBuildFacts.IsDevelopment);
                Own(Events);

                BuildClocks();
                BuildSettings();
                BuildIdentity();
                _steps.Add("Camera");
                _camera = new ClientCamera();
                Own(_camera);

                _steps.Add("DevSession");
                DevSession = DevHooks.Current?.CreateSession() ?? NullDevSession.Instance;

                await BuildContentAsync(ct);
                ThrowIfUnavailable(ct);

                _steps.Add("Timeline");
                _timelineRunner = new GameTimelineRunner(WorldClock);

                _steps.Add("Config");
                Config = new ConfigService(LoadConfigBytesAsync,
                    candidateConfig: new CandidateConfigSource(Infrastructure.Files, () => Activation.ActiveGeneration));
                await Config.LoadAsync(ct);
                ThrowIfUnavailable(ct);

                _steps.Add("Map");
                Map = new MapProvider(Config);

                BuildMeta();
                BuildInput();
                BuildUI(ct);
                ThrowIfUnavailable(ct);
                BuildBattle();
                ThrowIfUnavailable(ct);
                BuildSession();
                BuildProcedure();
                ThrowIfUnavailable(ct);
            }
            catch
            {
                ForceDispose();
                throw;
            }
        }

        public UniTask WireAsync(CancellationToken ct)
        {
            ThrowIfUnavailable(ct);
            _steps.Add("Wire");
            WireIdentity();
            _ui.RegisterModals();
            Input.RegisterBlocker(new IntentGate.BlockerKey("ui.modal", "模态 UI 打开——游戏意图被拦截"),
                () => UI.IsModalOpen);
            WirePageServices();
            ThrowIfUnavailable(ct);

            _stats.Capture(_rootScope.Token, Infrastructure.Commands, Infrastructure.Dispatcher as IModuleStats,
                Events, WorldClock, UIClock, _timelineRunner, UI, Entities, _battle.Audio, _battle.Vfx, _machine);
            Own(DevHooks.Current?.Decorate(Infrastructure.Commands, DevSession, Scenes, Input, _simParamsOverrides,
                _battleLogContext, _stats.View));
            ThrowIfUnavailable(ct);
            _frameSteps = new Action<float>[]
            {
                Infrastructure.Dispatcher.Tick,
                WorldClock.Tick,
                UIClock.Tick,
                _ui.ClockDriver.Tick,
                UI.Tick,
                _timelineRunner.Tick,
                _battle.Vfx.Tick,
                _ui.Dialogs.Tick,
                _ui.ToastTicker.Tick,
                Events.Tick,
                Infrastructure.Commands.Tick,
                _machine.Tick,
            };
            return UniTask.CompletedTask;
        }

        internal UniTask OpenStartupLandingAsync(CancellationToken ct)
        {
            ThrowIfUnavailable(ct);
            if (_frameSteps == null || _machine.Started)
                throw new InvalidOperationException("首屏必须在帧驱动就绪后、运行期流程启动前打开");

            PageFlow.Landing landing = DevSession.DirectToTrainingEnabled
                ? PageFlow.Landing.None
                : MetaLogin.IsConfigured ? PageFlow.Landing.Login : PageFlow.Landing.Offline;
            return _pageFlow.OpenLandingAsync(landing, ct);
        }

        private void BuildPlatformInfrastructure()
        {
            _steps.Add("PlatformInfrastructure");
            Infrastructure = FrameworkInfrastructure.Create(FrameworkInfrastructureOptions.FromDevBuild());
            Own(Infrastructure);
            Own(Infrastructure.Logger.BindContextProvider(_battleLogContext.CaptureFields));
        }

        private void BuildClocks()
        {
            _steps.Add("Clocks");
            FrameworkClocks clocks = FrameworkClocks.Create(Infrastructure.WallClock);   // 墙钟与日志 sink 共实例
            WorldClock = clocks.World;
            UIClock = clocks.UI;
            UIAnimationClock.Bind(UIClock);
        }

        private void BuildSettings()
        {
            _steps.Add("Settings");
            Settings = new SettingService(Infrastructure.Files);
            Settings.Load();
            Own(new DelegatedDisposable(Settings.SaveIfDirty));

            GameSettings = new GameSettings(Settings, Application.isMobilePlatform);

            // 视角偏好单实例：设置门面 Refresh 与战斗域只读共用。
            Look = new LookPreferences(GameSettings);

            _lifetime.OnShutdown(Settings.Save);
        }

        /// <summary>身份上下文：Build/Schema 的唯一构造点。</summary>
        private void BuildIdentity()
        {
            _steps.Add("Identity");
            var build = new BuildIdentity(
                LiteSync.Protocol.BuildHash.Value,
                Application.version,
                Application.platform.ToString(),
                channel: string.Empty,
                bridgeApiVersion: 0);

            // 0 = 未声明（协议/Sim 轴尚无单源常量；Off 下不参与数值比较）。
            var schema = new SchemaIdentity(
                protocolVersion: 0,
                simVersion: 0,
                configSchemaVersion: 0,
                saveSchemaVersion: ActivationRecord.CurrentSchemaVersion);

            Identity = new IdentityContext(build, schema);
        }

        private UniTask BuildContentAsync(CancellationToken ct)
        {
            _steps.Add("Content");
            var files = Infrastructure.Files;
            var (content, scenes) = _createContent(files);
            _content = new ClientContent(content, scenes);
            Own(_content);
            _content.Build(DeployBake, files, Infrastructure.Json, Identity);
            _cacheMaintenance = new ContentCacheMaintenance(Content, files, Activation);
            _lifetime.OnShutdown(_content.ShutdownAsync);
            return _content.PrepareAsync(ct);
        }

        private async UniTask<byte[]> LoadConfigBytesAsync(string location, CancellationToken ct)
        {
            using var lease = await Content.AcquireAsync<TextAsset>(location, ct: ct);
            return lease.Asset.bytes;
        }

        private void BuildInput()
        {
            _steps.Add("Input");
            var source = _createInput();
            Input = new InputService();
            Own(new DelegatedDisposable(() =>
            {
                try { (source as IDisposable)?.Dispose(); }
                finally { Input.ResetAll(); }
            }));
            Input.SetSource(source);
        }

        private void BuildUI(CancellationToken ct)
        {
            _steps.Add("UI");
            _ui = new ClientUi(Content, Config, GameSettings, UIClock);
            Own(_ui);
            _lifetime.OnShutdown(_ui.Dispose);
            _ui.Build(ct, ThrowIfUnavailable);
        }

        private void BuildBattle()
        {
            _steps.Add("Battle");
            _battle = new BattleServices();
            Own(_battle);
            _lifetime.OnShutdown(_battle.Dispose);
            _battle.Build(_rootScope, Content, WorldClock, UIClock, Infrastructure.Commands,
                Input, Camera, Config, Identity.Diagnostics, _battleLogContext, DevSession, Look,
                () => DevHooks.Diagnostics, () => DevHooks.Current?.CreateBattleOverlay());
        }

        private void BuildSession()
        {
            _steps.Add("Session");
            var transport = new ProductTransportFactory(MetaEntry, DevSession, Config);

            Func<int, SimMapData> mapsFn = id => Map.GetMap(id);
            Func<int, int> resolveMapId = BattleScenes.ResolveMapId;
            MatchSessions = new MatchSessionFactory(
                _rootScope, transport.Create, Identity.Handshake,
                _battle.ClientFactory, mapsFn, resolveMapId,
                () => Accounts != null && Accounts.IsOpen ? Accounts.Scope : _rootScope);
        }

        private void BuildProcedure()
        {
            _steps.Add("Procedure");
            CancellationToken rootToken = _rootScope.Token;
            _roomBridge = new RoomBridge();

            _pageFlow = new PageFlow(_ui.Nav, UI, _battle.Settlement);
            var recovery = new ErrorRecoveryService(
                new AppRecoveryActions(cache: _cacheMaintenance));

            var lifetime = new RoomFlowLifetime(rootToken);
            var roomRecovery = new RoomRecoveryFlow(_pageFlow, _ui.Feedback, rootToken);
            lifetime.RecoveryStep = roomRecovery.RecoverAsync;
            ProcedureFlow flow = null;
            try
            {
                _machine = CreateMachine(rootToken, recovery, lifetime);
                flow = new ProcedureFlow(_machine, _roomTickets, lifetime, rootToken);
                Own(flow);
            }
            catch
            {
                if (flow != null) flow.Dispose();
                else lifetime.Dispose();
                throw;
            }

            _procedureFlow = flow;
            _accountReentry = new AccountReentry(flow, flow, Accounts, _pageFlow);

            // 退出时使在途恢复代次失效（不触发导航）；后登记 = 逆序执行时更早跑。
            _lifetime.OnShutdown(_pageFlow.InvalidateRecovery);
        }

        private StageMachine<ProcedureId, ProcedureArgs> CreateMachine(
            CancellationToken rootToken, ErrorRecoveryService recovery, RoomFlowLifetime lifetime)
        {
            _procedureBattle = new ProcedureBattle(Input, Camera, _battle.Commands, BattleViews, _roomBridge,
                lifetime, rootToken, requireCamera: true, runs: _battle.Runs, pages: _pageFlow, scenes: Scenes,
                maps: Map, feedback: _ui.Feedback, devSession: DevSession,
                offlineTraining: new OfflineTrainingFactory(_rootScope, Map, Config.TableCombatValues, Config.Weapons));
            return new StageMachine<ProcedureId, ProcedureArgs>("Procedure",
                (ProcedureId.Main, new ProcedureMain(rootToken, _pageFlow, dev: DevSession)),
                (ProcedureId.Match, new ProcedureMatch(MatchSessions,
                    lifetime, _ui.Feedback, rootToken)),
                (ProcedureId.Battle, _procedureBattle),
                (ProcedureId.Error, new ProcedureError(rootToken, recovery)));
        }

        private void BuildMeta()
        {
            _steps.Add("Meta");
            var deploy = MetaDeployConfig.Load(Environment.GetCommandLineArgs(), DeployBake.ReadArgs());
            MetaEntry = deploy;
            Func<string> accountDeviceId = string.IsNullOrEmpty(deploy.DeviceId)
                ? (Func<string>)(() => SystemInfo.deviceUniqueIdentifier)
                : () => deploy.DeviceId;
            LiteGame.Account.Http.MetaHttpClient http = deploy.HasMeta
                ? new LiteGame.Account.Http.MetaHttpClient(deploy.MetaUrl, deploy.TimeoutSeconds, Infrastructure.Json)
                : null;
            LiteGame.Account.Http.IAccountMetaClient accountClient = http != null
                ? new LiteGame.Account.Http.AccountMetaClient(http, Infrastructure.Json)
                : null;
            LiteGame.Lobby.Http.ILobbyMetaClient lobbyClient = http != null
                ? new LiteGame.Lobby.Http.LobbyMetaClient(http, Infrastructure.Json)
                : null;
            _metaLogin = new MetaLoginService(accountClient, accountDeviceId, deploy.MetaUrl, Identity);
            _accountDomain = new AccountDomain(_rootScope, _metaLogin,
                reentryProvider: () => _accountReentry);
            _rootScope.Register(_accountDomain);
            _accountLogin = new LiteGame.Account.AccountLogin(_accountDomain, _metaLogin);
            _lobbyAccount = new LiteGame.Lobby.Http.LobbyAccountSession(lobbyClient, Identity, _accountDomain,
                template: deploy.RoomTemplate, gmKey: deploy.RoomGmKey);
            _roomTickets = new AccountTicketSource(_accountDomain, _lobbyAccount, _metaLogin);
            _lifetime.OnShutdown(() => _accountDomain.Close(AccountCloseReason.Shutdown));
        }

        private void WireIdentity()
        {
            Identity.BindContent(() => new ContentIdentity(
                Activation.ActiveGeneration.ReleaseId,
                Activation.ActiveGeneration.Value,
                Activation.Current.ConfirmedRevision,
                Config.GameplayDigestBase,
                _battle.RootMotionDigest));
        }

        private void WirePageServices()
        {
            var nav = _ui.Nav;
            var ui = UI;
            var settings = new ProductSettings(GameSettings, Settings, _battle.Audio, Look);
            var lobby = new LobbySession(Accounts, MetaLogin, _lobbyAccount,
                _procedureFlow, () => Config.Tables);
            var pageContexts = new Dictionary<int, PageServices>();
            Action<int, PageServices> bind = pageContexts.Add;

            LoginPageServices.RegisterPage(bind, nav, ui, _accountLogin);
            OfflinePageServices.RegisterPage(bind, nav, ui, _accountLogin.IsConfigured, TryStartOfflineTraining);
            LobbyPageServices.RegisterPages(bind, nav, ui, lobby, Map, _procedureFlow, (IRoomView)_roomBridge);
            SettingsPageServices.RegisterPage(bind, nav, ui, settings, _accountLogin, _ui.ConfirmRouter,
                _procedureFlow, _procedureBattle.TryLeaveOfflineTraining);
            ResultPageServices.RegisterPage(bind, nav, ui, _pageFlow.ReturnToLobbyFromSettlement);

            _ui.BindPageContexts(pageContexts);
        }

        private bool TryStartOfflineTraining()
        {
            if (!_machine.Started || _machine.Current != ProcedureId.Main || _machine.HasPending) return false;
            return _machine.Request(ProcedureId.Battle,
                ProcedureArgs.ForOfflineTraining(_pageFlow.CloseOfflineMenuAsync, _pageFlow.ShowOfflineMenuAsync));
        }

        /// <summary>按声明顺序传递同一真实帧间隔；关闭开始后停止后续调用。</summary>
        public void Tick(float realDelta)
        {
            if (_frameSteps == null) return;
            foreach (var tick in _frameSteps)
            {
                if (!CanTick) return;
                tick(realDelta);
            }
        }

        private void ThrowIfUnavailable(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _rootScope?.Token.ThrowIfCancellationRequested();
            if (_lifetime.IsClosing) throw new ObjectDisposedException(nameof(CompositionRoot));
            if (_rootScope == null) throw new InvalidOperationException("组合根尚未开始构造");
        }

        private bool CanTick => _frameSteps != null && !_lifetime.IsClosing && !_rootScope.Token.IsCancellationRequested;

        public UniTask DisposeAsync(CancellationToken ct)
        {
            StopFrames();
            return _lifetime.ShutdownAsync(ct);
        }

        public void ForceDispose()
        {
            StopFrames();
            _lifetime.ForceDispose();
        }

        private void StopFrames()
        {
            _frameSteps = null;
            _stats.Dispose();
        }

        private void Own(IDisposable resource)
        {
            if (resource == null) return;
            if (_lifetime.IsClosing || _rootScope.Token.IsCancellationRequested)
            {
                resource.Dispose();
                ThrowIfUnavailable(default);
            }
            _lifetime.Own(resource);
        }
    }
}
