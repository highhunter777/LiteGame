using LiteGame.Battle.Session.Runtime;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Adapters.Unity.Objects;
using LiteFramework.Services.Animation.Backend;
using LiteSim;
using LiteSim.Determinism;
using UnityEngine;
using LiteFramework.Services.UI.Style.Theme;
using LiteGame;
using LiteGame.Battle.Camera;
using LiteGame.Battle.Input;
using LiteGame.Settings;

using LiteGame.Battle;
using LiteGame.Battle.Characters;
using LiteGame.Battle.Characters.RootMotion;
using LiteGame.Battle.Commands;
using LiteGame.Battle.Feedback;
using LiteGame.Battle.Hud;
using LiteGame.Battle.Hud.Crosshair;
using LiteGame.Battle.Hud.Model;
using LiteGame.Battle.Session;
using LiteFramework.Core.Command;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Audio;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Vfx;
using LiteSim.World;


namespace LiteGame.Battle.View.Assembly
{
    /// <summary>
    /// 对局视图装配件（ProcedureBattle 的视图域，一处收口全部表现件接线）。
    /// </summary>
    internal sealed class BattleViewRig : IBattleViewGroup, IBattleViewAttachment
    {
        private readonly IContentService _content;   // 内容服务（grip.bin 数据产物取件）
        private readonly InputService _input;       // 输入服务（设备源注入/清派发状态）
        private readonly ICameraService _camera;     // 相机服务（Cinemachine 适配器；装配根建、跨对局复用）
        private readonly CommandBus _commands;    // 命令总线（传送命令化：撤销/重做/排队派发）
        private readonly global::LiteGame.App.Development.IDevSession _dev;  // 开发会话端口（激光/飘字开关；可空 = 测试装配）
        private readonly ClientScope _viewScope;     // 视图资源（prefab 租约/视图根）自有作用域

        private readonly BattleViewAssets _assets;
        private readonly BattleViewSceneAssembler _viewAssembler = new BattleViewSceneAssembler();
        private readonly BattleHudAssembler _hudAssembler;
        private readonly BattleFeedbackAssembler _feedbackAssembler;
        private readonly BattleLookController _lookController;

        private BattleContext _context;
        private Transform _viewRoot;
        private GameObject _viewRootGo;
        private IDisposable _teleportReg;            // 传送命令处理器注册（进房登记 / 离场注销）
        private readonly Action<SimVector3> _teleportDispatch;   // 传送分发（产品侧注入本地服宿主钩子）
        private IBattleDevOverlay _devOverlay;             // 开发叠加层（爆头绘制/自瞄验证；开发装配提供，发布 = null）
        private WeaponGripCatalog _gripCatalog;            // 持枪数据（grip.bin 装载；null = 降级）
        private readonly RootMotionDigestHolder _rootMotionDigest;   // 根位移摘要登记口（容器装配期注册；null = 测试装配）
        private readonly IAnimationBackendFactory _backendFactory;    // 动画后端工厂（装配根注入；null = 驱动降级）
        private readonly BattleStrategyProfile _strategy;             // 策略表投影（HUD 排行/伤害数字参数）
        private RootMotionCatalog _rootMotionCatalog;                // 根位移数据（rootmotion.bin 装载；对局必备）
        private bool _disposed;

        /// <param name="account">Account 作用域（本件在其下建 `BattleView` 子作用域——离场即整体回收）。</param>
        /// <param name="worldClock">世界钟（伤害数字寿命/合并窗；null = 飘字降级）。</param>
        internal BattleViewRig(IContentService content, InputService input, ICameraService camera,
            ClientScope account, IVfxService vfx = null, global::LiteFramework.Core.Clock.IWorldClock worldClock = null,
            AudioService audio = null, CommandBus commands = null, CrosshairFeelProfile crosshairFeel = null,
            Func<UIThemeAsset> themeProvider = null, global::LiteGame.App.Development.IDevSession dev = null,
            IBattleDevOverlay devOverlay = null, Action<SimVector3> teleportDispatch = null,
            LookPreferences lookPreferences = null, RootMotionDigestHolder rootMotionDigest = null,
            IAnimationBackendFactory animationBackendFactory = null, BattleStrategyProfile? strategy = null)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (account == null) throw new ArgumentNullException(nameof(account));
            _content = content;
            _input = input;
            _camera = camera;
            _commands = commands;
            _dev = dev;
            _devOverlay = devOverlay;
            _teleportDispatch = teleportDispatch;
            _rootMotionDigest = rootMotionDigest;
            _backendFactory = animationBackendFactory;
            _strategy = strategy ?? BattleStrategyProfile.Default;

            _viewScope = account.CreateChild("BattleView");
            _viewRootGo = new GameObject("[BattleView]");
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_viewRootGo);
            _viewRoot = _viewRootGo.transform;

            _assets = new BattleViewAssets(content, _viewScope, _viewRoot, themeProvider);
            _hudAssembler = new BattleHudAssembler(crosshairFeel, _strategy);
            _feedbackAssembler = new BattleFeedbackAssembler(vfx, audio, worldClock, camera, _assets, _viewRoot, dev,
                _strategy);
            _lookController = new BattleLookController(input, camera, lookPreferences);   // 视角偏好（可空 = 纯机制常量）
        }

        // ---- 诊断观测面（**仅测试/诊断用**：冒烟用例核对"视图组已建/挂载点/准心"；产品路径不读）----。

        /// <summary>视图是否已建并接线（<see cref="Attach"/> 之后 = true，<see cref="Dispose"/> 之后 = false）。</summary>
        internal bool IsBuilt => _context != null && _viewAssembler.View != null;

        /// <summary>HUD 族装配器（观测面：根件/准心）。</summary>
        internal BattleHudAssembler Hud => _hudAssembler;

        /// <summary>视图装配件（观测面：本地实体/视图实例）。</summary>
        internal BattleViewSceneAssembler View => _viewAssembler;

        /// <summary>战斗反馈装配件（观测面：伤害数字在册数）。</summary>
        internal BattleFeedbackAssembler Feedback => _feedbackAssembler;

        /// <summary>根位移目录（观测面：装载结果/摘要；动作位移执行层接线前无生产消费者）。</summary>
        internal RootMotionCatalog RootMotion => _rootMotionCatalog;

        // ---- 取件（资源租约；逐项降级）----。

        /// <summary>取全部对局表现资源（角色 prefab → 激光束 → HUD → 保护壳 → 飘字底件 → 逐档材质 → 片段清单 → 音效 clip → grip.bin）。
        /// 逐项表现资源失败只降级该项（缺角色资源＝无角色视图），不把缺美术当对局失败；
        /// **最后取 rootmotion.bin（内容包必备件）——缺失/损坏即失败**。</summary>
        public async UniTask LoadAsync(CancellationToken ct)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleViewRig));
            using var workCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _viewScope.Token);
            ct = workCts.Token;
            ct.ThrowIfCancellationRequested();
            await _assets.LoadAsync(ct);
            ct.ThrowIfCancellationRequested();
            WeaponGripCatalog gripCatalog = await AcquireGripCatalogAsync(ct);
            ct.ThrowIfCancellationRequested();
            _gripCatalog = gripCatalog;
            RootMotionCatalog rootMotionCatalog = await AcquireRootMotionAsync(ct);
            ct.ThrowIfCancellationRequested();
            _rootMotionCatalog = rootMotionCatalog;
        }

        /// <summary>取 rootmotion.bin（内容通道）并装载为根位移目录，同时登记内容摘要（fail-fast）：
        /// 根位移是权威位移的输入，缺文件/损坏＝对局不受支持（抛 <see cref="InvalidOperationException"/>，
        /// 由流程层按对局失败收尾）——**不像 grip 那样降级**。
        /// `bin` 资产在导入层以 Base64 文本承载（见 BinTextAssetImporter）。</summary>
        private async UniTask<RootMotionCatalog> AcquireRootMotionAsync(CancellationToken ct)
        {
            try
            {
                AssetLease<TextAsset> lease = await _content.AcquireAsync<TextAsset>(
                    RootMotionCatalog.DefaultAssetPath, ct: ct);
                try
                {
                    ct.ThrowIfCancellationRequested();
                    byte[] bytes = Convert.FromBase64String(lease.Asset.text);
                    RootMotionCatalog catalog = RootMotionCatalog.Load(bytes);
                    ct.ThrowIfCancellationRequested();
                    _rootMotionDigest?.Set(catalog.Digest);   // 首个对局装载成功前摘要为空串（身份面可读）
                    Log.Info("root-motion loaded entries=" + catalog.Entries.Count
                        + " tickRate=" + catalog.TickRate + " digest=" + catalog.Digest, LogTag.Battle);
                    return catalog;
                }
                finally
                {
                    lease.Dispose();                          // 字节已复制，租约立即归还
                }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException) && !(ex is ObjectDisposedException))
            {
                ct.ThrowIfCancellationRequested();
                throw new InvalidOperationException(
                    "根位移数据缺失/损坏（内容包必备件，对局不可继续）：" + RootMotionCatalog.DefaultAssetPath, ex);
            }
        }

        /// <summary>取 grip.bin（内容通道）并装载为持枪数据目录：缺文件/损坏 = 警告 + 持枪约束降级
        /// （纯表现数据，不阻断对局）。`bin` 资产在导入层以 Base64 文本承载（见 BinTextAssetImporter）。</summary>
        private async UniTask<WeaponGripCatalog> AcquireGripCatalogAsync(CancellationToken ct)
        {
            try
            {
                AssetLease<TextAsset> lease = await _content.AcquireAsync<TextAsset>(
                    WeaponGripCatalog.DefaultAssetPath, ct: ct);
                try
                {
                    ct.ThrowIfCancellationRequested();
                    byte[] bytes = Convert.FromBase64String(lease.Asset.text);
                    WeaponGripCatalog catalog = WeaponGripCatalog.Load(bytes);
                    ct.ThrowIfCancellationRequested();
                    Log.Info("grip-catalog loaded digest=" + catalog.Digest, LogTag.Battle);
                    return catalog;
                }
                finally
                {
                    lease.Dispose();                          // 字节已复制，租约立即归还
                }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException) && !(ex is ObjectDisposedException))
            {
                ct.ThrowIfCancellationRequested();
                Log.Warning("持枪偏移数据缺失/损坏，持枪约束降级（换弹期枪由片段曲线驱动）："
                    + WeaponGripCatalog.DefaultAssetPath + "（" + ex.Message + "）", LogTag.Battle);
                return null;
            }
        }

        // ---- 装配（建视图 + 接线；须在 StartGame 之后调用）----。

        /// <summary>
        /// 建视图并接线：SimView（镜像/插值/静默门/相机服务）→ 移动动画驱动 → HUD 族 → 瞄准激光/保护壳 → 命中分发与反馈消费者 →〔编辑器〕爆头诊断件 → 传送命令登记。
        /// </summary>
        public void Attach(BattleContext context, Action openBattleMenu = null)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleViewRig));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            UnityEngine.Events.UnityAction menuClick =
                openBattleMenu != null ? new UnityEngine.Events.UnityAction(openBattleMenu) : null;

            _viewAssembler.AttachCore(_context.Sim.State, _context.Weapons, _context.Events, _context.AttachView,
                _viewRoot, _assets.Prefab, _camera,
                _assets.ClipManifestLease?.Asset, _backendFactory, aimPointOf: () => _lookController.AimPoint,
                gripCatalog: _gripCatalog);

            HitFeedbackDispatcher dispatcher = _feedbackAssembler.CreateDispatcher(_viewAssembler.View);
            // 读模型在装配点构造（唯一翻译点是 BattleReadModel）：HUD 族只接读模型实例，不认 Sim 布局。
            Func<long> localEntityIdOf = () => _viewAssembler.View != null ? _viewAssembler.View.LocalEntityId : 0L;
            var predictedFacts = new BattleReadModel(() => _context.Sim.State, localEntityIdOf);
            var publicFacts = new BattleReadModel(PublicFactState, localEntityIdOf);
            var respawnFacts = new BattleReadModel(PublicFactState, localEntityIdOf, _viewAssembler.IsLocalDead);
            var hudModel = new BattleHudModel(predictedFacts, publicFacts, respawnFacts, localEntityIdOf,
                () => _context.NetworkQuality, _context.CombatFeed);
            _hudAssembler.Attach(_viewAssembler.View, _input,
                _assets.HudView, _assets.HudInstance, menuClick, dispatcher, hudModel);

            _viewAssembler.AttachLaser(_input, _assets.LaserBeam, _context.Sim, _context.Map, _context.MatchRules, _dev);
            _viewAssembler.AttachProtectionFx(_assets.ProtectionShellLease);
            _hudAssembler.AttachRespawnHud(dispatcher);
            _lookController.Attach(_viewAssembler.View);
            _feedbackAssembler.AttachConsumers(_context.CombatFeed, _viewAssembler.View);
            // 开发叠加层（爆头区域常驻可视化 + 爆头自动验证件）：由 Dev 装配实现，发布形态 null = 零开销。
            _devOverlay?.Attach(_context.Sim, _context.LocalEntityId, () => _context?.MatchRules, _input,
                consumer => _feedbackAssembler.Register(consumer));
            AttachInputWiring();
            if (_commands != null && _teleportDispatch != null)
            {
                _teleportReg = _commands.RegisterUndoable(new TeleportToAimHandler(
                    aimOf: () => _lookController.AimPoint,
                    originOf: ReadLocalOrigin,
                    dispatch: _teleportDispatch));                     // 传送命令化：撤销/重做随命令总线可用
            }
            Log.Info($"view-attached prefab={BattleViewAssets.EntityPrefab}", LogTag.Battle);
        }

        /// <summary>每帧驱动视图消费者（<see cref="BattleContext.Tick"/> 之后调用——权威已应用）：
        /// 移动动画 → 权威反馈 → HUD 族 → 世界表现件 → 反馈消费者 → 视角/指针（相位顺序固定）。</summary>
        public void Tick(float elapseSeconds)
        {
            if (_disposed) return;
            _viewAssembler.TickMovement(elapseSeconds);
            _feedbackAssembler.TickAuthority();
            _hudAssembler.Tick(elapseSeconds);
            _viewAssembler.TickWorldFx();
            _feedbackAssembler.TickVisual();
            _lookController.Tick(elapseSeconds);
        }

        /// <summary>渲染帧采样**之前**的诊断件驱动（编辑器专用；release 空实现）：自瞄验证件要替换输入源，
        /// 必须在本帧采样前落位，否则自瞄点落后一帧（GM 面板现场开关；关闭即还原设备源）。</summary>
        public void TickPreSample()
        {
            if (_disposed) return;
            _devOverlay?.TickPreSample();        // 爆头绘制 + 自瞄验证（发布无叠加层 = 空调用）
        }

        /// <summary>
        /// 输入接线（§3 输入三件）：**设备源已在装配根装好**（`CompositionRoot.BuildInput`）， 本件只处理"对局相机注入 + 把服务交给对局上下文 + 镜头落位"。
        /// </summary>
        private void AttachInputWiring()
        {
            if (_input == null) return;                           // 无服务（替身/测试装配）= 无输入形态

            // **对局相机注入**：设备源持有的是装配根 boot 相机——叠加开发形态下它 **不随场景销毁**，`Camera.main` 回落也拿错机（两台相机在场），瞄准/相机相对移动会 全部算在错机上。
            if (_camera is IRenderCameraSource cameraSource && _input.Source is IAimCameraSink aimCamera)
            {
                cameraSource.EnsureCamera();                       // 视图未建时 Follow 还没跑过——先解析 vcam
                UnityEngine.Camera renderCamera = cameraSource.TryGetRenderCamera();
                if (renderCamera != null) aimCamera.SetAimCamera(renderCamera);
                else Log.Warning("对局渲染相机未解析到——瞄准/移动继续用设备源现持相机", LogTag.Battle);
            }

            _context.AttachInput(_input);
            _camera?.Reset();                                     // 镜头重新落位（不从上一局位置飞过来）
        }

        /// <summary>拆视图（按相位逆序：消费者 → 分发器 → 视图 → 根件 → 作用域）。不触发对局结束——那是流程层的裁决。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ExceptionDispatchInfo failure = null;
            List<KeyValuePair<string, Exception>> laterFailures = null;

            Cleanup(_viewScope.Cancel, nameof(ClientScope.Cancel));
            Cleanup(_viewAssembler.DisposeMovement, nameof(BattleViewSceneAssembler.DisposeMovement));
            Cleanup(_hudAssembler.DisposeRankboard, nameof(BattleHudAssembler.DisposeRankboard));
            Cleanup(_hudAssembler.DisposeKillFeed, nameof(BattleHudAssembler.DisposeKillFeed));
            Cleanup(_feedbackAssembler.DisposeRemoteFire, nameof(BattleFeedbackAssembler.DisposeRemoteFire));
            Cleanup(_hudAssembler.DisposeNetworkHud, nameof(BattleHudAssembler.DisposeNetworkHud));
            Cleanup(_hudAssembler.DisposePanel, nameof(BattleHudAssembler.DisposePanel));
            Cleanup(_hudAssembler.DisposeRespawnHud, nameof(BattleHudAssembler.DisposeRespawnHud));
            Cleanup(_hudAssembler.DisposeCrosshair, nameof(BattleHudAssembler.DisposeCrosshair));
            Cleanup(_viewAssembler.DisposeLaser, nameof(BattleViewSceneAssembler.DisposeLaser));
            Cleanup(_viewAssembler.DisposeProtectionFx, nameof(BattleViewSceneAssembler.DisposeProtectionFx));
            Cleanup(_hudAssembler.DisposeRoot, nameof(BattleHudAssembler.DisposeRoot));
            Cleanup(_feedbackAssembler.DisposeDamageNumbers, nameof(BattleFeedbackAssembler.DisposeDamageNumbers));
            Cleanup(_feedbackAssembler.DisposeCombatFx, nameof(BattleFeedbackAssembler.DisposeCombatFx));
            Cleanup(_feedbackAssembler.DisposeAuthority, nameof(BattleFeedbackAssembler.DisposeAuthority));
            Cleanup(_feedbackAssembler.DisposeAudio, nameof(BattleFeedbackAssembler.DisposeAudio));
            IDisposable teleportReg = _teleportReg;
            _teleportReg = null;
            Cleanup(() => teleportReg?.Dispose(), nameof(_teleportReg));
            IBattleDevOverlay devOverlay = _devOverlay;
            _devOverlay = null;
            Cleanup(() => devOverlay?.Detach(), nameof(_devOverlay));
            Cleanup(_feedbackAssembler.DisposeDispatcher, nameof(BattleFeedbackAssembler.DisposeDispatcher));
            Cleanup(_lookController.Dispose, nameof(BattleLookController));
            BattleContext context = _context;
            _context = null;
            Cleanup(() => context?.AttachInput(null), nameof(BattleContext.AttachInput));
            Cleanup(_viewAssembler.Detach, nameof(BattleViewSceneAssembler.Detach));
            GameObject viewRootGo = _viewRootGo;
            _viewRootGo = null;
            _viewRoot = null;
            Cleanup(() =>
            {
                if (viewRootGo != null) UnityObjects.Destroy(viewRootGo);
            }, nameof(_viewRootGo));
            Cleanup(_assets.ClearReferences, nameof(BattleViewAssets.ClearReferences));
            Cleanup(_viewScope.Dispose, nameof(ClientScope));
            _gripCatalog = null;
            _rootMotionCatalog = null;
            if (laterFailures != null)
            {
                foreach (KeyValuePair<string, Exception> laterFailure in laterFailures)
                    failure.SourceException.Data[laterFailure.Key] = laterFailure.Value;
            }
            failure?.Throw();

            void Cleanup(Action release, string resource)
            {
                try { release(); }
                catch (Exception cleanupFailure)
                {
                    if (failure == null) failure = ExceptionDispatchInfo.Capture(cleanupFailure);
                    else
                    {
                        laterFailures ??= new List<KeyValuePair<string, Exception>>();
                        laterFailures.Add(new KeyValuePair<string, Exception>(resource, cleanupFailure));
                    }
                }
            }
        }

        // ---- 装配细节 ----。

        /// <summary>本地实体当前位置（传送出发位；未就绪 = null——处理器拒绝并留因）。</summary>
        private SimVector3? ReadLocalOrigin()
        {
            if (_context == null || _context.Sim == null || _context.LocalEntityId == 0) return null;
            if (!_context.Sim.State.TryResolve(_context.LocalEntityId, out int slot)) return null;
            return _context.Sim.State.Entities[slot].Pos;
        }

        /// <summary>
        /// 公共事实读源：**权威镜像优先**（`BattleContext.AuthorityState`，首份快照后可用）， 首快照前回落本地预测态。
        /// </summary>
        private SimWorldState PublicFactState()
            => _context != null
                ? (_context.AuthorityState ?? _context.Sim?.State)
                : null;
    }
}
