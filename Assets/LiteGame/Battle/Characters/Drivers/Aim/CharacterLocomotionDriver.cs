using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Services.Animation.Backend;
using LiteFramework.Services.Animation.Definition;
using LiteFramework.Services.Animation.Loading;
using LiteFramework.Services.Animation.Playback;
using LiteFramework.Services.Animation.Request;
using LiteGame.Battle.Characters.Combat.Machine;
using LiteGame.Battle.Characters.Profiles;
using LiteGame.Battle.View.Entities;
using LiteSim.Combat.Events;
using LiteSim.Simulation;
using UnityEngine;

namespace LiteGame.Battle.Characters.Drivers.Aim
{
    /// <summary>
    /// 角色动画驱动器（单机双根：形态裁决收进 CombatAnimMachine，本类负责事实喂入、事件路由与槽位生命周期）。
    /// </summary>
    public sealed class CharacterLocomotionDriver : IDisposable, IModuleStats, IFrameEventAnimationConsumer
    {
        private readonly SimView _view;
        private readonly IEventSubscription _subscription;
        private readonly CharacterAnimationSetup _setup;
        private readonly CharacterAnimationSlot[] _slots = new CharacterAnimationSlot[SimConfig.MaxEntities];

        /// <summary>相机俯仰读数（TPS 俯仰姿态源；null = 无姿态形态——测试/非自由视角装配）。
        /// 注入位形态（不进构造依赖面：相机是视图服务，驱动只消费 float 事实）。</summary>
        private readonly Func<float> _cameraPitchOf;

        /// <summary>准心世界点（TPS ADS 枪口对齐源；null = 无瞄准形态——测试/非自由视角装配）。</summary>
        private readonly Func<Vector3?> _aimPointOf;

        private bool _disposed;

        public CharacterLocomotionDriver(SimView view, AnimationProfile profile,
            AnimationClipManifest manifest = null, Func<float> cameraPitchOf = null,
            Func<Vector3?> aimPointOf = null, IAnimationBackendFactory backendFactory = null,
            WeaponGripCatalog gripCatalog = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _setup = new CharacterAnimationSetup(profile, manifest, backendFactory, gripCatalog);
            _cameraPitchOf = cameraPitchOf;
            _aimPointOf = aimPointOf;

            _subscription = _view.Events?.SubscribeSignal<FrameEvent>(OnFrameEvent);   // 静默门之后；Dispose 时摘下
        }

        /// <summary>当前有动画播放器的实体视图数（诊断/测试）。</summary>
        public int AnimatedViews
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _slots.Length; i++) if (_slots[i]?.Player != null) n++;
                return n;
            }
        }

        /// <summary>清单条目未能登记的计数（聚合全部在役后端——片段引用缺失是缺包克隆的资源态观测；
        /// 恒 0 = 片源健康；后端换代重建后计数随旧后端回收，观测口径为当前在役面）。</summary>
        public int MissingManifestClips
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _slots.Length; i++) n += _slots[i]?.Backend?.MissingManifestClips ?? 0;
                return n;
            }
        }

        /// <summary>读槽位当前**形态**语义（诊断/HUD/测试）：移动根活跃 = MoveBlend；战斗根活跃 = Override 当前形态
        /// （开火/瞄准族为 AimIdle/AimMoveBlend 循环）。**换弹不在此列**——它不发起根迁移，走 Overlay 叠加层，
        /// 用 <see cref="TryGetReloadUpper"/> 读。无播放器/未开 → false。</summary>
        public bool TryGetCurrent(int slotIndex, out AnimationId id)
        {
            id = default;
            if (!TrySlot(slotIndex, out var s) || !s.Machine.Started) return false;

            var cur = s.Machine.Current;
            if (cur == CharacterAnimId.Idle || cur == CharacterAnimId.Moving)
            {
                id = CharacterAnimationIds.MoveBlend;             // 移动根恒 MoveBlend（同形态换权重）
                return true;
            }
            if (!s.Ctx.BodyForm.IsValid) return false;            // 战斗根：Override 当前形态
            id = s.Ctx.BodyForm;
            return true;
        }

        /// <summary>
        /// 读槽位当前形态与**权重**（诊断/HUD/测试）。
        /// </summary>
        public bool TryGetMotion(int slotIndex, out AnimationId id, float[] weights)
        {
            if (!TryGetCurrent(slotIndex, out id) || !TrySlot(slotIndex, out var s)) return false;

            if (id.Equals(CharacterAnimationIds.MoveBlend))
            {
                if (weights.Length < 3) return false;
                Array.Copy(s.Ctx.LocoWeightsCopy, weights, 3);
                return true;
            }
            if (id.Equals(CharacterAnimationIds.AimMoveBlend))
            {
                if (weights.Length < 4) return false;
                Array.Copy(s.Ctx.BodyWeightsCopy, weights, 4);
                return true;
            }
            return false;                                         // 单片段形态没有权重
        }

        /// <summary>读槽位当前**状态**（§11 诊断面 HSM 直读——测试/断言用：Fire*/Aim*/Idle/Moving）。
        /// 无播放器/机器未启动 → false。</summary>
        public bool TryGetAnimState(int slotIndex, out CharacterAnimId state)
        {
            state = default;
            if (!TrySlot(slotIndex, out var s) || !s.Machine.Started) return false;
            state = s.Machine.Current;
            return true;
        }

        /// <summary>读槽位 Override 当前形态句柄（测试观察"同形态续播不换句柄"——跨态续播的直证面）。</summary>
        public bool TryGetFormHandle(int slotIndex, out AnimationHandle handle)
        {
            handle = default;
            if (!TrySlot(slotIndex, out var s) || !s.Machine.Started || !s.Ctx.BodyHandle.IsValid) return false;
            handle = s.Ctx.BodyHandle;
            return true;
        }

        /// <summary>读槽位**换弹上半身叠加层**是否在场（诊断/测试：换弹不再发起根迁移，
        /// 腿照常由 Base MoveBlend 走——故换弹态只能从叠加层读，不能从形态读）。
        /// 无播放器/未建上下文 → false。</summary>
        public bool TryGetReloadUpper(int slotIndex)
        {
            if (!TrySlot(slotIndex, out var s)) return false;
            return s.Ctx.ReloadSubmitted;
        }

        /// <summary>读槽位换弹叠加层句柄（测试观察"同一事实期不重提交"）。无叠加层 → false。</summary>
        public bool TryGetReloadHandle(int slotIndex, out AnimationHandle handle)
        {
            handle = default;
            if (!TrySlot(slotIndex, out var s) || !s.Ctx.ReloadSubmitted) return false;
            handle = s.Ctx.ReloadHandle;
            return true;
        }

        /// <summary>
        /// 每渲染帧推进（SimView 之后调用——视图位置先更新，本类再喂事实推状态机）：视图增删检查 →
        /// 速度/方向测量 → 锁存与事实喂入 → 机.Tick（根→叶 OnUpdate + 事务帧末应用）→ 播放器采样推进。
        /// </summary>
        public void Tick(float realDelta)
        {
            if (_disposed) return;
            float dt = realDelta > 0f ? realDelta : 0f;

            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_view.TryGetView(i, out var go))
                {
                    ReleaseSlot(i);                       // 视图已回收（死亡/离场）：播放器随视图消失收口
                    continue;
                }

                var s = EnsureSlotFor(i, go);
                if (s == null) continue;                  // 灰盒视图：只记位置，不建播放器/状态机

                FeedFactsAndStep(i, go, s, dt);
                s.FinishFrame(go, _view.IsLocalSlot(i), _cameraPitchOf, _aimPointOf, dt);
            }
        }

        /// <summary>槽位建立：视图发现面（绑定组件）→ 片源判定 → 播放器/状态机/武器约束装配。</summary>
        /// <returns>灰盒视图返回 null（仅记帧间位置基准，不建播放器/机器）。</returns>
        private CharacterAnimationSlot EnsureSlotFor(int i, GameObject go)
        {
            var s = _slots[i] ?? (_slots[i] = new CharacterAnimationSlot());
            try
            {
                return s.Player != null || _setup.TryInitialize(s, i, go) ? s : null;
            }
            catch (Exception failure)
            {
                _slots[i] = null;
                try { s.Dispose(); }
                catch (Exception cleanupFailure)
                {
                    try { failure.Data["AnimationSlotCleanup"] = cleanupFailure; }
                    catch { /* 附加诊断失败不得替换首异常。 */ }
                }
                throw;
            }
        }

        /// <summary>每帧事实与状态机：测速低通/锁存 → 事实喂入 → 死亡轮询 → 机 Tick → 换弹叠加层提交。</summary>
        private void FeedFactsAndStep(int i, GameObject go, CharacterAnimationSlot s, float dt)
        {
            if (s.Motion.TryMeasure(go.transform.position, go.transform.rotation, dt,
                _view.HasSnapshotSource && !_view.IsLocalSlot(i), out float speed,
                out bool moving, out float angle))
            {
                // 事实喂入（单机单上下文——层间不引用，全部经 ctx 单点**整体替换**，无半更新态）。
                bool dead = _view.IsDead(i);
                s.Ctx.Feed(new SlotAnimFacts(
                    isAiming: _view.IsAiming(i),
                    isFireStance: _view.IsFireStance(i),   // 射击语境窗（Sim 权威——扣扳机/成功开火统一进窗）
                    isReloading: _view.IsReloading(i),  // 换弹事实（Sim 权威——武器私有面投影）
                    isDead: dead,
                    isMoving: moving,
                    speed: speed,
                    moveRelAngleDeg: angle));
                if (dead && s.Machine.Current != CharacterAnimId.Dead)
                {
                    s.Ctx.ReleaseReloadUpper();      // 死亡压过一切：换弹叠加层让位（下帧前即释放，不等轮询兜底）
                    s.Machine.Request(CharacterAnimId.Dead);   // 状态轮询路径：重建/迟到者按死亡事实强制进叶
                }

                s.Machine.Tick(dt);                   // 根→叶 OnUpdate + 事务帧末应用（一帧一事务）

                // 换弹：Overlay 上半身一次性叠加（**不进战斗根**——战斗根接管会停 Base MoveBlend， 脚定住而世界位移照旧即滑步）。
                s.Ctx.UpdateReloadUpper(s.Ctx.IsReloading, s.Ctx.IsDead);

            }

        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ExceptionDispatchInfo failure = null;
            try { _subscription?.Dispose(); }
            catch (Exception cleanupFailure) { failure = ExceptionDispatchInfo.Capture(cleanupFailure); }
            for (int i = 0; i < _slots.Length; i++)
            {
                try { ReleaseSlot(i); }
                catch (Exception cleanupFailure)
                {
                    if (failure == null) failure = ExceptionDispatchInfo.Capture(cleanupFailure);
                    else
                    {
                        try { failure.SourceException.Data[$"AnimationSlotCleanup:{i}"] = cleanupFailure; }
                        catch { /* 附加诊断失败不得替换首异常。 */ }
                    }
                }
            }
            failure?.Throw();
        }

        // ---- IFrameEventAnimationConsumer（§8：帧事件 → 播放请求）----。

        /// <summary>
        /// 帧事件消费（**逻辑帧边界**，由 Match 总线在静默门之后派发）：fire 事件即进 Fire 系——
        /// 语义/通道由战斗层装配期从 Profile 单源解析（构造期校验保留）。
        /// </summary>
        public void OnFrameEvent(in FrameEvent e)
        {
            if (_disposed) return;

            // 死亡不在这里处理：客户端的 Death 帧事件可能来自本地预测（已随 P0 预测隔离关闭），
            // 且事件不可撤销——死亡表现唯一读权威状态（Tick 的 IsDead 轮询）。本消费者只处理开火窗。
            if (e.Kind != FrameEventKind.Fire) return;            // 未覆盖事件类型不处理（Crit/Explosion 未预建）

            if (!_view.TryGetSlot(e.EntityId, out int slotIndex)) return;   // 主体已回收：丢弃（不补播、不猜）
            if (slotIndex < 0 || slotIndex >= _slots.Length) return;

            var s = _slots[slotIndex];
            if (s?.Player == null || s.Machine == null || !s.Machine.Started) return;   // 灰盒/未启动：无动画面

            s.Ctx.RefreshFireWindow();                            // 事件即活动：窗重置满窗（先于一切路由）

            var cur = s.Machine.Current;
            if (cur == CharacterAnimId.FireIdle || cur == CharacterAnimId.FireWalk)
                return;                                           // 已在战斗根：窗已刷（持枪循环由叶自维护）
            s.Machine.Request(s.Ctx.IsMoving ? CharacterAnimId.FireWalk : CharacterAnimId.FireIdle);
        }

        // ---- 内部：槽位生命周期与测量 ----。

        private void ReleaseSlot(int i)
        {
            var s = _slots[i];
            if (s == null) return;
            _slots[i] = null;
            s.Dispose();
        }

        private bool TrySlot(int slotIndex, out CharacterAnimationSlot s)
        {
            s = null;
            if (slotIndex < 0 || slotIndex >= _slots.Length) return false;
            s = _slots[slotIndex];
            return s?.Player != null && s.Machine != null;
        }

        // ---- IModuleStats（§11 诊断；调用方复用容器，禁止每次 new）----。

        string IModuleStats.StatsName => "Animation";

        void IModuleStats.Snapshot(Dictionary<string, string> into)
        {
            into.Clear();

            int channels = 0, nodes = 0, nodesMax = 0, unknown = 0, truncated = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                var b = _slots[i]?.Backend;
                if (b == null) continue;
                channels += b.ActiveChannels;
                nodes += b.PlayableCount;
                if (b.PlayableCount > nodesMax) nodesMax = b.PlayableCount;
                unknown += b.UnknownBindings;
                truncated += b.TruncatedBlends;
            }

            into["views"] = AnimatedViews.ToString();
            into["channels"] = channels.ToString();
            into["nodes"] = nodes.ToString();
            into["nodesMax"] = nodesMax.ToString();       // 单后端峰值：节点稳定性（§12）的观测值
            into["unknownBindings"] = unknown.ToString();
            into["truncatedBlends"] = truncated.ToString();
            into["missingManifestClips"] = MissingManifestClips.ToString();
        }

    }
}
