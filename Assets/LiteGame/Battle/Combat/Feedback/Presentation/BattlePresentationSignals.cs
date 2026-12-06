using System;
using LiteFramework.Services.Presentation;
using LiteGame.Battle.Combat.Feedback.Logic;
using LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers;
using LiteGame.Battle.Settlement.Ranking.Logic;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteMath;
using LiteSim.Combat.Events;
using LiteSim.Match;
using UnityEngine;

namespace LiteGame.Battle.Combat.Feedback.Presentation
{
    /// <summary>
    /// 战斗反馈表现信号（零 GC 值类型，经 Match 作用域 <c>IEventBus.PublishSignal</c> 派发给全体表现组件）：
    /// 统一承载本地预测静默门事件、权威命中/击杀反馈与远端开火事实。
    /// </summary>
    public readonly struct HitFeedbackContext
    {
        public readonly FrameEventKind Kind;
        public readonly long EntityId;
        public readonly long OtherId;
        public readonly int Slot;
        public readonly int OtherSlot;
        public readonly int Value;
        public readonly Vector3 WorldPos;
        public readonly HitLocalRole LocalRole;

        public HitFeedbackContext(FrameEventKind kind, long entityId, long otherId,
            int slot, int otherSlot, int value, Vector3 worldPos, HitLocalRole localRole)
        {
            Kind = kind;
            EntityId = entityId;
            OtherId = otherId;
            Slot = slot;
            OtherSlot = otherSlot;
            Value = value;
            WorldPos = worldPos;
            LocalRole = localRole;
        }
    }

    /// <summary>光学开镜态变更表现信号（由相机视角控制器发往 Match EventBus，驱动狙击镜 HUD 与准心显隐解耦）。</summary>
    public readonly struct BattleScopeStateSignal
    {
        public readonly bool Active;
        public readonly int ZoomLevel;
        public readonly bool CanSwitchZoom;

        public BattleScopeStateSignal(bool active, int zoomLevel, bool canSwitchZoom)
        {
            Active = active;
            ZoomLevel = zoomLevel;
            CanSwitchZoom = canSwitchZoom;
        }
    }

    /// <summary>B3 战斗策略不可变投影：规则四值 + 排行策略 + 伤害数字样式/轨道 + 结算名前缀。</summary>
    public readonly struct BattleStrategyProfile
    {
        public readonly MatchRules Rules;
        public readonly BattleRankPolicy Rank;
        public readonly DamageNumberStyleProfile DamageStyle;
        public readonly DamageNumberMotionProfile DamageMotion;
        public readonly string ResultNamePrefix;

        public BattleStrategyProfile(MatchRules rules, BattleRankPolicy rank,
            DamageNumberStyleProfile damageStyle, DamageNumberMotionProfile damageMotion,
            string resultNamePrefix)
        {
            Rules = rules;
            Rank = rank;
            DamageStyle = damageStyle;
            DamageMotion = damageMotion;
            ResultNamePrefix = string.IsNullOrEmpty(resultNamePrefix) ? "玩家" : resultNamePrefix;
        }

        public static BattleStrategyProfile Default => new BattleStrategyProfile(
            MatchRules.Default, BattleRankPolicy.Default,
            DamageNumberStyleProfile.Default, DamageNumberMotion.DefaultProfile, "玩家");
    }

    /// <summary>
    /// 战斗表现事件规范化组件（PreSync 阶段）：
    /// 订阅静默门后的 <see cref="FrameEvent"/> 信号，并在每帧排空 <see cref="PublicCombatFeed"/> 的权威命中、
    /// 击杀与远端开火队列，统一解析槽位与 <see cref="HitLocalRole"/> 后通过 Match <c>IEventBus</c>
    /// 广播 <see cref="HitFeedbackContext"/> 信号。彻底取代平行消费者列表。
    /// </summary>
    public sealed class CombatFeedbackEventBridge : PresentationComponentBase
    {
        private readonly BattleEntityView _view;
        private readonly PublicCombatFeed _feed;

        public CombatFeedbackEventBridge(BattleEntityView view, PublicCombatFeed feed = null)
            : base(PresentationPhase.PreSync, order: 0)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _feed = feed;
        }

        protected override void OnAttach()
        {
            SubscribeSignal<FrameEvent>(OnFrameEvent);
        }

        protected override void OnTick(float deltaSeconds)
        {
            if (_feed == null || Events == null || Events.IsDisposed) return;

            while (_feed.TryDequeueHit(out PublicCombatFeed.HitEntry hit))
            {
                var e = new FrameEvent
                {
                    Kind = hit.Crit ? FrameEventKind.Crit : FrameEventKind.Hit,
                    EntityId = hit.Target,
                    OtherId = hit.Shooter,
                    Value = hit.Value,
                    Pos = new SimVector3(hit.PosX, hit.PosY, hit.PosZ),
                };
                PublishResolved(in e);
            }

            while (_feed.TryDequeueKillFeedback(out PublicCombatFeed.KillEntry kill))
            {
                Vector3 pos = Vector3.zero;
                if (_view.TryGetSlot(kill.Victim, out int slot)
                    && _view.TryGetView(slot, out GameObject go) && go != null)
                    pos = go.transform.position;

                var e = new FrameEvent
                {
                    Kind = FrameEventKind.Death,
                    EntityId = kill.Victim,
                    OtherId = kill.Killer,
                    Pos = new SimVector3(pos.x, pos.y, pos.z),
                };
                PublishResolved(in e);
            }

            while (_feed.TryDequeueFire(out PublicCombatFeed.FireEntry fire))
            {
                if (fire.Shooter == 0L || fire.Shooter == _view.LocalEntityId) continue;
                var e = new FrameEvent
                {
                    Kind = FrameEventKind.Fire,
                    EntityId = fire.Shooter,
                    OtherId = 0L,
                };
                PublishResolved(in e);
            }
        }

        /// <summary>权威事件直推入口（供测试/扩展按同一规范化路径发往 Match EventBus）。</summary>
        public void DispatchAuthoritative(in FrameEvent e) => PublishResolved(in e);

        private void OnFrameEvent(in FrameEvent e) => PublishResolved(in e);

        private void PublishResolved(in FrameEvent e)
        {
            if (IsDisposed || Events == null || Events.IsDisposed) return;
            HitFeedbackContext ctx = Resolve(in e);
            Events.PublishSignal(in ctx);
        }

        private HitFeedbackContext Resolve(in FrameEvent e)
        {
            int slot = _view.TryGetSlot(e.EntityId, out int s) ? s : -1;
            int otherSlot = e.OtherId != 0 && _view.TryGetSlot(e.OtherId, out int os) ? os : -1;
            HitLocalRole role = ResolveLocalRole(in e);

            return new HitFeedbackContext(e.Kind, e.EntityId, e.OtherId,
                slot, otherSlot, e.Value, new Vector3(e.Pos.X, e.Pos.Y, e.Pos.Z), role);
        }

        private HitLocalRole ResolveLocalRole(in FrameEvent e)
        {
            long local = _view.LocalEntityId;
            if (local == 0L) return HitLocalRole.Bystander;

            if (e.Kind == FrameEventKind.Fire || e.Kind == FrameEventKind.ObstacleHit)
                return e.EntityId == local ? HitLocalRole.Caused : HitLocalRole.Bystander;

            if (e.EntityId == local) return HitLocalRole.Received;
            if (e.OtherId != 0L && e.OtherId == local) return HitLocalRole.Caused;
            return HitLocalRole.Bystander;
        }
    }
}
