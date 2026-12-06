using System;
using LiteFramework.Services.Presentation;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteGame.HotFramework.Vfx;
using LiteSim.Combat.Events;
using UnityEngine;

namespace LiteGame.Battle.Combat.Weapons.Presentation.Fx
{
    /// <summary>
    /// 统一枪口火光表现组件（合并原本地与远端两套重复驱动）：
    /// 订阅 Match EventBus 的 <see cref="HitFeedbackContext"/>（<see cref="FrameEventKind.Fire"/>），
    /// 动态查询本地或远端开火者当前激活武器的 <c>Muzzle</c> 并按表播放火光。
    /// </summary>
    public sealed class BattleMuzzleFlashDriver : PresentationComponentBase
    {
        public const string EffectName = "fx_muzzle_flash";
        public const float EffectScale = 1f;

        private readonly BattleEntityView _view;
        private readonly IVfxService _vfx;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly Func<int, Transform> _activeMuzzleOf;

        public BattleMuzzleFlashDriver(BattleEntityView view, IVfxService vfx,
            WeaponPresentationCatalog weaponPresentation = null,
            Func<int, Transform> activeMuzzleOf = null)
            : base(PresentationPhase.WorldFx, order: 10)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _vfx = vfx ?? throw new ArgumentNullException(nameof(vfx));
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
            _activeMuzzleOf = activeMuzzleOf;
        }

        /// <summary>已播出火光的开火总次数（含本地与远端）。</summary>
        public int FlashCount { get; private set; }

        /// <summary>已播出远端开火火光的次数（诊断/测试面）。</summary>
        public int RemoteFlashCount { get; private set; }

        protected override void OnAttach()
        {
            SubscribeSignal<HitFeedbackContext>(OnHitFeedback);
        }

        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (IsDisposed) return;
            if (ctx.Kind != FrameEventKind.Fire) return;
            if (ctx.Slot < 0 || !_view.TryGetView(ctx.Slot, out var view) || view == null) return;

            Transform mount = _activeMuzzleOf != null ? _activeMuzzleOf(ctx.Slot) : null;
            if (mount == null) mount = WeaponMounts.FindMuzzle(view.transform);
            if (mount == null) return;

            string vfxName = ResolveVfxName(ctx.Slot);
            _vfx.Play(vfxName, mount, follow: true, EffectScale, owner: this);
            FlashCount++;
            if (ctx.LocalRole != HitLocalRole.Caused)
                RemoteFlashCount++;
        }

        private string ResolveVfxName(int slot)
        {
            if (_view.TryGetWeaponDefId(slot, out int defId)
                && _weaponPresentation.TryGet(defId, out WeaponVisualSpec spec)
                && !string.IsNullOrEmpty(spec.VfxName))
            {
                return spec.VfxName;
            }
            return EffectName;
        }

        protected override void OnDispose()
        {
            _vfx.StopAll(this);
        }
    }
}
