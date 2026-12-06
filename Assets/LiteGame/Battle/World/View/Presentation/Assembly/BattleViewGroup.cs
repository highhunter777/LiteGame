using LiteMath;
using LiteGame.App.Contracts;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.RootMotion;
using LiteGame.Battle.Combat.Commands.Logic;
using LiteGame.Battle.Combat.Feedback.Logic;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Hud.Presentation;
using LiteGame.Battle.Hud.Presentation.Crosshair;
using LiteGame.Battle.Hud.Presentation.Model;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Input.Presentation;
using LiteGame.Battle.ShootingRange.Presentation;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Adapters.Unity;
using LiteSim;
using UnityEngine;
using LiteGame;
using LiteGame.App.Contracts.BattleLifecycle;

using LiteGame.Battle;
using LiteFramework.Services.Command;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteGame.HotFramework.Audio;
using LiteFramework.Services.Content.Loading;
using LiteGame.HotFramework.Vfx;
using LiteSim.World;
using LiteSim.Map;
using LiteSim.Pipeline;
using LiteSim.Weapon;
using LiteFramework.Core.Event;
using LiteNet.Quality;


namespace LiteGame.Battle.World.View.Presentation.Assembly
{
    /// <summary>
    /// 对局视图装配件（ProcedureBattle 的视图域，一处收口全部表现组件挂载到 <see cref="PresentationHost"/>）。
    /// </summary>
    internal sealed class BattleViewGroup : IBattleViewGroup, IBattleViewAttachment
    {
        private readonly IContentService _content;   // 内容服务（grip.bin 数据产物取件）
        private readonly InputService _input;       // 输入服务（设备源注入/清派发状态）
        private readonly ICameraService _camera;     // 相机服务（Cinemachine 适配器；装配根建、跨对局复用）
        private readonly CommandBus _commands;    // 命令总线（传送命令化：撤销/重做/排队派发）
        private readonly Func<bool?> _laserSightOverride;
        private readonly Func<bool> _damageNumbersEnabled;
        private readonly ClientScope _viewScope;     // 视图资源（prefab 租约/视图根）自有作用域

        private readonly BattleViewAssets _assets;
        private readonly BattleViewSceneBuilder _viewAssembler = new BattleViewSceneBuilder();
        private readonly BattleHudBuilder _hudAssembler;
        private readonly BattleFeedbackBuilder _feedbackAssembler;
        private readonly BattleLookController _lookController;

        private PresentationHost _presentationHost;
        private BattleContext _context;
        private Transform _viewRoot;
        private GameObject _viewRootGo;
        private IDisposable _teleportReg;            // 传送命令处理器注册（进房登记 / 离场注销）
        private readonly Action<SimVector3> _teleportDispatch;   // 传送分发（产品侧注入本地服宿主钩子）
        private IBattleDevOverlay _devOverlay;       // 开发叠加层（爆头绘制/自瞄验证；开发装配提供，发布 = null）
        private WeaponGripCatalog _gripCatalog;            // 持枪数据（grip.bin 装载；null = 降级）
        private readonly RootMotionDigestHolder _rootMotionDigest;   // 根位移摘要登记口（容器装配期注册；null = 测试装配）
        private readonly BattleStrategyProfile _strategy;             // 策略表投影（HUD 排行/伤害数字参数）
        private readonly WeaponPresentationCatalog _weaponPresentation; // 武器表现目录投影
        private RootMotionCatalog _rootMotionCatalog;                // 根位移数据（rootmotion.bin 装载；对局必备）
        private bool _disposed;

        /// <param name="account">Account 作用域（本件在其下建 `BattleView` 子作用域——离场即整体回收）。</param>
        internal BattleViewGroup(ClientScope account, BattleViewDeps deps,
            IBattleDevOverlay devOverlay = null, Action<SimVector3> teleportDispatch = null)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            if (deps == null) throw new ArgumentNullException(nameof(deps));
            if (deps.Content == null) throw new ArgumentNullException(nameof(deps.Content));

            _content = deps.Content;
            _input = deps.Input;
            _camera = deps.Camera;
            _commands = deps.Commands;
            _laserSightOverride = deps.LaserSightOverride ?? (() => false);
            _damageNumbersEnabled = deps.DamageNumbersEnabled ?? (() => false);
            _devOverlay = devOverlay;
            _teleportDispatch = teleportDispatch;
            _rootMotionDigest = deps.RootMotionDigest;
            _strategy = deps.StrategyOf != null ? deps.StrategyOf() : BattleStrategyProfile.Default;
            _weaponPresentation = deps.WeaponPresentationOf != null ? deps.WeaponPresentationOf() : WeaponPresentationCatalog.Default;

            _viewScope = account.CreateChild("BattleView");
            try
            {
                _viewRootGo = new GameObject("[BattleView]");
                if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_viewRootGo);
                _viewRoot = _viewRootGo.transform;

                _assets = new BattleViewAssets(_content, _viewScope, _viewRoot, _weaponPresentation);
                _hudAssembler = new BattleHudBuilder(deps.CrosshairFeel, _strategy);
                _feedbackAssembler = new BattleFeedbackBuilder(deps.Vfx, deps.Audio, deps.WorldClock, _camera,
                    _assets, _viewRoot, _damageNumbersEnabled, _strategy, _weaponPresentation);
                _lookController = new BattleLookController(_input, _camera, deps.LookPreferences);
            }
            catch (Exception failure)
            {
                var cleanup = new BattleCleanup(failure);
                cleanup.Try(() => _assets?.ClearReferences(), nameof(BattleViewAssets));
                GameObject root = _viewRootGo;
                _viewRootGo = null;
                _viewRoot = null;
                cleanup.Try(() =>
                {
                    if (root != null) UnityObjects.Destroy(root);
                }, nameof(_viewRootGo));
                cleanup.Try(_viewScope.Dispose, nameof(ClientScope));
                cleanup.AttachDiagnostics();
                throw;
            }
        }

        internal BattleViewGroup(IContentService content, InputService input, ICameraService camera,
            ClientScope account, IBattleDevOverlay devOverlay = null)
            : this(account, new BattleViewDeps { Content = content, Input = input, Camera = camera }, devOverlay)
        {
        }

        // ---- 诊断观测面（**仅测试/诊断用**：冒烟用例核对"视图组已建/挂载点/准心"；产品路径不读）----。

        /// <summary>联机或本地会话的实体视图已挂载。释放后返回 false。</summary>
        internal bool IsBuilt => !_disposed && _viewAssembler.EntityView != null;

        /// <summary>HUD 族装配器（观测面：根件/准心）。</summary>
        internal BattleHudBuilder Hud => _hudAssembler;

        /// <summary>视图装配件（观测面：本地实体/视图实例）。</summary>
        internal BattleEntityView EntityView => _viewAssembler.EntityView;

        /// <summary>战斗反馈装配件（观测面：伤害数字在册数）。</summary>
        internal BattleFeedbackBuilder Feedback => _feedbackAssembler;

        /// <summary>根位移目录（观测面：装载结果/摘要；动作位移执行层接线前无生产消费者）。</summary>
        internal RootMotionCatalog RootMotion => _rootMotionCatalog;

        // ---- 取件（资源租约；逐项降级）----。

        /// <summary>取全部对局表现资源（角色 prefab → 激光束 → HUD → 保护壳 → 飘字底件 → 逐档材质 → 片段清单 → 音效 clip → grip.bin）。
        /// 逐项表现资源失败只降级该项（缺角色资源＝无角色视图），不把缺美术当对局失败；
        /// **最后取 rootmotion.bin（内容包必备件）——缺失/损坏即失败**。</summary>
        public async UniTask LoadAsync(CancellationToken ct)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleViewGroup));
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
                    byte[] bytes = lease.Asset.bytes;
                    RootMotionCatalog catalog = RootMotionCatalog.Load(bytes);
                    ct.ThrowIfCancellationRequested();
                    _rootMotionDigest?.Set(catalog.Digest);   // 首个对局装载成功前摘要为空串（身份面可读）
                    Log.Info("root-motion loaded entries=" + catalog.Entries.Count
                        + " tickRate=" + catalog.TickRate + " digest=" + catalog.Digest, GameLogTags.Battle);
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
                    byte[] bytes = lease.Asset.bytes;
                    WeaponGripCatalog catalog = WeaponGripCatalog.Load(bytes);
                    ct.ThrowIfCancellationRequested();
                    Log.Info("grip-catalog loaded digest=" + catalog.Digest, GameLogTags.Battle);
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
                    + WeaponGripCatalog.DefaultAssetPath + "（" + ex.Message + "）", GameLogTags.Battle);
                return null;
            }
        }

        // ---- 装配（建视图 + 接线；须在 StartGame 之后调用）----。

        /// <summary>
        /// 建视图并接线：BattleEntityView → PresentationHost（移动动画 / HUD 族 / 激光与保护壳 / 战斗事件桥接与反馈组件 / 视角控制）→ 开发叠加层 → 传送命令登记。
        /// </summary>
        public void Attach(BattleContext context, Action openBattleMenu = null)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleViewGroup));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            WorldState state = context.Sim.State;
            AttachCore(state, context.Weapons, context.Events, context.AttachView, context.AimMoveSpeed,
                context.Map, context.CombatFeed, () => context.AuthorityState ?? state,
                () => context.NetworkQuality, openBattleMenu);
            _devOverlay?.SetAimPointSource(() => _lookController.AimPoint);
            _devOverlay?.Attach(context.Sim, context.LocalEntityId, _input, _presentationHost.Events);
            context.AttachInput(_input);
            if (_commands != null && _teleportDispatch != null)
            {
                _teleportReg = _commands.Register(new TeleportToAimHandler(
                    aimOf: () => _lookController.AimPoint,
                    originOf: ReadLocalOrigin,
                    dispatch: _teleportDispatch));
            }
        }

        internal void AttachOffline(OfflineTrainingSession session, Action openBattleMenu)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleViewGroup));
            WorldState state = session.State;
            AttachCore(state, session.Weapons, session.Events, session.AttachView, session.AimMoveSpeed,
                session.Map, session.CombatFeed, () => state, null, openBattleMenu);
            _devOverlay?.SetAimPointSource(() => _lookController.AimPoint);
            _devOverlay?.AttachOffline(state, _viewAssembler.EntityView.LocalEntityId, _input, _presentationHost.Events);
            if (session.IsTrainingRange)
                _presentationHost.Add(new ShootingRangePanelDriver(session, _input, _assets.HudView?.ShootingRangePanel));
        }

        private void AttachCore(WorldState state, WeaponCatalog weapons, IEventBus events,
            Action<IBattleView> attachView, float aimMoveSpeed, MapData map, PublicCombatFeed feed,
            Func<WorldState> publicState, Func<NetworkQuality> quality, Action openBattleMenu)
        {
            UnityEngine.Events.UnityAction menuClick =
                openBattleMenu != null ? new UnityEngine.Events.UnityAction(openBattleMenu) : null;

            bool ownsEventBus = events == null;
            IEventBus matchEvents = events ?? new EventBus();
            _presentationHost = new PresentationHost(matchEvents, ownsEventBus);

            _viewAssembler.AttachEntityView(_presentationHost, state, weapons, matchEvents, attachView,
                _viewRoot, _assets.Prefab, _camera, aimMoveSpeed,
                aimPointOf: () => _lookController.AimPoint, gripCatalog: _gripCatalog,
                weaponPresentation: _weaponPresentation, weaponPrefabs: _assets.WeaponPrefabs,
                archetypeControllers: _assets.ArchetypeControllers, map: map);

            Func<long> localEntityIdOf = () => _viewAssembler.EntityView.LocalEntityId;
            var predictedFacts = new BattleReadModel(() => state, localEntityIdOf, weapons: weapons);
            var publicFacts = new BattleReadModel(publicState, localEntityIdOf, weapons: weapons);
            var respawnFacts = new BattleReadModel(publicState, localEntityIdOf, _viewAssembler.IsLocalDead, weapons: weapons);
            var hudModel = new BattleHudModel(predictedFacts, publicFacts, respawnFacts, localEntityIdOf, quality, feed);
            _hudAssembler.Attach(_presentationHost, _viewAssembler.EntityView, _input,
                _assets.HudView, _assets.TakeHudInstance(), menuClick, hudModel,
                weapons: weapons,
                weaponNameOf: WeaponDisplayNameOf,
                resolveKillWeaponDefId: (killerId, weaponSlot) => ResolveKillWeaponDefId(state, weapons, killerId, weaponSlot),
                weaponPresentation: _weaponPresentation,
                content: _content);

            _input?.SetAimMap(map);
            _viewAssembler.AttachLaser(_presentationHost, _input, _assets.LaserBeam, state, map, _laserSightOverride, _weaponPresentation);
            _viewAssembler.AttachProtectionFx(_presentationHost, _assets.BodyGlowMaterialLease);
            _hudAssembler.AttachRespawnHud(_presentationHost);
            _lookController.Attach(_viewAssembler.EntityView, _weaponPresentation);
            _presentationHost.Add(_lookController);
            _feedbackAssembler.AttachTo(_presentationHost, feed, _viewAssembler.EntityView, _viewAssembler.ActiveMuzzleOf);
            AttachInputWiring();
            Log.Info($"view-attached prefab={BattleViewAssets.EntityPrefab}", GameLogTags.Battle);
        }

        /// <summary>每帧驱动表现宿主（<see cref="BattleContext.Tick"/> 之后调用——权威已应用；按 PreSync → EntityMotion → WorldFx → Audio → Hud → Camera 固定相位推进）。</summary>
        public void Tick(float elapseSeconds)
        {
            if (_disposed) return;
            _presentationHost?.Tick(elapseSeconds);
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
                else Log.Warning("对局渲染相机未解析到——瞄准/移动继续用设备源现持相机", GameLogTags.Battle);
            }

            _camera?.Reset();                                     // 镜头重新落位（不从上一局位置飞过来）
        }

        private static int ResolveKillWeaponDefId(WorldState state, WeaponCatalog weapons, long killerId, int weaponSlot)
        {
            if (state != null && killerId != 0L && state.TryResolve(killerId, out int entitySlot)
                && weaponSlot >= 0 && weaponSlot < SimConstants.WeaponSlotsPerEntity)
            {
                int defId = state.Weapons[entitySlot * SimConstants.WeaponSlotsPerEntity + weaponSlot].WeaponDefId;
                if (defId >= 0) return defId;
            }
            if (weapons != null && weaponSlot >= 0 && weapons.TryGetSlotDefault(weaponSlot, out int fallback))
                return fallback;
            return weaponSlot;
        }

        private string WeaponDisplayNameOf(int weaponDefId)
        {
            if (weaponDefId < 0) return string.Empty;
            if (_weaponPresentation.TryGet(weaponDefId, out WeaponVisualSpec spec) && !string.IsNullOrEmpty(spec.DisplayName))
                return spec.DisplayName;
            return $"WPN-{weaponDefId}";
        }

        /// <summary>拆视图（按相位逆序：表现宿主自动逆序释放全部组件 → HUD 根 → 视图 → 根件 → 作用域）。不触发对局结束——那是流程层的裁决。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var cleanup = new BattleCleanup();

            cleanup.Try(_viewScope.Cancel, nameof(ClientScope.Cancel));
            IBattleDevOverlay devOverlay = _devOverlay;
            _devOverlay = null;
            cleanup.Try(() => devOverlay?.Detach(), nameof(_devOverlay));
            PresentationHost host = _presentationHost;
            _presentationHost = null;
            if (host != null)
            {
                cleanup.Try(host.Dispose, nameof(PresentationHost));
            }
            else
            {
                cleanup.Try(_lookController.Dispose, nameof(BattleLookController));
            }
            cleanup.Try(_hudAssembler.DisposeRoot, nameof(BattleHudBuilder.DisposeRoot));
            cleanup.Try(_feedbackAssembler.ClearReferences, nameof(BattleFeedbackBuilder.ClearReferences));
            IDisposable teleportReg = _teleportReg;
            _teleportReg = null;
            cleanup.Try(() => teleportReg?.Dispose(), nameof(_teleportReg));
            cleanup.Try(() => _input?.ClearAimMap(), nameof(InputService.ClearAimMap));
            BattleContext context = _context;
            _context = null;
            cleanup.Try(() => context?.AttachInput(null), nameof(BattleContext.AttachInput));
            cleanup.Try(_viewAssembler.Detach, nameof(BattleViewSceneBuilder.Detach));
            GameObject viewRootGo = _viewRootGo;
            _viewRootGo = null;
            _viewRoot = null;
            cleanup.Try(() =>
            {
                if (viewRootGo != null) UnityObjects.Destroy(viewRootGo);
            }, nameof(_viewRootGo));
            cleanup.Try(_assets.ClearReferences, nameof(BattleViewAssets.ClearReferences));
            cleanup.Try(_viewScope.Dispose, nameof(ClientScope));
            _gripCatalog = null;
            _rootMotionCatalog = null;
            cleanup.ThrowIfFailed();
        }

        // ---- 装配细节 ----。

        /// <summary>本地实体当前位置（传送出发位；未就绪 = null——处理器拒绝并留因）。</summary>
        private SimVector3? ReadLocalOrigin()
        {
            if (_context == null || _context.Sim == null || _context.LocalEntityId == 0) return null;
            if (!_context.Sim.State.TryResolve(_context.LocalEntityId, out int slot)) return null;
            return _context.Sim.State.Entities[slot].Pos;
        }
    }
}
