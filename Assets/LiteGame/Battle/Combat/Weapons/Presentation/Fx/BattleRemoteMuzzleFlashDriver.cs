using LiteGame.Battle.Combat.Feedback.Logic;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using UnityEngine;
using LiteGame.HotFramework.Vfx;

namespace LiteGame.Battle.Combat.Weapons.Presentation.Fx
{
    /// <summary>
    /// 远端开火火光驱动（帧事件之外的公共事件面消费者）：动态查询远端开火者当前激活武器的 <c>Muzzle</c>
    /// 按武器表播放火光，并触发该槽位武器的开火程序化微动。
    /// </summary>
    public sealed class BattleRemoteMuzzleFlashDriver : IDisposable
    {
        private readonly BattleEntityView _view;
        private readonly PublicCombatFeed _feed;
        private readonly IVfxService _vfx;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly Func<int, Transform> _activeMuzzleOf;
        private readonly Action<int> _onFireSlot;
        private bool _disposed;

        public BattleRemoteMuzzleFlashDriver(BattleEntityView view, PublicCombatFeed feed, IVfxService vfx,
            WeaponPresentationCatalog weaponPresentation = null,
            Func<int, Transform> activeMuzzleOf = null,
            Action<int> onFireSlot = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _feed = feed;
            _vfx = vfx;
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
            _activeMuzzleOf = activeMuzzleOf;
            _onFireSlot = onFireSlot;
        }

        /// <summary>已播出远端火光的次数（诊断面——"别人开了几枪就该闪几下"）。</summary>
        public int RemoteFlashCount { get; private set; }

        public void Tick()
        {
            if (_disposed || _feed == null || _vfx == null) return;

            while (_feed.FireCount > 0)
            {
                if (!_feed.TryDequeueFire(out PublicCombatFeed.FireEntry e)) break;
                if (e.Shooter == 0L || e.Shooter == _view.LocalEntityId) continue;
                if (!_view.TryGetSlot(e.Shooter, out int slot)) continue;
                _onFireSlot?.Invoke(slot);
                Transform mount = ResolveMount(slot);
                if (mount == null) continue;

                string vfxName = ResolveVfxName(slot);
                _vfx.Play(vfxName, mount, follow: true, BattleMuzzleFlashDriver.EffectScale, owner: this);
                RemoteFlashCount++;
            }
        }

        private Transform ResolveMount(int slot)
        {
            Transform active = _activeMuzzleOf != null ? _activeMuzzleOf(slot) : null;
            if (active != null) return active;
            if (!_view.TryGetView(slot, out GameObject view) || view == null) return null;
            return WeaponMounts.FindMuzzle(view.transform);
        }

        private string ResolveVfxName(int slot)
        {
            if (_view.TryGetWeaponDefId(slot, out int defId)
                && _weaponPresentation.TryGet(defId, out WeaponVisualSpec spec)
                && !string.IsNullOrEmpty(spec.VfxName))
            {
                return spec.VfxName;
            }
            return BattleMuzzleFlashDriver.EffectName;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _vfx?.StopAll(this);
        }
    }
}
