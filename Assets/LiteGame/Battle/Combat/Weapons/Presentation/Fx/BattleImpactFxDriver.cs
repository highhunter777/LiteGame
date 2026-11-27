using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteSim.Combat.Events;
using System;
using LiteSim;
using UnityEngine;
using LiteFramework;

using LiteGame.HotFramework.Vfx;
using LiteSim.Combat;


namespace LiteGame.Battle.Combat.Weapons.Presentation.Fx
{
    /// <summary>
    /// 命中特效驱动（帧事件路由 HitFeedbackDispatcher 的消费者）：
    /// **本地造成的 Hit/Crit/ObstacleHit → 受击点世界位沿入射反方向播放对应命中特效**（PlayAt——打哪留哪，不跟随实体）。
    /// </summary>
    public sealed class BattleImpactFxDriver : IHitFeedbackConsumer, IDisposable
    {
        /// <summary>命中特效资源名（"命名即引用"→ `Assets/LiteGame/Battle/Content/FX/fx_impact_enemy.prefab`）。</summary>
        public const string EffectName = "fx_impact_enemy";
        public const string CritEffectName = "fx_impact_enemy_crit";

        /// <summary>着墙特效资源名（"命名即引用"→ `Assets/LiteGame/Battle/Content/FX/fx_impact_wall.prefab`）。</summary>
        public const string WallEffectName = "fx_impact_wall";

        /// <summary>爆头档缩放（由专用 Prefab 自身尺寸控制，代码不再叠加二次放大）。</summary>
        private const float CritScale = 1f;

        private readonly IVfxService _vfx;
        private readonly Func<int, Transform> _activeMuzzleOf;
        private bool _disposed;

        public BattleImpactFxDriver(IVfxService vfx, Func<int, Transform> activeMuzzleOf = null)
        {
            _vfx = vfx ?? throw new ArgumentNullException(nameof(vfx));
            _activeMuzzleOf = activeMuzzleOf;
        }

        /// <summary>已播出弹着的次数（诊断面）。</summary>
        public int ImpactCount { get; private set; }

        /// <summary>已播出着墙弹着的次数（诊断面）。</summary>
        public int WallImpactCount { get; private set; }

        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (_disposed) return;

            if (ctx.Kind == FrameEventKind.ObstacleHit)                     // 着墙：本地打墙 → 障碍命中点
            {
                if (ctx.LocalRole != HitLocalRole.Caused) return;
                if (TryResolveImpactRotation(ctx.Slot, ctx.WorldPos, out Quaternion wallRot))
                    _vfx.PlayAt(WallEffectName, ctx.WorldPos, wallRot, 1f, owner: this);
                else
                    _vfx.PlayAt(WallEffectName, ctx.WorldPos, 1f, owner: this);
                WallImpactCount++;
                return;
            }

            if (ctx.Kind != FrameEventKind.Hit && ctx.Kind != FrameEventKind.Crit) return;
            if (ctx.LocalRole != HitLocalRole.Caused) return;               // 只播"我打中敌人"

            string fxName = ctx.Kind == FrameEventKind.Crit ? CritEffectName : EffectName;
            float scale = ctx.Kind == FrameEventKind.Crit ? CritScale : 1f;
            if (TryResolveImpactRotation(ctx.OtherSlot, ctx.WorldPos, out Quaternion hitRot))
                _vfx.PlayAt(fxName, ctx.WorldPos, hitRot, scale, owner: this);
            else
                _vfx.PlayAt(fxName, ctx.WorldPos, scale, owner: this);
            ImpactCount++;
        }

        private bool TryResolveImpactRotation(int shooterSlot, Vector3 hitPos, out Quaternion rot)
        {
            rot = Quaternion.identity;
            if (shooterSlot < 0 || _activeMuzzleOf == null) return false;
            Transform muzzle = _activeMuzzleOf(shooterSlot);
            if (muzzle == null) return false;
            Vector3 back = muzzle.position - hitPos;
            if (back.sqrMagnitude < 1e-4f) return false;
            rot = Quaternion.LookRotation(back.normalized, Vector3.up);
            return true;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _vfx.StopAll(this);                     // 本件播过的弹着整体收回（不等自然到期——离场计数须归零）
        }
    }
}
