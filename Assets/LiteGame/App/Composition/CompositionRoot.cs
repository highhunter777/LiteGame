using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Hosting.Abstractions;
using LiteFramework.UI;
using LiteGame.Modules.Camera;
using LiteGame.Modules.Config;
using LiteGame.Modules.Dev;
using LiteGame.Modules.Dev.FallbacksSubModule;
using LiteGame.Modules.Input;
using LiteGame.Modules.Map;
using LiteGame.Modules.Settings;
using LiteGame.Modules.Shared;
using LiteNet;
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
    /// 4) 内容早于配置/地图/输入——<c>IContentService</c> 是配置字节通道与租约来源（<c>ContentTrustAnchors.ApplyTo</c>
    ///    是**一次**锚点登记副作用，不得在别处重放）；
    /// 5) 输入最后——设备源要开发会话端口（<c>IDevSession</c>），且 <c>SetSource</c> 是装配期副作用。
    /// 装配不产生全局可变状态：本类只在进程内构造一次，装配完成后不再接受登记。
    /// </summary>
    internal sealed class CompositionRoot : IClientCompositionRoot
    {
        /// <summary>成功构造的同步资源（按构造顺序追加，释放时逆序；同引用只登记一次）。</summary>
        private readonly List<IDisposable> _sync = new List<IDisposable>();

        /// <summary>异步关闭动作（按构造顺序追加，关闭时逆序 await；全部跑完才放同步资源）。</summary>
        private readonly List<Func<CancellationToken, UniTask>> _async = new List<Func<CancellationToken, UniTask>>();

        private readonly List<string> _steps = new List<string>();

        private readonly Func<ICameraService> _createCamera;
        private readonly Func<IFileStore, IContentService> _contentFactory;
        private readonly Func<IContentService, ISceneService> _sceneFactory;
        private readonly Func<string, IFileStore, IHealthProbe> _configHealthProbeFactory;
        private readonly Func<string, IFileStore, IHealthProbe> _codeHealthProbeFactory;
        private readonly Func<IContentService, IFileStore, ActivationTransactionStore, IConfigService> _configFactory;
        private readonly Func<IDevSession, IIntentSource> _intentSourceFactory;

        private SettingService _settings;
        private ICameraService _camera;
        private GameObject _cameraHost;
        private ISceneService _scenes;
        private IIntentSource _inputSource;
        private bool _disposed;

        /// <param name="deployBake">包内烙入读取件（**单实例、只读一次**：内容链本轮用，联机链下轮用，不得各建一份）。</param>
        /// <param name="contentFactory">内容服务实现工厂（YooAsset 适配器由 AppComposition 构造——组合根只认端口）。</param>
        /// <param name="sceneFactory">场景句柄服务实现工厂（包句柄由内容服务持有）。</param>
        /// <param name="configHealthProbeFactory">候选配置语义探针工厂（进健康聚合）。</param>
        /// <param name="codeHealthProbeFactory">热更程序集健康探针工厂（null = 不挂该探针）。</param>
        /// <param name="configFactory">配置服务（表投影）工厂。</param>
        /// <param name="intentSourceFactory">意图设备源工厂（New Input System 适配器）。</param>
        /// <param name="createCamera">相机服务工厂（Cinemachine 适配器由 AppComposition 构造——组合根只认端口）。</param>
        internal CompositionRoot(
            DeployBake deployBake,
            Func<IFileStore, IContentService> contentFactory,
            Func<IContentService, ISceneService> sceneFactory,
            Func<string, IFileStore, IHealthProbe> configHealthProbeFactory,
            Func<string, IFileStore, IHealthProbe> codeHealthProbeFactory,
            Func<IContentService, IFileStore, ActivationTransactionStore, IConfigService> configFactory,
            Func<IDevSession, IIntentSource> intentSourceFactory,
            Func<ICameraService> createCamera)
        {
            DeployBake = deployBake ?? throw new ArgumentNullException(nameof(deployBake));
            _contentFactory = contentFactory ?? throw new ArgumentNullException(nameof(contentFactory));
            _sceneFactory = sceneFactory ?? throw new ArgumentNullException(nameof(sceneFactory));
            _configHealthProbeFactory = configHealthProbeFactory ?? throw new ArgumentNullException(nameof(configHealthProbeFactory));
            _codeHealthProbeFactory = codeHealthProbeFactory;
            _configFactory = configFactory ?? throw new ArgumentNullException(nameof(configFactory));
            _intentSourceFactory = intentSourceFactory ?? throw new ArgumentNullException(nameof(intentSourceFactory));
            _createCamera = createCamera ?? throw new ArgumentNullException(nameof(createCamera));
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

        /// <summary>包内烙入读取件（单实例；内容链本轮用，联机链下轮用）。</summary>
        internal DeployBake DeployBake { get; }

        internal IContentService Content { get; private set; }

        /// <summary>场景句柄服务（关闭期先 <c>ReleaseAll</c> 再释放内容，之后本属性为 null）。</summary>
        internal ISceneService Scenes => _scenes;

        /// <summary>激活事务记录（配置表链与补丁流程共用同一实例）。</summary>
        internal ActivationTransactionStore Activation { get; private set; }

        internal IConfigService Config { get; private set; }

        internal IMapProvider Map { get; private set; }

        internal IInputService Input { get; private set; }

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
                BuildInput(context);
                await UniTask.CompletedTask;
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
            // 后绑定阶段。已迁入的单元都是叶子/单向依赖（无"后面才有的依赖"），故此处为空实现；
            // 构造环在此落地：AccountDomain ← IAccountReentry（MetaSegment 建、ProcedureSegment 才有）、
            // UISegment ↔ PageServices（AppComposition 装订）。一律设为只此一次的后绑定，未设时走降级实现。
            ct.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        // ---- 各单元：从上往下读即启动顺序 ----

        /// <summary>① 平台基础设施：<c>Log.Install</c> 是进程级静态副作用，必须最先。</summary>
        private void BuildPlatformInfrastructure(ClientContext context)
        {
            _steps.Add("PlatformInfrastructure");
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
            // 只登记端口键：帧序成员按类型计划表校验（<c>AppComposition.DeclareFrameOrder</c> 声明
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
    }
}
