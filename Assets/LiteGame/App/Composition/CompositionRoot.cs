using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Animation;
using LiteFramework.Hosting.Abstractions;
using LiteFramework.UI;
using LiteGame.Modules.Battle;
using LiteGame.Modules.Battle.Abstractions.Run;
using LiteGame.Modules.Battle.Abstractions.Settlement;
using LiteGame.Modules.Battle.Abstractions.View;
using LiteGame.Modules.Battle.Hosting.Client;
using LiteGame.Modules.Battle.SubModules.ArenaSubModule.Catalog;
using LiteGame.Modules.Battle.SubModules.ArenaSubModule.RootMotion;
using LiteGame.Modules.Battle.SubModules.CommandsSubModule;
using LiteGame.Modules.Battle.SubModules.CombatSubModule.Abstractions;
using LiteGame.Modules.Battle.SubModules.HudSubModule.Crosshair;
using LiteGame.Modules.Battle.SubModules.SessionSubModule;
using LiteGame.Modules.Battle.SubModules.SettlementSubModule;
using LiteGame.Modules.Battle.SubModules.SetupSubModule;
using LiteGame.Modules.Camera;
using LiteGame.Modules.Config;
using LiteGame.Modules.Dev;
using LiteGame.Modules.Dev.FallbacksSubModule;
using LiteGame.Modules.Input;
using LiteGame.Modules.Map;
using LiteGame.Modules.Meta.Abstractions;
using LiteGame.Modules.Meta.Abstractions.Account;
using LiteGame.Modules.Meta.Client;
using LiteGame.Modules.Meta.Client.Account;
using LiteGame.Modules.Meta.Client.Session;
using LiteGame.Modules.Meta.Config;
using LiteGame.Modules.Settings;
using LiteGame.Modules.Shared;
using LiteGame.Modules.UI;
using LiteGame.Modules.UI.Pages;
using LiteNet;
using LiteSim;
using UnityEngine;

namespace LiteGame.App.Composition
{
    /// <summary>
    /// 产品线性组合根（《客户端目标架构总设计》§2）：从上往下读就是构造顺序，没有注册表、没有拓扑排序。
    /// 三段生命周期：<see cref="BuildAsync"/>（构造）、<see cref="WireAsync"/>（后绑定）、
    /// <see cref="DisposeAsync"/>（逆序 await 异步关闭 → 逆序 Dispose 同步资源）／
    /// <see cref="ForceDispose"/>（跳过异步关闭、只逆序 Dispose 同步资源；<c>ForceReleaseRoot</c> 语义，幂等不抛）。
    /// 顺序约束（调用方必须知道）：
    /// 1) 平台基础设施最先——<c>FrameworkInfrastructure.Create</c> 内含 <c>Log.Install</c> 与结构化日志安装，是进程级静态副作用；
    /// 2) 时钟早于任何 UI 动效消费——<c>UIAnimationClock.Bind</c> 是静态绑定，必须先于 DOTween 轨驱动构造；
    /// 3) 设置最前段加载——<c>SettingService.Load</c> 是装配期磁盘 IO，必须早于 UI/音频服务构造；
    /// 4) 内容早于配置/地图/联机入口/输入/UI——<c>IContentService</c> 是配置字节通道与租约来源（<c>ContentTrustAnchors.ApplyTo</c>
    ///    是**一次**锚点登记副作用，不得在别处重放）；
    /// 5) 联机入口早于输入/UI——部署快照与登录域是会话/页面装配面的上游；
    /// 6) UI 最后——主题资产是**装配期异步装载**（租约），故 UI 单元是 <c>BuildAsync</c> 里唯一的 <c>await</c> 点。
    /// 关闭序由 <c>_async</c>（逆序 await）+ <c>_sync</c>（逆序 Dispose）表达，与构造序相反。
    /// 装配不产生全局可变状态：本类只在进程内构造一次，装配完成后不再接受登记。
    /// </summary>
    internal sealed class CompositionRoot : IClientCompositionRoot
    {
        /// <summary>成功构造的同步资源（按构造顺序追加，释放时逆序；同引用只登记一次）。</summary>
        private readonly List<IDisposable> _sync = new List<IDisposable>();

        /// <summary>异步关闭动作（按构造顺序追加，关闭时逆序 await；全部跑完才放同步资源）。
        /// **逆序语义**：后登记的先执行——需要"先 A 后 B"时必须**先登记 B、后登记 A**。</summary>
        private readonly List<Func<CancellationToken, UniTask>> _async = new List<Func<CancellationToken, UniTask>>();

        private readonly List<string> _steps = new List<string>();

        private readonly Func<ICameraService> _createCamera;
        private readonly Func<IFileStore, IContentService> _contentFactory;
        private readonly Func<IContentService, ISceneService> _sceneFactory;
        private readonly Func<string, IFileStore, IHealthProbe> _configHealthProbeFactory;
        private readonly Func<string, IFileStore, IHealthProbe> _codeHealthProbeFactory;
        private readonly Func<IContentService, IFileStore, ActivationTransactionStore, IConfigService> _configFactory;
        private readonly Func<IDevSession, IIntentSource> _intentSourceFactory;
        private readonly Func<IRoomSessionBridge> _roomBridgeFactory;
        private readonly Func<IBattleDevDiagnostics> _devDiagnostics;
        private readonly Func<IBattleDevOverlay> _devOverlay;
        private readonly IAnimationBackendFactory _animationBackendFactory;
        private readonly Func<SimParamsOverrides> _simParams;
        private SettingService _settings;
        private ICameraService _camera;
        private GameObject _cameraHost;
        private ISceneService _scenes;
        private IIntentSource _inputSource;
        private ConfirmDialogRouter _confirmRouter;
        private UIService _uiService;
        private UINavigationController _nav;
        private DialogService _dialogs;
        private FeedbackService _feedback;
        private IDisposable _themeLease;
        private UIThemeAsset _themeAsset;
        private PageServices _pageServices;
        private MetaEntryConfig _metaEntry;
        private MetaLoginService _metaLogin;
        private AccountDomain _accountDomain;
        private IRoomTicketSource _roomTickets;
        private PrefabLeaseCache _prefabs;
        private AudioService _audio;
        private EntityService _entities;
        private VfxService _vfxService;
        private RootMotionDigestHolder _rootMotionDigest;
        private ClientScope _rootScope;                                 // 根作用域（装配期捕获；Build 期不求值其令牌）
        private IRoomSessionBridge _roomBridge;                         // 流程端口与页面读口同实例
        private IAccountReentry _accountReentry;                        // BuildProcedure 产出；BuildMeta 的后绑定闭包读它
        private PageFlow _pageFlow;
        private bool _disposed;

        /// <param name="deployBake">包内烙入读取件（**单实例、只读一次**：内容链本轮用，联机链同批用，不得各建一份）。</param>
        /// <param name="contentFactory">内容服务实现工厂（YooAsset 适配器由 AppComposition 构造——组合根只认端口）。</param>
        /// <param name="sceneFactory">场景句柄服务实现工厂（包句柄由内容服务持有）。</param>
        /// <param name="configHealthProbeFactory">候选配置语义探针工厂（进健康聚合）。</param>
        /// <param name="codeHealthProbeFactory">热更程序集健康探针工厂（null = 不挂该探针）。</param>
        /// <param name="configFactory">配置服务（表投影）工厂。</param>
        /// <param name="intentSourceFactory">意图设备源工厂（New Input System 适配器）。</param>
        /// <param name="createCamera">相机服务工厂（Cinemachine 适配器由 AppComposition 构造——组合根只认端口）。</param>
        /// <param name="roomBridgeFactory">房间会话装订口工厂（<c>IRoomSessionBridge</c> 与页面读口
        /// <c>IRoomView</c> 同实例；<see cref="BuildProcedure"/> 创建后由 <see cref="WirePageServices"/> 读同一份）。</param>
        /// <param name="devDiagnostics">开发诊断实现提供者（null = 发布形态不登记诊断）。</param>
        /// <param name="devOverlay">开发叠加层来源（null = 发布形态）。</param>
        /// <param name="animationBackendFactory">动画后端工厂（适配器由 AppComposition 构造——组合根只认端口）。</param>
        /// <param name="simParams">判定参数覆写面提供者（实例归 AppComposition；容器登记在 <see cref="WireSimParams"/>）。
        /// **本组合根只在构造传输时转交与装订登记**——求值点是进房单点，装配期门恒假。</param>
        internal CompositionRoot(
            DeployBake deployBake,
            Func<IFileStore, IContentService> contentFactory,
            Func<IContentService, ISceneService> sceneFactory,
            Func<string, IFileStore, IHealthProbe> configHealthProbeFactory,
            Func<string, IFileStore, IHealthProbe> codeHealthProbeFactory,
            Func<IContentService, IFileStore, ActivationTransactionStore, IConfigService> configFactory,
            Func<IDevSession, IIntentSource> intentSourceFactory,
            Func<ICameraService> createCamera,
            Func<IRoomSessionBridge> roomBridgeFactory,
            Func<SimParamsOverrides> simParams,
            Func<IBattleDevDiagnostics> devDiagnostics = null,
            Func<IBattleDevOverlay> devOverlay = null,
            IAnimationBackendFactory animationBackendFactory = null)
        {
            DeployBake = deployBake ?? throw new ArgumentNullException(nameof(deployBake));
            _contentFactory = contentFactory ?? throw new ArgumentNullException(nameof(contentFactory));
            _sceneFactory = sceneFactory ?? throw new ArgumentNullException(nameof(sceneFactory));
            _configHealthProbeFactory = configHealthProbeFactory ?? throw new ArgumentNullException(nameof(configHealthProbeFactory));
            _codeHealthProbeFactory = codeHealthProbeFactory;
            _configFactory = configFactory ?? throw new ArgumentNullException(nameof(configFactory));
            _intentSourceFactory = intentSourceFactory ?? throw new ArgumentNullException(nameof(intentSourceFactory));
            _createCamera = createCamera ?? throw new ArgumentNullException(nameof(createCamera));
            _roomBridgeFactory = roomBridgeFactory ?? throw new ArgumentNullException(nameof(roomBridgeFactory));
            _simParams = simParams ?? throw new ArgumentNullException(nameof(simParams));
            _devDiagnostics = devDiagnostics;
            _devOverlay = devOverlay;
            _animationBackendFactory = animationBackendFactory;
        }

        /// <inheritdoc />
        public IReadOnlyList<string> Steps => _steps;

        // ---- 产物（internal 只读：后续步骤经此接线；不暴露可变 setter）----

        internal FrameworkInfrastructure Infrastructure { get; private set; }

        internal EventBus Events { get; private set; }

        internal IWorldClock WorldClock { get; private set; }

        internal IUIClock UIClock { get; private set; }

        internal SettingService Settings => _settings;

        internal GameSettings GameSettings { get; private set; }

        internal LookPreferences Look { get; private set; }

        internal IdentityContext Identity { get; private set; }

        internal ICameraService Camera => _camera;

        internal IDevSession DevSession { get; private set; }

        /// <summary>包内烙入读取件（单实例；内容链与联机链同批共用）。</summary>
        internal DeployBake DeployBake { get; }

        internal IContentService Content { get; private set; }

        /// <summary>场景句柄服务（关闭期先 <c>ReleaseAll</c> 再释放内容，之后本属性为 null）。</summary>
        internal ISceneService Scenes => _scenes;

        /// <summary>激活事务记录（配置表链与补丁流程共用同一实例）。</summary>
        internal ActivationTransactionStore Activation { get; private set; }

        internal IConfigService Config { get; private set; }

        internal IMapProvider Map { get; private set; }

        internal IInputService Input { get; private set; }

        internal IPageDirectory PageDirectory { get; private set; }

        /// <summary>UI 能力（页面栈/层级组/转场；页面逻辑＝prefab 自带 C# 组件）。</summary>
        internal UIService UI => _uiService;

        /// <summary>产品导航单写者入口（页面开/关/Back 的唯一协调者）。</summary>
        internal UINavigationController Nav => _nav;

        internal DialogService Dialogs => _dialogs;

        internal FeedbackService Feedback => _feedback;

        /// <summary>页面装配面（<see cref="WireAsync"/> 才成型——它依赖 Meta/Battle/Procedure 的产物）。</summary>
        internal PageServices Pages => _pageServices;

        /// <summary>联机入口部署快照（单一实例；会话段消费同一份）。</summary>
        internal MetaEntryConfig MetaEntry => _metaEntry;

        internal MetaLoginService MetaLogin => _metaLogin;

        internal AccountDomain Accounts => _accountDomain;

        internal IRoomTicketSource RoomTickets => _roomTickets;

        /// <summary>战斗域命令端口（流程 → 战斗；流程阶段构造注入）。</summary>
        internal IBattleCommands BattleCommands { get; private set; }

        /// <summary>视图组工厂端口（流程只认端口；每局再注入 account 作用域/开发叠加层/传送分发）。</summary>
        internal IBattleViewGroupFactory BattleViews { get; private set; }

        /// <summary>对局运行工厂端口（流程 Match/Battle 阶段用）。</summary>
        internal IBattleRunFactory BattleRuns { get; private set; }

        /// <summary>结算摘要端口（冻结结果 → 结算页排行行表；流程/页面流共用同一实现）。</summary>
        internal ISettlementSummary Settlement { get; private set; }

        /// <summary>Match 会话工厂（具体返回类型供装配点直用；端口 <c>IMatchSessionFactory</c> 另登记）。</summary>
        internal MatchSessionFactory MatchSessions { get; private set; }

        // ---- 构造 ----

        /// <inheritdoc />
        public UniTask BuildAsync(ClientContext context, CancellationToken ct)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            return BuildGuardedAsync(context, ct);
        }

        /// <summary>失败回滚：任一步抛异常 → 逆序释放已成功部分 → 重抛
        /// （"只关闭已经成功的部分"由列表长度保证，不靠框架记账）。</summary>
        private async UniTask BuildGuardedAsync(ClientContext context, CancellationToken ct)
        {
            try
            {
                BuildPlatformInfrastructure(context);
                BuildEvents(context);
                BuildClocks(context);
                BuildSettings(context);
                BuildIdentity(context);
                BuildCamera(context);
                BuildDevSession(context);
                BuildContent(context);
                BuildTimeline(context);
                BuildConfig(context);
                BuildMap(context);
                BuildMeta(context);
                BuildInput(context);
                await BuildUIAsync(context, ct);                            // 主题资产装配期装载（唯一 await 点）
                BuildBattle(context);                                       // 要 UIService.ThemeAssetProvider
                BuildSession(context);                                      // 要 Battle 的 IBattleClientFactory
                BuildProcedure(context);                                    // 应用壳：流程机 + 页面流 + 恢复 + 账号重入
                ct.ThrowIfCancellationRequested();
            }
            catch
            {
                ForceDispose();
                throw;
            }
        }

        /// <inheritdoc />
        public UniTask WireAsync(ClientContext context, CancellationToken ct)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            // 后绑定阶段（全部装配段已初始化、装配面未密封）：构造环在此一次性接上。
            _steps.Add("Wire");
            WireIdentity();
            WireModals();
            WireInputGate();
            WireSimParams(context);                     // 先于开发装饰：装饰要读判定参数覆写实例
            WireDevDecoration(context);
            WirePageServices(context);
            WireAccountReentry(context);
            WireFrameOrder(context);                    // 帧序声明 + 校验（必须在容器 Seal 之前，见方法注释）
            ct.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        // ---- 各单元：从上往下读即启动顺序 ----

        /// <summary>① 平台基础设施：<c>Log.Install</c> 是进程级静态副作用，必须最先。</summary>
        private void BuildPlatformInfrastructure(ClientContext context)
        {
            _steps.Add("PlatformInfrastructure");
            _rootScope = context.RootScope;                                 // 装配期捕获（Build 期不改动、不求值令牌）
            Infrastructure = FrameworkInfrastructure.Create(FrameworkInfrastructureOptions.FromDevBuild());
            Own(Infrastructure);

            // 只登记有生产消费者的端口：ILog / IWallClock 无取件人，不再入容器。
            context.Put<IFileStore>(Infrastructure.Files);
            context.Put<IJsonCodec>(Infrastructure.Json);
            context.Put<CommandBus>(Infrastructure.Commands);                // 具体键（战斗域/组合根取件）
            context.Put<ICommandBus>(Infrastructure.Commands);               // 端口键（与具体键同实例）
            // 帧序成员：FrameSchedule 的计划表按类型校验登记，是本批仍在用的取件人。
            context.Put<IMainThreadDispatcher>(Infrastructure.Dispatcher);
        }

        /// <summary>② 事件域：根总线唯一产出方（字段保留，供后续 Battle/Procedure 接线）。</summary>
        private void BuildEvents(ClientContext context)
        {
            _steps.Add("Events");
            Events = FrameworkEvents.Create(DevBuildFacts.IsDevelopment);
            Own(Events);                                                    // 关闭时清订阅/排队
            context.Put<EventBus>(Events);
        }

        /// <summary>③ 时钟域：双轨时钟分域（逻辑轨受时停/变速，UI 轨不受）+ 墙钟。</summary>
        private void BuildClocks(ClientContext context)
        {
            _steps.Add("Clocks");
            FrameworkClocks clocks = FrameworkClocks.Create(Infrastructure.WallClock);   // 墙钟与日志 sink 共实例
            WorldClock = clocks.World;
            UIClock = clocks.UI;
            context.Put<IWorldClock>(WorldClock);
            context.Put<IUIClock>(UIClock);
            UIAnimationClock.Bind(UIClock);                                 // 静态绑定：先于任何 DotweenUIClockDriver 构造
        }

        /// <summary>④ 设置：装配期加载磁盘偏好（必须早于 UI/音频服务构造）；退出时回写。</summary>
        private void BuildSettings(ClientContext context)
        {
            _steps.Add("Settings");
            _settings = new SettingService(context.Require<IFileStore>());
            _settings.Load();                                               // 装配期磁盘 IO
            context.Put<SettingService>(_settings);

            GameSettings = new GameSettings(_settings, Application.isMobilePlatform);
            context.Put<GameSettings>(GameSettings);

            // 视角偏好单实例：具体键供设置门面 Refresh（改灵敏度即生效），端口键供战斗域只读。
            Look = new LookPreferences(GameSettings);
            context.Put<LookPreferences>(Look);
            context.Put<ILookPreferences>(Look);

            _async.Add(_ => CloseSettings());                               // 关闭期保存（逆序 await）
        }

        /// <summary>⑤ 身份上下文：Build/Schema 的唯一构造点。</summary>
        private void BuildIdentity(ClientContext context)
        {
            _steps.Add("Identity");
            var build = new BuildIdentity(
                BuildHash.Value,
                Application.version,
                Application.platform.ToString(),
                channel: string.Empty,
                UIApiManifest.ApiVersion);

            // 0 = 未声明（协议/Sim 轴尚无单源常量；Off 下不参与数值比较）。
            var schema = new SchemaIdentity(
                protocolVersion: 0,
                simVersion: 0,
                configSchemaVersion: 0,
                saveSchemaVersion: ActivationRecord.CurrentSchemaVersion);

            Identity = new IdentityContext(build, schema);
            context.Put<IdentityContext>(Identity);
        }

        /// <summary>⑥ 主相机 + 相机服务：只保证"有投影面"（构图/档位/跟随归 vcam 场景配置）。</summary>
        private void BuildCamera(ClientContext context)
        {
            _steps.Add("Camera");
            Own(new DelegatedDisposable(DisposeCameraResources));             // 先关服务再销毁自建主相机

            EnsureCamera();
            _camera = _createCamera();
            context.Put<ICameraService>(_camera);

            if (_camera is IRenderCameraSource cameraSource && !cameraSource.HasCamera)
                Log.Info($"[Camera] 启动场景暂无虚拟相机：{cameraSource.LastResolveReason}——"
                         + "切到配了 vcam 的场景后会自动接线（相机配置归场景）", LogTag.Camera);
        }

        /// <summary>⑦ 开发会话端口（无 Dev 程序集 = 全关空实现）。</summary>
        private void BuildDevSession(ClientContext context)
        {
            _steps.Add("DevSession");
            DevSession = DevHooks.Current?.CreateSession() ?? NullDevSession.Instance;
            context.Put<IDevSession>(DevSession);
        }

        /// <summary>⑧ 内容：YooAsset 适配 + 场景句柄 + 激活事务 + 热更链（配置/程序集字节通道与租约来源）。
        /// <c>ContentTrustAnchors.ApplyTo</c> 是**一次**锚点登记副作用——本单元只在此处执行。</summary>
        private void BuildContent(ClientContext context)
        {
            _steps.Add("Content");
            IFileStore files = context.Require<IFileStore>();
            IJsonCodec json = context.Require<IJsonCodec>();
            IdentityContext identity = context.Require<IdentityContext>();

            Content = _contentFactory(files);
            if (Content is not IGenerationSink generationSink)
                throw new InvalidOperationException("内容服务实现必须同时实现 IGenerationSink（代次推进端口）");

            Activation = new ActivationTransactionStore(new FileActivationRecordIO(files: files));
            _scenes = _sceneFactory(Content);

            context.Put<IContentService>(Content);
            context.Put<ActivationTransactionStore>(Activation);
            context.Put<ISceneService>(_scenes);
            // 清缓存实现面（恢复动作消费）；进程级实例。
            context.Put<IContentCacheMaintenance>(new ContentCacheMaintenance(Content, files, Activation));

            BuildPatchChain(context, files, json, identity, generationSink);

            // 入口资产探针（真实实体入口，走与运行时同一条租约通道）。
            context.Put(new AssetsHealthProbe(Content, new[] { BattleViewPaths.DefaultEntityPrefab }));

            // 异步关闭：先收场景句柄再关内容——两段在同一个委托内串行，登记顺序不可拆成两条。
            _async.Add(ShutdownContentAsync);
        }

        /// <summary>热更链生产装配（候选源分支 + 信任面 + 编排器）：本件只装配，不跑补丁。
        /// <paramref name="generationSink"/> 与内容服务同实例（确认/回退时推进加载代次）。</summary>
        private void BuildPatchChain(ClientContext context, IFileStore files, IJsonCodec json,
            IdentityContext identity, IGenerationSink generationSink)
        {
            ContentCdnConfig deploy = ContentDeployConfig.Load(
                Environment.GetCommandLineArgs(), DeployBake.ReadArgs());
            string candidateRoot = ReleaseLayout.CandidateRootRelative;
            ICandidateFetcher fetcher;
            ICandidateProvider provider;
            Func<ReleaseManifest, DownloadPlan> planFactory;
            if (deploy.HasCdn)
            {
                var source = new DownloadSource("cdn", deploy.BaseUrl);
                fetcher = new HttpCandidateFetcher(candidateRoot, deploy.TimeoutSeconds, files);
                provider = new HttpCandidateProvider(deploy.BaseUrl, deploy.OfferPath, json, deploy.TimeoutSeconds);
                planFactory = manifest => new DownloadPlan(manifest, new[] { source });
                Log.Info($"内容通道：CDN {deploy.BaseUrl}（信封 {deploy.OfferPath}）", LogTag.Content);
            }
            else
            {
                fetcher = new LocalDirectoryCandidateFetcher(candidateRoot, files);
                provider = new FileSystemCandidateProvider(json, files: files);
                planFactory = null;                       // PatchRunner 默认计划（本地通道只清点落盘、不消费来源）
                Log.Info("内容通道：本地信封（未配置 CDN）", LogTag.Content);
            }

            var trustedKeys = new TrustedKeyStore();
            int anchors = ContentTrustAnchors.ApplyTo(trustedKeys);                  // 锚点已 provisioning
            Log.Info($"内容信任锚：{anchors} 个（keyId → 验签器；未登记/已撤销 → 拒）", LogTag.Content);

            var coordinator = new PatchCoordinator(
                Activation,
                new FileSystemCandidateFileSource(candidateRoot, files),
                // 空间预检探**内容将写入的卷**——候选根即写入目标（FileSystem 相对路径，
                // 卷归属与 RootPath 同卷：RootPath = Application.persistentDataPath）。
                new WriteProbeDiskSpaceProbe(candidateRoot, files: files),
                fetcher,
                new CompositeHealthCheck(
                    new CandidateConfigHealthProbe(candidateRoot, ReleaseLayout.ConfigPaths, json, files),
                    _configHealthProbeFactory(candidateRoot, files),
                    _codeHealthProbeFactory?.Invoke(candidateRoot, files)),
                new ContentActivator(Content),
                generationSink);                                                 // 确认/回退时推进加载代次

            // 补丁编排器是流程阶段的取件方（ProcedurePatch）；协调器只被它持有，不再单独入容器。
            context.Put(new PatchRunner(
                provider,
                identity.CreatePlayerCapabilities(),
                Activation,
                coordinator,
                trustedKeys.AsResolver(),                                        // keyId → 验签器；未登记/已撤销 → null → 拒（§6）
                budget: null,
                planFactory: planFactory));
        }

        /// <summary>⑨ 时间轴：世界时钟驱动的动作序列执行器（帧序成员，本批仍由 <c>FrameSchedule</c> 编排）。</summary>
        private void BuildTimeline(ClientContext context)
        {
            _steps.Add("Timeline");
            // 只登记端口键：帧序成员按类型计划表校验（<see cref="WireFrameOrder"/> 声明
            // <c>ITimelineRunner</c>），具体键无取件人故不入容器。
            context.Put<ITimelineRunner>(new GameTimelineRunner(WorldClock));
        }

        /// <summary>⑩ 配置：表投影数据源（页面目录生成物/注册表填充依赖）。
        /// 不接覆写合并口（工厂内部传 null）：覆写合并已下移到进房时点。</summary>
        private void BuildConfig(ClientContext context)
        {
            _steps.Add("Config");
            Config = _configFactory(Content, context.Require<IFileStore>(), Activation);
            context.Put<IConfigService>(Config);
        }

        /// <summary>⑪ 地图：地图提供者（已装载表链 → 判定图，两端同源投影）。只提供能力，不含业务。</summary>
        private void BuildMap(ClientContext context)
        {
            _steps.Add("Map");
            var map = new MapProvider(Config);
            Map = map;
            context.Put<IMapProvider>(map);
        }

        /// <summary>⑫ 输入服务：设备 → 意图 → 三个门 的协调者（设备源由组合根注入并 <c>SetSource</c>）。</summary>
        private void BuildInput(ClientContext context)
        {
            _steps.Add("Input");
            // 释放归属先登记：初始化中途失败时也能回收设备源（与段作用域同语义）。
            Own(new DelegatedDisposable(DisposeInputResources));

            var service = new InputService();
            _inputSource = _intentSourceFactory(DevSession);                 // 设备源：本局规则经读口注入
            service.SetSource(_inputSource);                                 // 装配期副作用：动作图已 Enable
            Input = service;
            context.Put<IInputService>(service);
        }

        /// <summary>⑬ UI 能力：页面目录 + <see cref="UIService"/>（页面逻辑＝prefab 自带 C# 组件）+ 导航/弹窗/反馈/提示。
        /// 主题资产是**装配期装载**（异步 + 租约）：页面装配时零等待，租约在页面全关之后归还。
        /// <c>pageContextProvider</c> 传闭包读本类字段 <see cref="_pageServices"/>——页面装配面在
        /// <see cref="WireAsync"/> 才成型（它依赖 Meta/Battle/Procedure 的产物），首次页面打开远在其后。</summary>
        private async UniTask BuildUIAsync(ClientContext context, CancellationToken ct)
        {
            _steps.Add("UI");
            PageDirectory = UIPageDirectory.Instance;                       // 页面目录端口（生成物适配，无状态共享实例）
            context.Put(PageDirectory);

            _confirmRouter = new ConfirmDialogRouter();                     // 确认缝：本单元产口，反馈服务装配后绑定实现
            context.Put(_confirmRouter);
            context.Put<IConfirmDialog>(_confirmRouter);

            Func<ILocalizationService> localeProvider = BuildLocaleProvider(Config);
            Func<UIThemeAsset> themeProvider = await TryLoadThemeProviderAsync(Content, ct);   // 失败降级 null（页面保持烘焙值）
            _uiService = new UIService(PageDirectory,
                loadPrefab: (location, token) => LoadPrefabLeaseAsync(Content, location, token),
                // 转场策略**必须显式传**（《客户端总设计》§5.1 逻辑边界）：UIService 默认为零动效 InstantTransition。
                transitionStrategy: new FadeSlideTransition(),
                localeProvider: localeProvider,                          // 页面索引 BindLocale 注入缝
                themeProvider: themeProvider,                            // 主题注入缝（UIStyleRef/IThemeBound）
                pageContextProvider: _ => _pageServices,                  // 页面上下文注入缝（WireAsync 后才有值）
                showToast: text => (_feedback ?? throw new InvalidOperationException("反馈服务尚未装配")).ShowToast(text));
            context.Put(_uiService);
            _nav = new UINavigationController(_uiService);                   // 产品导航的单写者入口
            _uiService.Focus.PlatformBack = () => _nav.BackAsync();          // 平台返回统一口径：ESC→协调者→导航器 Back 链
            context.Put(_nav);

            // UI 自持配套件：UI 时钟驱动（无资源，入容器只为帧序）+ 弹窗/反馈/提示。
            // 弹窗/反馈由**本组合根**持有并释放（创建者即释放者；容器只作取件面）。
            context.Put(new DotweenUIClockDriver(UIClock));
            _dialogs = new DialogService(_uiService, nav: _nav);
            context.Put(_dialogs);
            Own(_dialogs);
            _feedback = new FeedbackService(_uiService, _dialogs, _nav);
            context.Put(_feedback);
            Own(_feedback);
            context.Put(new ToastTicker(() => _feedback.ToastHost));
            _confirmRouter.Bind((title, message, okText, cancelText)
                => _feedback.ConfirmAsync(title, message, okText, cancelText));

            // 关闭序（_async 逆序执行 = 后登记的先跑）：先登记"解绑 + 主题租约归还"，后登记 UIService 关闭
            // ⇒ 实际执行序 = 页面全关（ShutdownAsync）→ 解绑 + 租约归还。颠倒登记即"租约先于页面销毁"。
            _async.Add(_ => { DisposeUIResources(); return UniTask.CompletedTask; });
            _async.Add(_ => ShutdownUIServiceAsync());
        }

        /// <summary>⑮ 战斗域：战斗自持的表现内核（租约缓存/实体/声音/世界 VFX）+ 会话与对局工厂 + 视图组工厂。
        /// 依赖 ⑬ UI（主题资产提供者 <c>ThemeAssetProvider</c>）——故排在 <see cref="BuildUIAsync"/> 之后。
        /// 释放序实体 → 音频 → VFX → 租约（先收使用者再放租约），见 <see cref="DisposeBattleResources"/>。</summary>
        private void BuildBattle(ClientContext context)
        {
            _steps.Add("Battle");
            // 释放归属先登记：初始化中途失败（缺服务/注册冲突）时也能回收已建内核（与段作用域同语义）。
            _async.Add(_ => { DisposeBattleResources(); return UniTask.CompletedTask; });

            _prefabs = new PrefabLeaseCache(Content);                       // 资源归属＝本组合根
            _audio = new AudioService();
            _audio.BindClocks(WorldClock, UIClock);                          // 淡变分域（§7 时钟表）
            _entities = new EntityService(_prefabs.GetAsync) { HostScope = _rootScope };   // 实体作用域挂根（宿主退出级联）
            _vfxService = new VfxService(
                loader: _prefabs.GetAsync,
                clock: WorldClock,
                catalog: new VfxCatalog(),
                budget: VfxBudget.Default());

            context.Put(_prefabs);                                          // 租约缓存驻留面（HeldLocations 诊断/内存实测读）
            context.Put(_entities);
            context.Put(_audio);
            context.Put(_vfxService);
            context.Put<IVfxService>(_vfxService);                          // 接口键（HUD/消费方只经端口取；与具体键同实例）

            // 流程→战斗的命令端口（具体键入容器供 <see cref="WireFrameOrder"/> 的帧序声明取同一实例）。
            BattleCommands = new BattleCommands(context.Require<CommandBus>());
            context.Put<IBattleCommands>(BattleCommands);

            // 根位移摘要登记口：装配期单实例；对局装载 rootmotion.bin 成功时写入摘要（身份面经端口读）。
            _rootMotionDigest = new RootMotionDigestHolder();
            context.Put(_rootMotionDigest);
            context.Put<IRootMotionContentDigest>(_rootMotionDigest);

            // 客户端工厂端口：Battle 域是唯一 `new BattleClient` 处——会话域经本口建客户端。
            context.Put<IBattleClientFactory>(new BattleClientFactory());

            // 对局运行工厂：Match/运行会话的构造与所有权归 Battle 域；流程只认端口。
            Func<BattleStrategyProfile> strategy = () => Config.Strategy;   // 延迟到对局/装配点（Preload 之后）
            var domainFactory = new BattleDomainFactory(
                Input,
                () => Config.GameplayDigestBase,
                Identity.Diagnostics);
            context.Put<IBattleDomainFactory>(domainFactory);
            BattleRuns = new BattleRunFactory(domainFactory, DevSession, _devDiagnostics?.Invoke());
            context.Put<IBattleRunFactory>(BattleRuns);

            // 结算摘要端口：冻结结果 → 结算页排行行表（全序/名次与局内排行榜同一实现）——流程只认端口。
            Settlement = new SettlementSummary(() => strategy().Rank);
            context.Put<ISettlementSummary>(Settlement);

            // 视图组工厂：战斗域自持的装配点（流程只认端口；每局再注入 account 作用域/开发叠加层/传送分发）。
            BattleViews = new BattleViewGroupFactory(
                Content, Input, Camera,
                _vfxService, WorldClock, _audio, context.Require<CommandBus>(),
                new CrosshairFeelProfile(Config),
                _uiService.ThemeAssetProvider,                // HUD 状态色主题注入
                DevSession,                                    // dev 投影读本局规则（实例端口）
                Look,                                          // 视角手感偏好（设置单元单实例）
                _rootMotionDigest,                             // 根位移摘要登记口（对局装载写入）
                _devOverlay,                                   // 开发叠加层来源（发布 null）
                _animationBackendFactory,                      // 动画后端工厂（适配器由组合根注入）
                strategy);                                     // 策略表投影（规则/排行/伤害数字参数）
            context.Put<IBattleViewGroupFactory>(BattleViews);
        }

        /// <summary>战斗表现内核释放（组合根关闭/回滚时调用）：
        /// 实体 → 音频 → VFX → 租约（先收使用者再放租约）。</summary>
        private void DisposeBattleResources()
        {
            _entities?.Shutdown();                       // 取消在途加载 + 连锁回收活体 + 排空实例池
            _entities = null;
            _audio?.Shutdown();                          // 总线全局停止 + [Audio] 根销毁
            _audio = null;
            _vfxService?.Shutdown();                     // 取消在途加载 + 回收活体 + 排空池 + 清缓存引用
            _vfxService = null;
            _prefabs?.ReleaseAll();                      // 战斗域 prefab 租约归零（最后：先收使用者再放租约）
            _prefabs = null;
        }

        /// <summary>⑰ 会话：账号会话工厂＋传输工厂端口（账号所有权归 Meta；对局运行归 Battle）。
        /// 判定参数覆写面由构造参数转交（实例归 AppComposition），求值点恒在进房单点——
        /// <c>SimParamsGate</c>/<c>SimParamsActivation</c> 每局一次，装配期求门恒假。
        /// 账号作用域委托是**进房时求值**的闭包，不在装配期读 <c>AccountDomain.IsOpen</c>。</summary>
        private void BuildSession(ClientContext context)
        {
            _steps.Add("Session");
            Func<uint> gameplayDigestBase = () => Config.GameplayDigestBase;
            var transport = new ProductTransportFactory(
                MetaEntry, gameplayDigestBase, Map, DevSession, Config, _simParams);
            context.Put<ITransportFactory>(transport);

            Func<int, SimMapData> mapsFn = id => Map.GetMap(id);
            Func<int, int> resolveMapId = BattleScenes.ResolveMapId;
            MatchSessions = new MatchSessionFactory(
                _rootScope, transport.Create, Identity.Handshake,
                context.Require<IBattleClientFactory>(), mapsFn, resolveMapId,
                () => Accounts != null && Accounts.IsOpen ? Accounts.Scope : _rootScope);
            context.Put<IMatchSessionFactory>(MatchSessions);
        }

        /// <summary>⑱ 应用壳：流程机（阶段表）＋ 页面流 ＋ 错误恢复 ＋ 账号重入 ＋ 房间桥。
        /// 「flow 是 lifetime 的唯一 Dispose owner」保持原语义：只 Own(flow)，lifetime 不进释放列表；
        /// 构造失败时二选一回收（flow 已建则 flow.Dispose，否则 lifetime.Dispose）。</summary>
        private void BuildProcedure(ClientContext context)
        {
            _steps.Add("Procedure");
            CancellationToken rootToken = _rootScope.Token;
            _roomBridge = _roomBridgeFactory();                             // 同实例：流程端口 + 页面读口
            context.Put(_roomBridge);

            _pageFlow = new PageFlow(Nav, UI, Settlement);
            var recovery = new ErrorRecoveryService(
                new AppRecoveryActions(cache: context.Require<IContentCacheMaintenance>()));
            context.Put(recovery);

            var lifetime = new RoomFlowLifetime(rootToken);
            lifetime.RecoveryStep = operation => RecoverRoomAsync(operation, _pageFlow, Feedback, rootToken);
            ProcedureFlow flow = null;
            try
            {
                var machine = CreateMachine(context, rootToken, recovery, lifetime);
                context.Put(machine);
                flow = new ProcedureFlow(machine, RoomTickets, lifetime, rootToken);
                Own(flow);                                                  // flow 是 lifetime 的唯一 Dispose owner
            }
            catch
            {
                if (flow != null) flow.Dispose();
                else lifetime.Dispose();
                throw;
            }

            context.Put<IRoomFlow>(flow);
            context.Put<IAccountLoginControl>(flow);
            _accountReentry = new AccountReentry(flow, flow, Accounts, _pageFlow);
            context.Put<IAccountReentry>(_accountReentry);

            // 退出时使在途恢复代次失效（不触发导航）；后登记 = 逆序执行时更早跑。
            _async.Add(_ => { _pageFlow?.InvalidateRecovery(); return UniTask.CompletedTask; });
        }

        /// <summary>阶段表：每阶段只吃端口/阶段实例，依赖从组合根字段与容器取件面取。</summary>
        private StageMachine<ProcedureId, ProcedureArgs> CreateMachine(ClientContext context,
            CancellationToken rootToken, ErrorRecoveryService recovery, RoomFlowLifetime lifetime)
        {
            return new StageMachine<ProcedureId, ProcedureArgs>("Procedure",
                (ProcedureId.Launch, new ProcedureLaunch(rootToken)),
                (ProcedureId.Patch, new ProcedurePatch(Content, Activation,
                    context.Require<PatchRunner>(), rootToken, context.Require<AssetsHealthProbe>(), recovery)),
                (ProcedureId.Preload, new ProcedurePreload(Config, UI,
                    rootToken, Feedback)),
                (ProcedureId.Main, new ProcedureMain(rootToken, _pageFlow, MetaLogin,
                    dev: DevSession)),
                (ProcedureId.Match, new ProcedureMatch(context.Require<IMatchSessionFactory>(),
                    lifetime, Feedback, rootToken)),
                (ProcedureId.Battle, new ProcedureBattle(Input,
                    Camera, BattleCommands, BattleViews, _roomBridge,
                    lifetime, rootToken, requireCamera: true,
                    runs: BattleRuns,
                    pages: _pageFlow,
                    scenes: Scenes,
                    maps: Map,
                    feedback: Feedback,
                    devSession: DevSession)),
                (ProcedureId.Error, new ProcedureError(rootToken, recovery)));
        }

        /// <summary>房间操作清理完成后的唯一页面恢复：失败先反馈再大厅；正常终态按 completed 进结算/大厅。</summary>
        private static async UniTask RecoverRoomAsync(RoomFlowOperation operation, PageFlow pages,
            FeedbackService feedback, CancellationToken rootToken)
        {
            if (rootToken.IsCancellationRequested || operation == null || operation.RecoverySuppressed) return;
            if (pages == null || pages.IsLoginOpen
                || !pages.IsRecoveryGenerationCurrent(operation.RecoveryGeneration)) return;

            if (operation.RecoveryFailed)
            {
                if (feedback != null)
                {
                    using CancellationTokenSource feedbackCts =
                        CancellationTokenSource.CreateLinkedTokenSource(rootToken, operation.Token);
                    try
                    {
                        await feedback.ShowErrorAsync(operation.RecoveryErrorTitle, operation.RecoveryErrorMessage,
                            retryable: false, mergeKey: "room.recovery", ct: feedbackCts.Token);
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        Log.Error($"[Procedure] 房间失败反馈未完成（继续回大厅）:{ex.Message}", LogTag.Procedure);
                    }
                }
                else
                {
                    Log.Warning($"[Procedure] 房间失败反馈未接线（FeedbackService 缺失）："
                        + $"{operation.RecoveryErrorTitle}/{operation.RecoveryErrorMessage}", LogTag.Procedure);
                }
            }

            if (rootToken.IsCancellationRequested || operation.RecoverySuppressed || pages.IsLoginOpen) return;
            if (!pages.IsRecoveryGenerationCurrent(operation.RecoveryGeneration)) return;
            pages.OnMatchEnded(operation.RecoveryCompleted, operation.RecoveryResult,
                operation.RecoveryPlayerId, operation.RecoveryGeneration);
        }

        /// <summary>⑭ 联机入口（局外业务）：部署快照 + 登录域 + 端口面（房间/登录/重入的上游）。
        /// 账户域登记在**根作用域**（关服兜底释放），关闭期由 <c>_async</c> 先 <c>Close(Shutdown)</c>。</summary>
        private void BuildMeta(ClientContext context)
        {
            _steps.Add("Meta");
            _metaEntry = MetaDeployConfig.Load(Environment.GetCommandLineArgs(), DeployBake.ReadArgs());   // 单实例（会话段消费）
            context.Put(_metaEntry);

            MetaEntryConfig deploy = _metaEntry;
            Func<string> accountDeviceId = string.IsNullOrEmpty(deploy.DeviceId)
                ? (Func<string>)(() => SystemInfo.deviceUniqueIdentifier)
                : () => deploy.DeviceId;
            IMetaClient client = deploy.HasMeta
                ? new UnityMetaClient(deploy.MetaUrl, deploy.TimeoutSeconds, context.Require<IJsonCodec>())
                : null;
            _metaLogin = new MetaLoginService(client, accountDeviceId, deploy.MetaUrl, context.Require<IdentityContext>());
            context.Put(_metaLogin);
            context.Put<IMetaConfigFacts>(_metaLogin);

            // 账户域的重入口在 BuildProcedure 才产出——这里只传后绑定闭包（开账户时才求值），
            // 不改 AccountDomain 本身。容器仍在（双写中间态），故 RootScope + Services 照旧。
            _accountDomain = new AccountDomain(context.RootScope, context.Services,
                template: deploy.RoomTemplate, gmKey: deploy.RoomGmKey,
                reentryProvider: () => _accountReentry);
            context.Put<IAccountDomain>(_accountDomain);
            context.RootScope.Register(_accountDomain);                      // 根作用域登记（保留原语义）

            _roomTickets = new AccountTicketSource(_accountDomain, _metaLogin);
            context.Put<IRoomTicketSource>(_roomTickets);

            _async.Add(_ => CloseAccountDomainAsync());
        }

        // ---- 后绑定（WireAsync 专用）----

        /// <summary>内容身份绑定（只此一次）：内容/配置装配完成后，身份上下文用同一份 Activation/Config 事实回答。
        /// 根位移摘要经战斗侧端口 <see cref="IRootMotionContentDigest"/> 取（首个对局装载前为空字符串——
        /// 此时没有对局在跑，不参与准入；身份面不引战斗域类型）。</summary>
        private void WireIdentity()
        {
            Identity.BindContent(() => new ContentIdentity(
                Activation.ActiveGeneration.ReleaseId,
                Activation.ActiveGeneration.Value,
                Activation.Current.ConfirmedRevision,
                Config.GameplayDigestBase,
                _rootMotionDigest.Digest));
        }

        /// <summary>模态登记（生产装配——与测试同口径）：错误/确认两个弹窗。设置页（表单 15）不在此登记：
        /// 它须经生成页面目录反查（单源），而本装订点早于 ProcedurePreload 的表装载——登记随放行闸口就位。</summary>
        private void WireModals()
        {
            UI.RegisterModal(Feedback.ErrorFormId);
            UI.RegisterModal(Feedback.ConfirmFormId);
        }

        /// <summary>输入拦截源（ui.modal）：模态 UI 打开时拦游戏意图。拦截键登记一次、跨对局常驻。</summary>
        private void WireInputGate()
        {
            Input.RegisterBlocker(
                new IntentGate.BlockerKey("ui.modal", "模态 UI 打开——游戏意图被拦截"), () => UI.IsModalOpen);
        }

        /// <summary>判定参数覆写面装订：登记进容器（调参面板/编辑器导出器共用），**此处不求门**——
        /// 装配完成时本地测试模式还没开启（门恒假），求值点是进房单点（每局创建传输前一次，
        /// 见 <c>ProductTransportFactory</c>）；运行期取件一律经容器。
        /// 实例归 <c>AppComposition</c>，这里经 <c>_simParams</c> 取同一引用（工厂返回同一字段）。</summary>
        private void WireSimParams(ClientContext context)
        {
            context.Put(_simParams());
        }

        /// <summary>开发装配（GM 命令/弱网/调试内核）整段归 LiteGame.Dev，经钩子装饰；发布形态无 Dev 程序集 = 不装饰。
        /// 句柄归本组合根 <see cref="Own"/>（创建者即释放者，关闭时逆序释放）。
        /// **必须在容器 <c>Seal()</c> 之前**：装饰会往容器登记弱网/网络调试/调试内核并读判定参数覆写实例。</summary>
        private void WireDevDecoration(ClientContext context)
        {
            IDisposable decoration = DevHooks.Current?.Decorate(new DevServices
            {
                Context = context.Services,
                Commands = Infrastructure.Commands,
                Services = context.Services,
                Session = DevSession,
                Scenes = Scenes,
                Input = Input,
            });
            Own(decoration);
        }

        /// <summary>页面装配面成环点：<see cref="UIService"/> 构造时 <c>pageContextProvider</c> 只捕获本类，
        /// 页面打开时才读 <see cref="_pageServices"/>；本方法把环闭在此处（依赖 Meta/Battle/Procedure 的产物）。
        /// 设置门面（<see cref="ProductSettings"/>）同点构造：构造即全量应用持久化值（启动生效点），
        /// 同一实例即页面端口（<c>ISettingsPagePort</c>）。</summary>
        private void WirePageServices(ClientContext context)
        {
            var settings = new ProductSettings(
                context.Require<GameSettings>(), context.Require<SettingService>(),
                context.Require<AudioService>(), context.Require<LookPreferences>());
            context.Put(settings);

            var meta = new MetaSession(context.Require<IAccountDomain>(), context.Require<MetaLoginService>(),
                context.Require<IRoomFlow>(), () => Config.Tables);
            // RoomBridge 同时实现 IRoomSessionBridge 与 IRoomView——页面读口用同一实例（同源同帧）。
            _pageServices = new PageServices(_nav, _uiService, _confirmRouter, meta, Map,
                (IRoomView)_roomBridge, settings);
        }

        /// <summary>账户域重入后绑定：<see cref="BuildProcedure"/> 产出的 <c>IAccountReentry</c>
        /// 已存入 <see cref="_accountReentry"/>；账户域构造时收的是延迟闭包，开账户时才求值。
        /// 本方法只保留装订点（容器登记仍由 <c>BuildProcedure</c> 完成，避免双写）。</summary>
        private void WireAccountReentry(ClientContext context)
        {
            // 后绑定由 AccountDomain.reentryProvider 闭包读 _accountReentry，无需在此重复登记。
        }

        /// <summary>帧驱动序单点声明（12 项）：各段只 <c>Put</c> 实例、不各自声明相对序——分段落声明会按段注册序
        /// 重排全局相对序（行为变更）。EventBus 置 CommandBus 前：到期事件先于排队命令/流程机派发。
        /// **必须早于容器 <c>Seal()</c>**：<c>FrameSchedule.SetOrder</c> 在密封后即拒绝修改。
        /// 本方法在 <see cref="WireAsync"/> 末尾执行，而 Seal 在 <c>ClientHost.InitializeAsync</c> 的装配末步。</summary>
        private void WireFrameOrder(ClientContext context)
        {
            FrameSchedule frames = context.Require<FrameSchedule>();
            frames.SetOrder(
                typeof(IMainThreadDispatcher), typeof(IWorldClock), typeof(IUIClock),
                typeof(DotweenUIClockDriver), typeof(UIService),
                typeof(ITimelineRunner),
                typeof(IVfxService), typeof(DialogService), typeof(ToastTicker),
                typeof(EventBus), typeof(ICommandBus),
                typeof(StageMachine<ProcedureId, ProcedureArgs>));
            frames.Validate();                          // 密封前校验帧计划覆盖（失败保留未密封，可诊断）
        }

        // ---- 关闭 ----

        /// <inheritdoc />
        public async UniTask DisposeAsync(CancellationToken ct)
        {
            if (_disposed) return;
            _disposed = true;

            Exception cancelled = null;
            try
            {
                // 阶段 ①：逆序 await 全部异步关闭——同步资源是它们的依赖，必须等它们跑完才放。
                for (int i = _async.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        await _async[i](ct);
                    }
                    catch (OperationCanceledException ex)
                    {
                        cancelled = ex;                                 // 有界等待：不起新的异步关闭，仍要放同步资源
                        break;
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "组合根异步关闭失败", LogTag.GameEntry);
                    }
                }
            }
            finally
            {
                // 阶段 ②：逆序 Dispose 同步资源（异步阶段被打断也必须完成）。
                ReleaseSync();
            }

            if (cancelled != null) throw cancelled;
        }

        /// <inheritdoc />
        public void ForceDispose()
        {
            _disposed = true;
            ReleaseSync();
        }

        /// <summary>登记同步资源（按引用去重：同一实例反复登记只释放一次）。</summary>
        private void Own(IDisposable resource)
        {
            if (resource == null) return;
            for (int i = 0; i < _sync.Count; i++)
                if (ReferenceEquals(_sync[i], resource)) return;
            _sync.Add(resource);
        }

        /// <summary>逆序释放同步资源；单项异常不阻断其余（强制路径不得抛——不变量优先于诊断）。</summary>
        private void ReleaseSync()
        {
            for (int i = _sync.Count - 1; i >= 0; i--)
            {
                try
                {
                    _sync[i].Dispose();
                }
                catch (Exception ex)
                {
                    try { Log.Warning("组合根同步资源释放失败：" + ex.GetType().Name, LogTag.GameEntry); }
                    catch (Exception) { /* 强制路径：日志不可用也不得抛 */ }
                }
            }
            _sync.Clear();
            _async.Clear();
        }

        /// <summary>设置回写（关闭期一次；<c>SettingService.Save</c> 自身吞异常不炸退出）。</summary>
        private UniTask CloseSettings()
        {
            _settings?.Save();
            return UniTask.CompletedTask;
        }

        /// <summary>内容关闭（顺序不可颠倒）：① 场景句柄归零 → ② 内容服务释放剩余租约/句柄。</summary>
        private UniTask ShutdownContentAsync(CancellationToken ct)
        {
            _scenes?.ReleaseAll();
            _scenes = null;
            return Content != null ? Content.ShutdownAsync(ct) : UniTask.CompletedTask;
        }

        /// <summary>UI 关闭（页面全关 + 缓存销毁 + 租约归零 + Root 销毁）；在解绑/主题租约归还**之前**跑。</summary>
        private UniTask ShutdownUIServiceAsync()
        {
            UniTask shutdown = _uiService != null ? _uiService.ShutdownAsync() : UniTask.CompletedTask;
            _uiService = null;
            return shutdown;
        }

        /// <summary>UI 同步资源归还（在 <see cref="ShutdownUIServiceAsync"/> 之后跑）：确认缝解绑 + 主题资产租约归还。
        /// 页面先销毁、主题引用后释放——主题资产是页面装配期的只读来源，不能先于页面拆。</summary>
        private void DisposeUIResources()
        {
            _confirmRouter?.Unbind();                         // 确认缝解除绑定（不留指向已拆服务的委托）
            _confirmRouter = null;
            _nav = null;
            _dialogs = null;                                  // 实例由本组合根 Own（逆序释放面在同步列表）
            _feedback = null;
            _themeLease?.Dispose();                           // 主题资产租约归还（引用计数递减）
            _themeLease = null;
            _themeAsset = null;
            _pageServices = null;
        }

        /// <summary>账户域关闭（宿主关停）：<c>Close(Shutdown)</c> 硬释放域内会话与服务域。</summary>
        private UniTask CloseAccountDomainAsync()
        {
            _accountDomain?.Close(AccountCloseReason.Shutdown);
            return UniTask.CompletedTask;
        }

        /// <summary>输入模块资源释放（顺序不可颠倒）：① 设备源 action map Disable + 资产销毁 →
        /// ② 服务引用/计数全清（关服语义）。</summary>
        private void DisposeInputResources()
        {
            (_inputSource as IDisposable)?.Dispose();
            _inputSource = null;
            (Input as InputService)?.ResetAll();
        }

        /// <summary>相机资源释放：先关服务再销毁自建主相机（vcam/Brain 归场景）。</summary>
        private void DisposeCameraResources()
        {
            _camera?.Shutdown();                                            // 只销毁自建的焦点目标
            _camera = null;
            if (_cameraHost != null)
            {
                LiteFramework.Services.UnityObjects.UnityObjects.Destroy(_cameraHost);
                _cameraHost = null;
            }
        }

        /// <summary>保证有一台主相机：场景里有（含 tag MainCamera）就用它，没有才建默认相机并告警。</summary>
        private void EnsureCamera()
        {
            UnityEngine.Camera scene = UnityEngine.Camera.main;
            if (scene != null) return;

            // 兜底必须出声：漏配主相机仍给投影面，但不再让"白板相机"冒充配置成功（资产问题不静默）。
            Log.Warning($"[Camera] 场景[{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}]"
                        + "无 MainCamera——已建默认相机兜底（构图/跟随全缺，请补场景资产）", LogTag.Camera);

            _cameraHost = new GameObject("[MainCamera]");
            _cameraHost.AddComponent<UnityEngine.Camera>();
            _cameraHost.tag = "MainCamera";
        }

        // ---- UI 装配细节（装配点职责：主题装载 / 语言服务 / prefab 租约通道）----

        /// <summary>主题资产一次装载：成功＝持租约到关闭、provider 返回缓存实例（页面装配时零等待）；
        /// **失败降级 null**＝不注入，页面保持 prefab 烘焙值（样式非关键路径——Log.Warning 一次，不阻断 UI 起服）。</summary>
        private async UniTask<Func<UIThemeAsset>> TryLoadThemeProviderAsync(IContentService content, CancellationToken ct)
        {
            try
            {
                var lease = await content.AcquireAsync<UIThemeAsset>(UIThemePaths.DefaultAssetPath, ct: ct);
                _themeLease = lease;
                _themeAsset = lease.Asset;
                UIThemeAsset cached = _themeAsset;
                return () => cached;
            }
            catch (Exception ex)
            {
                Log.Warning($"主题资产装载失败——UI 页面将保持 prefab 烘焙值（{UIThemePaths.DefaultAssetPath}）：{ex.Message}");
                return null;
            }
        }

        /// <summary>语言服务工厂（懒建 + 单实例——SetLocale 订阅者要求实例稳定）：tbltext 行经
        /// <see cref="LTextCatalog"/> 投射为目录；缺 key 开发期显 <c>[key]</c>（发布期回退占位）。
        /// 表未装载时访问 Tables 会抛——首次消费在 Show，Show 在 Preload 后。</summary>
        private static Func<ILocalizationService> BuildLocaleProvider(IConfigService config)
        {
            ILocalizationService service = null;
            return () =>
            {
                if (service == null)
                {
                    bool developmentMode = DevBuildFacts.IsDevelopment;
                    var built = new LocalizationService(LTextCatalog.Build(config.Tables),
                        LocalizationCatalog.SourceLocale, developmentMode);
                    built.OnMissingKey = key => Log.Warning($"LText 缺 key:{key}", LogTag.LText);
                    service = built;
                }
                return service;
            };
        }

        /// <summary>prefab 租约通道：内容服务 Acquire → AssetLease 转 IUIPrefabLease——
        /// UIService 不感知内容服务类型，只认可释放句柄（§3 资源适配边界）。</summary>
        private static async UniTask<IUIPrefabLease> LoadPrefabLeaseAsync(
            IContentService content, string location, CancellationToken ct)
        {
            var lease = await content.AcquireAsync<UnityEngine.GameObject>(location, ct: ct);
            return new ContentPrefabLease(lease);
        }
    }
}
