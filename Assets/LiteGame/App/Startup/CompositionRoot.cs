using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
using System;
using UnityEngine;
using LiteFramework.Adapters.YooAsset;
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
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Patch;
using LiteFramework.Services.Entity;
using LiteFramework.Services.Scene;
using LiteFramework.Services.Settings;
using LiteFramework;
using LiteSim.Config;
using LiteSim.Map;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Contracts;
using LiteGame.App.GameFlow.Battle;
using LiteGame.App.GameFlow.Recovery;
using LiteGame.App.GameFlow.Stages;
using LiteGame.App.Startup.Development;
using LiteGame.App.UI;
using LiteGame.Battle.Combat.Config.Logic;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Input.Presentation;
using LiteGame.Battle.Session.Entry.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Room;
using LiteGame.Battle.Settlement.Presentation;
using LiteGame.Battle.ShootingRange.Presentation;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.World.Map.Logic.Contracts;
using LiteGame.Battle.World.Map.Logic;
using LiteGame.Battle;
using LiteGame.Bootstrap.Content;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Presentation;
using LiteGame.Business.Lobby.Records.Logic;
using LiteGame.Business.Lobby.Records.Presentation;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Http;
using LiteGame.Business.Lobby.Rooms.Logic;
using LiteGame.Business.Lobby.Rooms.Presentation;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.Business.Settings.Preferences.Presentation;
using LiteGame.App.Content.Config;
using LiteGame.App.Content;
using LiteGame.HotFramework.UI.Anim;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.App.Startup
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
        private AccountLogin _accountLogin;
        private LobbyAccountSession _lobbyAccount;
        private IRoomTicketSource _roomTickets;
        private RoomBridge _roomBridge;
        private IAccountReentry _accountReentry;
        private PageFlow _pageFlow;
        private BattleFlowController _procedureFlow;
        private ProcedureBattle _procedureBattle;

        private ITimelineRunner _timelineRunner;
        private StageMachine<ProcedureId, ProcedureArgs> _machine;
        private Action<float>[] _frameSteps;
        private IDevDecoration _devDecoration;

        internal CompositionRoot(
            Func<IFileStore, (IContentService Content, ISceneService Scenes)> createContent = null,
            Func<IIntentSource> createInput = null)
        {
            _createContent = createContent ?? CreateContent;
            _createInput = createInput ?? (() => new NewInputIntentSource(lookPreferences: Look));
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
                Map = new MapProvider(() => Config.Tables?.TbMap);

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
            _devDecoration = DevHooks.Current?.Decorate(Infrastructure.Commands, Scenes, Input, _simParamsOverrides,
                _battleLogContext, _stats.View,
                startLocalBattle: request => _procedureFlow.StartLocal(request),
                leaveMatch: () => _procedureFlow.LeaveMatch(),
                isInLocalBattle: () => _procedureFlow.HasLocalBattle,
                isInMain: () => _machine.Current == ProcedureId.Main);
            Own(_devDecoration);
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

            PageFlow.Landing landing = (DevHooks.Current?.IsDirectLocalBattleEnabled ?? false)
                ? PageFlow.Landing.None
                : MetaLogin.IsConfigured ? PageFlow.Landing.Login : PageFlow.Landing.Offline;
            return _pageFlow.OpenLandingAsync(landing, ct);
        }

        private void BuildPlatformInfrastructure()
        {
            _steps.Add("PlatformInfrastructure");
            var options = FrameworkInfrastructureOptions.FromDevBuild();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-startup-smoke") >= 0)
                options = new FrameworkInfrastructureOptions(options.IsDevelopment, LogLevel.Info, options.InstallStructuredLog);
            Infrastructure = FrameworkInfrastructure.Create(options);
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
            _lifetime.OnShutdown(UIAnimationClock.ResetForEditorReload);
        }

        private void BuildSettings()
        {
            _steps.Add("Settings");
            Settings = new SettingService(Infrastructure.Files);
            Settings.Load();
            Own(new DelegatedDisposable(Settings.SaveIfDirty));

            GameSettings = new GameSettings(Settings, Application.isMobilePlatform);

            // 视角偏好单实例：订阅设置变更领域事件，战斗域只读共用。
            Look = new LookPreferences(GameSettings, Events);
            Own(Look);

            _lifetime.OnShutdown(Settings.Save);
        }

        /// <summary>身份上下文：Build/Schema 的唯一构造点。</summary>
        private void BuildIdentity()
        {
            _steps.Add("Identity");
            var build = new BuildIdentity(
                LiteProtocol.BuildHash.Value,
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
            _ui = new ClientUi(Content, Config, GameSettings, UIClock, Events);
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
            IDevAssembly devAssembly = DevHooks.Current;
            _battle.Build(_rootScope, Content, WorldClock, UIClock, Infrastructure.Commands,
                Input, Camera, Config, Identity.Diagnostics, _battleLogContext, Look,
                () => DevHooks.Diagnostics, () => devAssembly?.CreateBattleOverlay(),
                devAssembly?.LaserSightOverride, devAssembly?.DamageNumbersEnabled,
                devAssembly != null ? (Action<LiteSim.Match.MatchTestRules>)devAssembly.AttachMatchRules : null,
                devAssembly != null ? (Action<LiteSim.Match.MatchTestRules>)devAssembly.DetachMatchRules : null);
        }

        private void BuildSession()
        {
            _steps.Add("Session");
            var transport = new ProductTransportFactory(MetaEntry, Config);

            Func<int, MapData> mapsFn = id => Map.GetMap(id);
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
            _roomBridge = new RoomBridge(Events);

            _pageFlow = new PageFlow(_ui.Nav, UI, _battle.Settlement);
            var recovery = new ErrorRecoveryService(
                new AppRecoveryActions(cache: _cacheMaintenance));

            var lifetime = new RoomFlowLifetime(rootToken);
            var roomRecovery = new RoomRecoveryFlow(_pageFlow, _ui.Feedback, rootToken);
            lifetime.RecoveryStep = roomRecovery.RecoverAsync;
            BattleFlowController flow = null;
            try
            {
                _machine = CreateMachine(rootToken, recovery, lifetime);
                flow = new BattleFlowController(_machine, _roomTickets, lifetime, rootToken);
                Own(flow);
            }
            catch
            {
                if (flow != null) flow.Dispose();
                else lifetime.Dispose();
                throw;
            }

            _procedureFlow = flow;
            var reentry = new AccountReentry(flow, flow, Accounts, _pageFlow, Events);
            Own(reentry);
            _accountReentry = reentry;

            // 退出时使在途恢复代次失效（不触发导航）；后登记 = 逆序执行时更早跑。
            _lifetime.OnShutdown(_pageFlow.InvalidateRecovery);
        }

        private StageMachine<ProcedureId, ProcedureArgs> CreateMachine(
            CancellationToken rootToken, ErrorRecoveryService recovery, RoomFlowLifetime lifetime)
        {
            _procedureBattle = new ProcedureBattle(new ProcedureBattleDeps
            {
                Input = Input,
                Camera = Camera,
                Commands = _battle.Commands,
                Views = BattleViews,
                RoomSession = _roomBridge,
                Lifetime = lifetime,
                RootToken = rootToken,
                RequireCamera = true,
                Runs = _battle.Runs,
                Pages = _pageFlow,
                Scenes = Scenes,
                Maps = Map,
                Feedback = _ui.Feedback,
                OfflineTraining = new OfflineTrainingFactory(_rootScope, Map, Config.TableCombatValues,
                    Config.Weapons, Config.Strategy.Rules, DevHooks.Current?.CreateLocalBattleSimulation),
            });
            return new StageMachine<ProcedureId, ProcedureArgs>("Procedure",
                (ProcedureId.Main, new ProcedureMain(rootToken)),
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
            MetaHttpClient http = deploy.HasMeta
                ? new MetaHttpClient(deploy.MetaUrl, deploy.TimeoutSeconds, Infrastructure.Json)
                : null;
            IAccountMetaClient accountClient = http != null
                ? new AccountMetaClient(http, Infrastructure.Json, inviteCode: deploy.InviteCode)
                : null;
            ILobbyMetaClient lobbyClient = http != null
                ? new LobbyMetaClient(http, Infrastructure.Json)
                : null;
            _metaLogin = new MetaLoginService(accountClient, accountDeviceId, deploy.MetaUrl, Identity);
            _accountDomain = new AccountDomain(_rootScope, _metaLogin, Events);
            _rootScope.Register(_accountDomain);
            _accountLogin = new AccountLogin(_accountDomain, _metaLogin);
            _lobbyAccount = new LobbyAccountSession(lobbyClient, Identity, _accountDomain,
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
            var audioApplier = new AudioSettingsApplier(_battle.Audio, Events);
            Own(audioApplier);
            audioApplier.Apply(GameSettings);
            var settings = new ProductSettings(GameSettings, Settings, Events, Look);
            var lobby = new LobbySession(Accounts, MetaLogin, _lobbyAccount,
                _procedureFlow, id => Config.Tables.TbMap?.GetOrDefault(id)?.Name);
            var pageContexts = new Dictionary<int, PageServices>();
            Action<int, PageServices> bind = pageContexts.Add;

            LoginPageServices.RegisterPage(bind, nav, ui, _accountLogin);
            OfflinePageServices.RegisterPage(bind, nav, ui, _accountLogin.IsConfigured, TryStartOfflineTraining);
            LobbyPageServices.RegisterPages(bind, nav, ui, lobby, GetLobbyMaps, _procedureFlow, _roomBridge,
                _lobbyAccount, TryStartOfflineTraining);
            bind(PageIds.Page_Records, new RecordsPageServices(nav, ui, RecordsModule.CreateQuery(MetaLogin, _lobbyAccount)));
            SettingsPageServices.RegisterPage(bind, nav, ui, settings, _accountLogin, _ui.ConfirmRouter,
                _procedureFlow);
            ResultPageServices.RegisterPage(bind, nav, ui, _pageFlow.ReturnToLobbyFromSettlement);

            _ui.BindPageContexts(pageContexts);
        }

        private IReadOnlyList<LobbyMapOption> GetLobbyMaps()
        {
            var options = Map.Options;
            var maps = new LobbyMapOption[options.Count];
            for (int i = 0; i < maps.Length; i++)
                maps[i] = new LobbyMapOption(options[i].Id, options[i].Name);
            return maps;
        }

        private bool TryStartOfflineTraining()
            => _procedureFlow.StartLocal(new LocalBattleRequest(MapTableProjection.TrainingMapId,
                LocalBattleRule.ShootingRange, seed: 1)).Ok;

        /// <summary>按声明顺序传递同一真实帧间隔；关闭开始后停止后续调用。</summary>
        public void Tick(float realDelta)
        {
            if (!CanTick) return;
            _devDecoration?.Tick();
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
