using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteSim.Combat.Events;
using System;
using UnityEngine;
using LiteGame.HotFramework.Vfx;

namespace LiteGame.Battle.Combat.Weapons.Presentation.Fx
{
    /// <summary>
    /// 枪口火光驱动（《动作与特效专项设计》表现件）：动态查询当前激活武器的 <c>Muzzle</c> 并按表播放火光，
    /// 同拍触发武器程序化后坐/部件微动。
    /// </summary>
    public sealed class BattleMuzzleFlashDriver : IHitFeedbackConsumer, IDisposable
    {
        /// <summary>默认火光资源名（缺表回落）。</summary>
        public const string EffectName = "fx_muzzle_flash";

        /// <summary>观感缩放（本地/远端火光共用同一缩放单源）。</summary>
        public const float EffectScale = 1f;

        private readonly BattleEntityView _view;
        private readonly IVfxService _vfx;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly Func<int, Transform> _activeMuzzleOf;
        private readonly Action<int> _onFireSlot;
        private bool _disposed;

        public BattleMuzzleFlashDriver(BattleEntityView view, IVfxService vfx,
            WeaponPresentationCatalog weaponPresentation = null,
            Func<int, Transform> activeMuzzleOf = null,
            Action<int> onFireSlot = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _vfx = vfx ?? throw new ArgumentNullException(nameof(vfx));
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
            _activeMuzzleOf = activeMuzzleOf;
            _onFireSlot = onFireSlot;
        }

        /// <summary>已播出火光的开火次数（诊断面——"开了几枪就该闪几下"）。</summary>
        public int FlashCount { get; private set; }

        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (_disposed) return;
            if (ctx.Kind != FrameEventKind.Fire) return;
            if (ctx.Slot < 0 || !_view.TryGetView(ctx.Slot, out var view) || view == null) return;

            _onFireSlot?.Invoke(ctx.Slot);

            Transform mount = _activeMuzzleOf != null ? _activeMuzzleOf(ctx.Slot) : null;
            if (mount == null) mount = WeaponMounts.FindMuzzle(view.transform);
            if (mount == null) return;

            string vfxName = ResolveVfxName(ctx.Slot);
            _vfx.Play(vfxName, mount, follow: true, EffectScale, owner: this);
            FlashCount++;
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

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _vfx.StopAll(this);
        }
    }
}
