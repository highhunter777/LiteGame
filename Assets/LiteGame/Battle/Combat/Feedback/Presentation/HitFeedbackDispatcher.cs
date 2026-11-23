using LiteSim.Combat.Events;
using LiteSim;
using UnityEngine;
using LiteSim.Combat;
using LiteGame.Battle.Settlement.Ranking.Logic;
using LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers;
using LiteSim.Match;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using System.Collections.Generic;
using LiteFramework;
using LiteFramework.Core.Event;

namespace LiteGame.Battle.Combat.Feedback.Presentation
{
    /// <summary>
    /// 命中反馈上下文（分发器在静默门之后解析交付——消费者不自行解事件、不重复解析槽位）。
    /// </summary>
    public readonly struct HitFeedbackContext
    {
        /// <summary>事件类型（Fire/Hit/Death/Crit/Explosion）。</summary>
        public readonly FrameEventKind Kind;

        /// <summary>事件主体 Id（见类注释义）。</summary>
        public readonly long EntityId;

        /// <summary>事件对象 Id（见类注释义；Fire 无对象为 0）。</summary>
        public readonly long OtherId;

        /// <summary>主体槽位（BattleEntityView 槽位解析；实体不存在/未对齐 = -1）。</summary>
        public readonly int Slot;

        /// <summary>对象槽位（无对象或解析失败 = -1）。</summary>
        public readonly int OtherSlot;

        /// <summary>数值（Hit/Crit = 伤害量；其余按 Kind 释义）。</summary>
        public readonly int Value;

        /// <summary>事件位置（Sim 空间直映世界——与 BattleEntityView.LocalDisplayPosition 同式）。</summary>
        public readonly Vector3 WorldPos;

        /// <summary>本地角色（造成/承受/旁观）。</summary>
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

    /// <summary>
    /// 命中反馈消费者（分发器注册面）：伤害数字为首个消费者。
    /// </summary>
    public interface IHitFeedbackConsumer
    {
        /// <summary>单个命中反馈事件（按注册序调用；未覆盖的事件类型不处理即可）。</summary>
        void OnHitFeedback(in HitFeedbackContext ctx);
    }

    /// <summary>
    /// B3 战斗策略的**不可变投影**（纯件、零引擎）：规则四值 + 排行策略 + 伤害数字样式/轨道 + 结算名前缀。
    /// </summary>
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

        /// <summary>缺表/缺行默认（与表驱动前的 C# 常量同值）。</summary>
        public static BattleStrategyProfile Default => new BattleStrategyProfile(
            MatchRules.Default, BattleRankPolicy.Default,
            DamageNumberStyleProfile.Default, DamageNumberMotion.DefaultProfile, "玩家");
    }

    /// <summary>
    /// 命中分发器（《命中反馈与伤害数字专项设计》§4.1）：帧事件 → 命中反馈消费者的**编排方接线件**。
    /// </summary>
    public sealed class HitFeedbackDispatcher : IDisposable
    {
        private readonly BattleEntityView _view;
        private readonly IEventSubscription _subscription;
        private readonly List<IHitFeedbackConsumer> _consumers = new List<IHitFeedbackConsumer>(4);
        private bool _disposed;

        /// <summary>已注册消费者数（诊断/测试面）。</summary>
        public int ConsumerCount => _consumers.Count;

        public HitFeedbackDispatcher(BattleEntityView view)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _subscription = _view.Events?.SubscribeSignal<FrameEvent>(OnFrameEvent);   // 静默门之后
        }

        /// <summary>注册消费者（转发序 = 注册序）；null 拒收、重复注册幂等。</summary>
        public void Register(IHitFeedbackConsumer consumer)
        {
            if (_disposed || consumer == null || _consumers.Contains(consumer)) return;
            _consumers.Add(consumer);
        }

        /// <summary>摘除消费者（Dispose 后调用为空操作）。</summary>
        public bool Unregister(IHitFeedbackConsumer consumer)
        {
            return !_disposed && _consumers.Remove(consumer);
        }

        /// <summary>
        /// 权威反馈注入点（公共战斗事件面 → Death/Hit/Crit）：与 Sim 帧事件走**同一条**消费者解析/分发， 但不受静默门影响（权威事实不参与预测去重）。
        /// </summary>
        public void DispatchAuthoritative(in FrameEvent e) => OnFrameEvent(in e);

        private void OnFrameEvent(in FrameEvent e)
        {
            if (_disposed || _consumers.Count == 0) return;

            HitFeedbackContext ctx = Resolve(in e);
            for (int i = 0; i < _consumers.Count; i++)
                _consumers[i].OnHitFeedback(in ctx);
        }

        /// <summary>
        /// 事件解析（一次性、集中在此——消费者不重复解析）： - 槽位：BattleEntityView.TryGetSlot（实体 Id → 稳定槽位）。
        /// </summary>
        private HitFeedbackContext Resolve(in FrameEvent e)
        {
            int slot = _view.TryGetSlot(e.EntityId, out int s) ? s : -1;
            int otherSlot = e.OtherId != 0 && _view.TryGetSlot(e.OtherId, out int os) ? os : -1;

            HitLocalRole role = ResolveLocalRole(in e);

            return new HitFeedbackContext(e.Kind, e.EntityId, e.OtherId,
                slot, otherSlot, e.Value, new Vector3(e.Pos.X, e.Pos.Y, e.Pos.Z), role);
        }

        /// <summary>
        /// 本地角色判定（**按事件语义分派，不按"主体/对象"一刀切**）。
        /// </summary>
        private HitLocalRole ResolveLocalRole(in FrameEvent e)
        {
            HitLocalRole role = HitLocalRole.Bystander;
            long local = _view.LocalEntityId;
            if (local == 0) return role;              // 本地未对齐：如实旁观，不猜

            if (e.Kind == FrameEventKind.Fire || e.Kind == FrameEventKind.ObstacleHit)
                return e.EntityId == local ? HitLocalRole.Caused : HitLocalRole.Bystander;

            if (e.EntityId == local) return HitLocalRole.Received;
            if (e.OtherId != 0 && e.OtherId == local) return HitLocalRole.Caused;
            return HitLocalRole.Bystander;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _subscription?.Dispose();                 // 先摘订阅：此后到达的事件一律不再进入本类
            _consumers.Clear();
        }
    }
}
