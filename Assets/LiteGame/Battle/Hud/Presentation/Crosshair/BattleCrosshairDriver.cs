using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteSim.Combat.Config;
using LiteSim.Combat.Events;
using System;
using LiteSim;
using LiteSim.Combat;
using UnityEngine;
using UnityEngine.UI;
using LiteFramework;
using LiteFramework.Adapters.Unity;
using LiteGame;


namespace LiteGame.Battle.Hud.Presentation.Crosshair
{
    /// <summary>
    /// 对局准心表现组件：订阅 Match EventBus 的 <see cref="HitFeedbackContext"/>（连发张开与命中确认）
    /// 与 <see cref="BattleScopeStateSignal"/>（光学开镜时自动隐藏普通准心）。
    /// </summary>
    public sealed class BattleCrosshairDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Hud;
        public int Order => 0;

        public void Attach(IEventBus events, SubscriptionBag subscriptions)
        {
            if (events != null && !events.IsDisposed && subscriptions != null)
            {
                events.SubscribeSignal<HitFeedbackContext>(subscriptions, OnHitFeedback);
                events.SubscribeSignal<BattleScopeStateSignal>(subscriptions, OnScopeStateChanged);
            }
        }

        private void OnScopeStateChanged(in BattleScopeStateSignal signal) => SetScoped(signal.Active);
        /// <summary>散布→准心张开的下界（有效散布角 ≤ 0 / 未装备 = 基线）。</summary>
        public const float MinSpreadScale = 1f;

        /// <summary>满张开参照角（度）：有效散布角达此值 → 满张（线性钳制）。步枪瞄准 1.2° ⇒ 0.24 满张、
        /// 腰射 4.8° ⇒ 0.96 满张；霰弹瞄准 3° ⇒ 0.6、腰射 12° ⇒ 钳满。**角度→倍率映射的参照常量**
        /// （实机目测定档）；按武器的"开多大"由表行 static_max_scale 承载，不在此再设档。</summary>
        public const float SpreadFullDegrees = 5f;

        /// <summary>连发张开回正速率（1/s，指数衰减）：残余按 e^(−rate·dt) 收敛。推导：480rpm
        /// （8 发/s）连发时稳态张开 ≈ 每发增量×射速/速率（0.05×8/3 ≈ 0.13 倍率），停手 ~0.3s
        /// 收回大半——"连射渐张、停手即收"的观感档（实机定档随调参面可再调）。</summary>
        public const float BurstRecoverPerSecond = 3f;

        /// <summary>后坐回弹速率（1/s，指数衰减）：冲量残余按 e^(−rate·dt) 回正。推导：与步枪射速
        /// 间隔（0.1s/发）同量级——连发时冲量叠成有限"抖动带"（稳态 ≈ 每发冲量×射速/速率）而非飞走。</summary>
        public const float KickRecoverPerSecond = 10f;

        private readonly BattleEntityView _view;
        private readonly InputService _input;              // 上下文门被拦 → 藏准心还光标；null = 无输入形态（不拦）
        private readonly Func<bool> _isLocalDead;           // 阵亡门：阵亡期间藏准心（null = 无阵亡事实，不施加该门）
        private readonly RectTransform _plane;               // Overlay 画布根（坐标换算基准；测试可用任意 RectTransform）
        private readonly RectTransform _reticle;
        private readonly GameObject _hip;
        private readonly GameObject _ads;
        private readonly CrosshairFeelProfile _feel;            // null = 无表装配（灰盒/测试）→ 防御回落 Default
        private readonly Action<bool> _setCursorVisible;    // 注入位：默认 no-op（光标实写已收编 PointerLockService）；测试注入断言驱动意向
        private float _lastScale = MinSpreadScale;          // 准心缩放脏位（值变化才写 Transform）
        private float _burstOpen;                            // 连发临时张开残余（倍率增量，≥0）
        private float _kick;                                 // 后坐冲量残余（画布像素，≥0——上跳偏移）
        private readonly RectTransform _hitmarkerRoot;       // 命中确认 X 标记（Hud_Battle.prefab 预制节点；缺件静默降级）
        private readonly Image[] _hitmarkerTicks;
        private Color _hitmarkerColor;
        private float _hitmarkerTimer;
        private float _hitmarkerDuration;
        private float _hitmarkerBaseScale = 1f;
        private bool _scoped;
        private bool _disposed;

        /// <summary>狙击开镜状态通知（开镜时隐藏普通准心，交由狙击镜十字线接管）。</summary>
        public void SetScoped(bool scoped) => _scoped = scoped;

        public BattleCrosshairDriver(BattleEntityView view, InputService input, RectTransform plane,
            RectTransform reticle, GameObject hip, GameObject ads,
            Action<bool> setCursorVisible = null,
            CrosshairFeelProfile feel = null,
            Func<bool> isLocalDead = null,
            RectTransform hitmarkerRoot = null,
            Image[] hitmarkerTicks = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _input = input;
            _plane = plane ?? throw new ArgumentNullException(nameof(plane));
            _reticle = reticle ?? throw new ArgumentNullException(nameof(reticle));
            _hip = hip;
            _ads = ads;
            _feel = feel;
            _isLocalDead = isLocalDead;                       // 可选：装配侧有阵亡事实时注入
            _hitmarkerRoot = hitmarkerRoot;
            _hitmarkerTicks = hitmarkerTicks;
            if (_hitmarkerRoot != null) _hitmarkerRoot.gameObject.SetActive(false);
            _setCursorVisible = setCursorVisible ?? NoCursorWrite;    // 光标实写收编 PointerLockService（TPS）；默认 no-op，注入位供测试
        }

        /// <summary>已计入张开/后坐的本地开火发数（诊断面——"开了几枪就该张几下"的对账读口）。</summary>
        public int ShotPulseCount { get; private set; }

        /// <summary>每渲染帧驱动（<paramref name="elapseSeconds"/> = 真实帧间隔——张开/后坐的回正节拍
        /// 走真实时间；含后坐偏移的位置每帧写——回弹是连续动画面，无脏位可省）。</summary>
        public void Tick(float elapseSeconds)
        {
            if (_disposed) return;

            bool blocked = _input != null && _input.IsBlocked;
            bool localReady = _view.HasLocalDisplay && _view.LocalEntityId != 0;
            bool dead = _isLocalDead != null && _isLocalDead();   // 阵亡期间不显示准心（复活面板大数字占屏心）
            bool show = localReady && !blocked && !dead && !_scoped;

            _reticle.gameObject.SetActive(show);
            _setCursorVisible(!(localReady && !blocked && !dead)); // 狙击开镜期间仍保持锁定光标

            if (!show) return;

            int slot = -1;
            bool hasSlot = _view.LocalEntityId != 0 && _view.TryGetSlot(_view.LocalEntityId, out slot);
            bool aiming = hasSlot && _view.IsAiming(slot);
            if (_hip != null) _hip.SetActive(!aiming);       // 形态组缺失 = 单形态退化（构造侧容忍 null）
            if (_ads != null) _ads.SetActive(aiming);

            // 回正（dt 钳 ≥0：暂停/首帧不倒扣；指数衰减连续无突变；小残归零收口免常驻脏写）。
            float dt = elapseSeconds > 0f ? elapseSeconds : 0f;
            if (dt > 0f)
            {
                _burstOpen *= Mathf.Exp(-CrosshairTuning.BurstRecoverOf(BurstRecoverPerSecond) * dt);
                _kick *= Mathf.Exp(-CrosshairTuning.GetKickRecoveryRate(KickRecoverPerSecond) * dt);
                if (_burstOpen < 1e-4f) _burstOpen = 0f;
                if (_kick < 0.05f) _kick = 0f;
            }

            // 位置：恒钉画布中心（TPS 屏心——全屏居中 Overlay 画布的局部原点即屏心）+ 后坐上跳残余。
            _reticle.localPosition = new Vector3(0f, _kick, 0f);
            TickHitmarker(dt);

            // 缩放：静态散布张开（按武器行满张倍率）+ 连发增量，钳连发总上限（值变化才写 Transform）。
            CrosshairFeel feel = hasSlot ? FeelOf(slot) : CrosshairFeel.Default;
            float scale = StaticScaleOf(in feel, hasSlot, slot, aiming) + _burstOpen;
            float cap = CrosshairTuning.BurstCapOf(feel.BurstCap);
            if (scale > cap) scale = cap;
            if (Mathf.Abs(scale - _lastScale) > 1e-4f)
            {
                _lastScale = scale;
                _reticle.localScale = new Vector3(scale, scale, 1f);
            }
        }

        /// <summary>本地 Fire 帧事件 → 连发张开增量 + 后坐冲量（其余事件/他人开火不吃——
        /// <see cref="CombatFeedbackEventBridge"/> 已把"我开枪"解析为 <see cref="HitLocalRole.Caused"/>；
        /// 回滚重放段的静默门在其上游（BattleEntityView 静默门）保证，重放不重计入）。</summary>
        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (_disposed) return;
            if (ctx.LocalRole != HitLocalRole.Caused) return;

            if (ctx.Kind == FrameEventKind.Death)
            {
                TriggerHitmarker(new Color(1.0f, 0.28f, 0.16f, 1.0f), duration: 0.26f, scale: 1.50f);
                return;
            }
            if (ctx.Kind == FrameEventKind.Crit)
            {
                TriggerHitmarker(new Color(1.0f, 0.18f, 0.22f, 1.0f), duration: 0.18f, scale: 1.32f);
                return;
            }
            if (ctx.Kind == FrameEventKind.Hit)
            {
                TriggerHitmarker(new Color(0.98f, 0.98f, 0.98f, 0.95f), duration: 0.12f, scale: 1.0f);
                return;
            }

            if (ctx.Kind != FrameEventKind.Fire) return;
            if (ctx.Slot < 0) return;

            CrosshairFeel feel = FeelOf(ctx.Slot);
            // 增量累加，钳"以基线为参照"的增量上限（静态分量最小是基线 ⇒ 总值 ≤ 连发上限恒成立；
            // Tick 处对总值二次钳——瞄准/腰射切换静态变低时同样不越 cap）
            float maxOpen = Mathf.Max(0f, CrosshairTuning.BurstCapOf(feel.BurstCap) - MinSpreadScale);
            _burstOpen = Mathf.Min(_burstOpen + CrosshairTuning.BurstGrowthOf(feel.BurstGrowth), maxOpen);
            _kick += CrosshairTuning.GetShotKick(feel.Kick);
            ShotPulseCount++;
        }

        private void TriggerHitmarker(Color color, float duration, float scale)
        {
            if (_hitmarkerRoot == null || _hitmarkerTicks == null || _hitmarkerTicks.Length == 0) return;
            _hitmarkerColor = color;
            _hitmarkerDuration = duration;
            _hitmarkerTimer = duration;
            _hitmarkerBaseScale = scale;
            _hitmarkerRoot.gameObject.SetActive(true);
            ApplyHitmarkerVisual(1f);
        }

        private void TickHitmarker(float dt)
        {
            if (_hitmarkerTimer <= 0f || _hitmarkerRoot == null) return;
            _hitmarkerTimer -= dt;
            if (_hitmarkerTimer <= 0f)
            {
                _hitmarkerTimer = 0f;
                _hitmarkerRoot.gameObject.SetActive(false);
                return;
            }
            float t = Mathf.Clamp01(_hitmarkerTimer / Mathf.Max(0.01f, _hitmarkerDuration));
            ApplyHitmarkerVisual(t);
        }

        private void ApplyHitmarkerVisual(float remainNormalized)
        {
            // 命中瞬间外扩冲击后迅速回稳，alpha 平滑淡出；抵消父级 _reticle 缩放以保持屏心锐利清晰。
            float invParent = _lastScale > 0.01f ? 1f / _lastScale : 1f;
            float punch = _hitmarkerBaseScale * (0.92f + 0.28f * remainNormalized) * invParent;
            _hitmarkerRoot.localScale = new Vector3(punch, punch, 1f);
            Color c = _hitmarkerColor;
            c.a *= remainNormalized;
            for (int i = 0; i < _hitmarkerTicks.Length; i++)
                if (_hitmarkerTicks[i] != null) _hitmarkerTicks[i].color = c;
        }

        /// <summary>槽位当前武器行的手感（未装备/无表装配/表缺行 → <see cref="CrosshairFeel.Default"/>，不猜）。</summary>
        private CrosshairFeel FeelOf(int slot)
        {
            if (!_view.TryGetWeaponDefId(slot, out int defId)) return CrosshairFeel.Default;
            return _feel != null && _feel.TryGet(defId, out CrosshairFeel feel) ? feel : CrosshairFeel.Default;
        }

        /// <summary>动态散布张开：直接读取与 ShootingSystem 同源的实时有效散布角（静止首发 0° 紧收、连发/移动同拍张开）。</summary>
        private float StaticScaleOf(in CrosshairFeel feel, bool hasSlot, int slot, bool aiming)
        {
            if (!hasSlot || !_view.TryGetEffectiveSpreadDegrees(slot, out float effective)) return MinSpreadScale;
            float k = Mathf.Clamp01(effective / SpreadFullDegrees);
            float max = CrosshairTuning.StaticMaxOf(feel.StaticMaxScale);
            return MinSpreadScale + (max - MinSpreadScale) * k;
        }

        /// <summary>无注入位回退：屏幕零点（无设备/触屏形态——生产鼠标位经设备源适配器注入）。</summary>
        /// <summary>光标实写的 no-op 默认（TPS 收编后 Cursor 唯一写者是 PointerLockService）。</summary>
        private static void NoCursorWrite(bool visible) { }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _hitmarkerTimer = 0f;
            if (_hitmarkerRoot != null) _hitmarkerRoot.gameObject.SetActive(false);
            _setCursorVisible(true);                          // 驱动意向（注入位供测试断言；光标实写归 PointerLockService）
        }
    }
}
