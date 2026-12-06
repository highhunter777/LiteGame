using System;
using LiteFramework.Services.Presentation;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.HotFramework.Vfx;
using LiteSim.Combat.Events;
using UnityEngine;

namespace LiteGame.Battle.Combat.Weapons.Presentation.Fx
{
    /// <summary>
    /// 命中与着墙特效表现组件：订阅 Match EventBus 的 <see cref="HitFeedbackContext"/>，
    /// 本地造成的 Hit/Crit/ObstacleHit 在受击世界位沿入射反方向播放对应命中特效。
    /// </summary>
    public sealed class BattleImpactFxDriver : PresentationComponentBase
    {
        public const string EffectName = "fx_impact_enemy";
        public const string CritEffectName = "fx_impact_enemy_crit";
        public const string WallEffectName = "fx_impact_wall";

        private const float CritScale = 1f;

        private readonly IVfxService _vfx;
        private readonly Func<int, Transform> _activeMuzzleOf;

        public BattleImpactFxDriver(IVfxService vfx, Func<int, Transform> activeMuzzleOf = null)
            : base(PresentationPhase.WorldFx, order: 20)
        {
            _vfx = vfx ?? throw new ArgumentNullException(nameof(vfx));
            _activeMuzzleOf = activeMuzzleOf;
        }

        public int ImpactCount { get; private set; }
        public int WallImpactCount { get; private set; }

        protected override void OnAttach()
        {
            SubscribeSignal<HitFeedbackContext>(OnHitFeedback);
        }

        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (IsDisposed) return;

            if (ctx.Kind == FrameEventKind.ObstacleHit)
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
            if (ctx.LocalRole != HitLocalRole.Caused) return;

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

        protected override void OnDispose()
        {
            _vfx.StopAll(this);
        }
    }
}
