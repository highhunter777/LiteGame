using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.Combat.Weapons.Presentation.Fx;
using LiteGame.App.Contracts;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Feedback.Logic;
using LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers;
using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using LiteFramework;
using LiteSim;
using UnityEngine;
using LiteGame;

using LiteGame.Battle;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.Audio;
using LiteGame.HotFramework.Vfx;



namespace LiteGame.Battle.Combat.Feedback.Presentation
{
    /// <summary>
    /// 对局**战斗反馈装配器**：命中分发器 + 伤害数字 / 枪口火光 / 敌人命中特效 / 远端开火火光 / 对局音效 / 权威命中反馈。
    /// </summary>
    internal sealed class BattleFeedbackAssembler
    {
        private readonly IVfxService _vfx;
        private readonly AudioService _audio;
        private readonly IWorldClock _worldClock;
        private readonly ICameraService _camera;
        private readonly BattleViewAssets _assets;
        private readonly Transform _viewRoot;
        private readonly Func<bool> _damageNumbersEnabled; // 可选伤害数字显隐开关（可空 = 恒显）
        private readonly BattleStrategyProfile _strategy;   // 策略表投影（伤害数字样式/轨道参数）
        private readonly WeaponPresentationCatalog _weaponPresentation;

        private HitFeedbackDispatcher _dispatcher;
        private AuthoritativeCombatFeedback _authority;
        private BattleDamageNumberDriver _damageNumbers;

        /// <summary>伤害数字驱动（**仅测试/诊断用**：冒烟用例核对"开火后有飘字在场"）。</summary>
        internal BattleDamageNumberDriver DamageNumbers => _damageNumbers;

        private BattleMuzzleFlashDriver _muzzleFlash;
        private BattleImpactFxDriver _impactFx;
        private BattleTracerDriver _tracers;
        private BattleRemoteMuzzleFlashDriver _remoteFire;
        private BattleAudioDriver _battleAudio;

        public BattleFeedbackAssembler(IVfxService vfx, AudioService audio, IWorldClock worldClock,
            ICameraService camera, BattleViewAssets assets, Transform viewRoot, Func<bool> damageNumbersEnabled = null,
            BattleStrategyProfile? strategy = null, WeaponPresentationCatalog weaponPresentation = null)
        {
            _vfx = vfx;
            _audio = audio;
            _worldClock = worldClock;
            _camera = camera;
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _viewRoot = viewRoot ?? throw new ArgumentNullException(nameof(viewRoot));
            _damageNumbersEnabled = damageNumbersEnabled;
            _strategy = strategy ?? BattleStrategyProfile.Default;   // 缺省 = 常量档（测试/降级装配）
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
        }

        public HitFeedbackDispatcher Dispatcher => _dispatcher;

        /// <summary>建命中分发器（视图已建；全体消费者注册到它）。</summary>
        public HitFeedbackDispatcher CreateDispatcher(BattleEntityView view)
        {
            _dispatcher = new HitFeedbackDispatcher(view);
            return _dispatcher;
        }

        /// <summary>调试/自瞄件等外部消费者注册（null 拒收）。</summary>
        public void Register(IHitFeedbackConsumer consumer) => _dispatcher?.Register(consumer);

        /// <summary>建反馈消费者并接线（伤害数字 → 战斗特效 → 远端火光 → 对局音效 → 权威反馈）。</summary>
        public void AttachConsumers(PublicCombatFeed feed, BattleEntityView view,
            Func<int, Transform> activeMuzzleOf = null, Action<int> onFireSlot = null)
        {
            AttachDamageNumbers(view);
            AttachCombatFx(view, activeMuzzleOf, onFireSlot);
            AttachRemoteFireFx(feed, view, activeMuzzleOf, onFireSlot);
            AttachAudio(view);
            _authority = new AuthoritativeCombatFeedback(feed, view, _dispatcher);
        }

        /// <summary>权威命中/击杀队列 → 分发器（先于 HUD/消费者）。</summary>
        public void TickAuthority() => _authority?.Tick();

        /// <summary>帧事件消费者：伤害数字 → 体积曳光弹 → 远端火光 → 切枪音效（同帧顺序固定）。</summary>
        public void TickVisual()
        {
            _damageNumbers?.Tick();
            _tracers?.Tick(Time.unscaledDeltaTime);
            _remoteFire?.Tick();
            _battleAudio?.Tick();
        }

        public void DisposeRemoteFire()
        {
            _remoteFire?.Dispose();               // 挂点缓存归零——同属视图消费者
            _remoteFire = null;
        }

        public void DisposeDamageNumbers()
        {
            _damageNumbers?.Dispose();            // 消费者先于分发器拆——实例全归还池
            _damageNumbers = null;
        }

        public void DisposeCombatFx()
        {
            _muzzleFlash?.Dispose();              // 同上——消费者先于分发器拆
            _muzzleFlash = null;
            _impactFx?.Dispose();
            _impactFx = null;
            _tracers?.Dispose();
            _tracers = null;
        }

        public void DisposeAuthority()
        {
            _authority?.Dispose();                // 先摘订阅，再拆分发器/视图
            _authority = null;
        }

        public void DisposeAudio()
        {
            _battleAudio?.Dispose();              // 消费者先于分发器/作用域拆；在播代理自然播完
            _battleAudio = null;
        }

        public void DisposeDispatcher()
        {
            _dispatcher?.Dispose();               // 视图消费者——先于视图本体拆
            _dispatcher = null;
        }

        /// <summary>
        /// 挂伤害数字（命中反馈首个消费者；文本/位形/池归驱动；寿命与合并窗走世界钟）。
        /// 底件缺 TMP 或世界钟未注入 → 警告并降级，不失败。
        /// </summary>
        private void AttachDamageNumbers(BattleEntityView view)
        {
            if (_assets.DamageNumberLease == null) return;             // 取件降级已警告
            if (_assets.DamageNumberLease.Asset == null
                || _assets.DamageNumberLease.Asset.GetComponent<TMPro.TextMeshPro>() == null)
            {
                Log.Warning($"伤害数字底件缺 TextMeshPro——飘字降级:{BattleViewAssets.DamageNumberPrefab}", GameLogTags.Battle);
                return;
            }
            if (_worldClock == null)
            {
                Log.Warning("世界钟未注入——伤害数字降级（装配缺口，见 ContainerModule）", GameLogTags.Battle);
                return;
            }

            _damageNumbers = new BattleDamageNumberDriver(view, NewDamageNumber, _worldClock,
                cameraOf: RenderCameraOf(),       // billboard 面对局渲染相机（非 Camera.main——叠加形态会拿错）
                materials: _assets.DamageNumberMaterials,   // 逐档材质（四档不齐 = null 走底件默认，取件处已警告）
                damageNumbersEnabled: _damageNumbersEnabled,
                style: new DamageNumberStyleResolver(_strategy.DamageStyle),   // 表驱动四档 + 按值分带
                motion: _strategy.DamageMotion);   // 表驱动轨道参数
            _dispatcher?.Register(_damageNumbers);
            Log.Info("damage-numbers-attached", GameLogTags.Battle);
        }

        /// <summary>战斗特效装配（帧事件路由的 VFX 消费者）：火光吃 Fire、命中特效吃本地 Caused 的 Hit/Crit。</summary>
        private void AttachCombatFx(BattleEntityView view, Func<int, Transform> activeMuzzleOf, Action<int> onFireSlot)
        {
            if (_vfx == null)
            {
                Log.Warning("VFX 服务未注入——枪口火光/命中特效降级（装配缺口，见 ContainerModule）", GameLogTags.Battle);
                return;
            }
            _muzzleFlash = new BattleMuzzleFlashDriver(view, _vfx, _weaponPresentation, activeMuzzleOf, onFireSlot);
            _impactFx = new BattleImpactFxDriver(_vfx, activeMuzzleOf);
            _tracers = new BattleTracerDriver(view, activeMuzzleOf);
            _dispatcher?.Register(_muzzleFlash);
            _dispatcher?.Register(_impactFx);
            _dispatcher?.Register(_tracers);
        }

        /// <summary>挂远端开火火光：消费会话公共战斗事件面的开火队列，把他人开火落到其枪口挂点。</summary>
        private void AttachRemoteFireFx(PublicCombatFeed feed, BattleEntityView view,
            Func<int, Transform> activeMuzzleOf, Action<int> onFireSlot)
        {
            if (_vfx == null) return;                      // VFX 已整体降级（AttachCombatFx 处已警告）
            _remoteFire = new BattleRemoteMuzzleFlashDriver(view, feed, _vfx, _weaponPresentation, activeMuzzleOf, onFireSlot);
            Log.Info("remote-fire-attached", GameLogTags.Battle);
        }

        /// <summary>挂对局音效（命中反馈消费者；并发预算归 AudioService Effect 组）。</summary>
        private void AttachAudio(BattleEntityView view)
        {
            if (_audio == null)
            {
                Log.Warning("Audio 服务未注入——对局音效降级（装配缺口，见 ContainerModule）", GameLogTags.Battle);
                return;
            }
            if (_assets.AudioLeases.Count == 0) return;           // 全缺已在取件处逐条警告

            _battleAudio = new BattleAudioDriver(_audio,
                fire: _assets.LeasedClip(BattleAudioDriver.FireClipLocation),
                hit: _assets.LeasedClip(BattleAudioDriver.HitClipLocation),
                crit: _assets.LeasedClip(BattleAudioDriver.CritClipLocation),
                death: _assets.LeasedClip(BattleAudioDriver.DeathClipLocation),
                view: view,
                weaponPresentation: _weaponPresentation,
                clipResolver: _assets.LeasedClip);
            _dispatcher?.Register(_battleAudio);
        }

        /// <summary>
        /// 对局**渲染相机**解析（伤害飘字 billboard 面用）：Cinemachine brain 的 OutputCamera—— **不走 Camera.main**（叠加开发形态下 boot 相机不随场景销毁且带 。）。
        /// </summary>
        private Func<UnityEngine.Camera> RenderCameraOf()
            => _camera is IRenderCameraSource cameraSource
                ? new Func<UnityEngine.Camera>(cameraSource.TryGetRenderCamera)
                : (Func<UnityEngine.Camera>)null;

        /// <summary>飘字实例工厂（驱动池的 create 回调）：底件实例化挂视图根，随离场拆。</summary>
        private TMPro.TextMeshPro NewDamageNumber()
        {
            var go = UnityEngine.Object.Instantiate(_assets.DamageNumberLease.Asset, _viewRoot);
            go.name = "DamageNumber";
            go.SetActive(false);                                 // 池化语义：归还/空闲即隐藏
            return go.GetComponent<TMPro.TextMeshPro>();
        }
    }
}
