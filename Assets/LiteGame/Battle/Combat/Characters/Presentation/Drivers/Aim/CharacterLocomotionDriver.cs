using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using System.Collections.Generic;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteSim.Combat.Events;
using LiteSim.Map;
using LiteSim.Pipeline;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim
{
    /// <summary>把视图运动与权威战斗事实写入原生 Animator；通过事件总线订阅开火信号触发武器微动。</summary>
    public sealed class CharacterLocomotionDriver : IPresentationComponent, IModuleStats
    {
        public PresentationPhase Phase => PresentationPhase.EntityMotion;
        public int Order => 0;

        public void Attach(IEventBus events, SubscriptionBag subscriptions)
        {
            if (events != null && !events.IsDisposed && subscriptions != null)
                events.SubscribeSignal<HitFeedbackContext>(subscriptions, OnHitFeedback);
        }

        private void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (!_disposed && ctx.Kind == FrameEventKind.Fire && ctx.Slot >= 0)
                NotifyFire(ctx.Slot);
        }
        private readonly BattleEntityView _view;
        private readonly float _aimMoveSpeed;
        private readonly CharacterAnimationSlot[] _slots = new CharacterAnimationSlot[SimConstants.MaxEntities];
        private readonly Func<float> _cameraPitchOf;
        private readonly Func<Vector3?> _aimPointOf;
        private readonly WeaponGripCatalog _gripCatalog;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly IReadOnlyDictionary<int, GameObject> _weaponPrefabs;
        private readonly IReadOnlyDictionary<string, RuntimeAnimatorController> _archetypeControllers;
        private readonly MapData _map;
        private bool _warnedMissingGripCatalog;
        private bool _disposed;

        public CharacterLocomotionDriver(BattleEntityView view, float aimMoveSpeed, Func<float> cameraPitchOf = null,
            Func<Vector3?> aimPointOf = null, WeaponGripCatalog gripCatalog = null,
            WeaponPresentationCatalog weaponPresentation = null,
            IReadOnlyDictionary<int, GameObject> weaponPrefabs = null,
            IReadOnlyDictionary<string, RuntimeAnimatorController> archetypeControllers = null,
            MapData map = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            if (float.IsNaN(aimMoveSpeed) || float.IsInfinity(aimMoveSpeed) || aimMoveSpeed <= 0f)
                throw new ArgumentOutOfRangeException(nameof(aimMoveSpeed));
            _aimMoveSpeed = aimMoveSpeed;
            _cameraPitchOf = cameraPitchOf;
            _aimPointOf = aimPointOf;
            _gripCatalog = gripCatalog;
            _weaponPresentation = weaponPresentation;
            _weaponPrefabs = weaponPrefabs;
            _archetypeControllers = archetypeControllers;
            _map = map;
        }

        public int AnimatedViews
        {
            get
            {
                int count = 0;
                foreach (CharacterAnimationSlot slot in _slots)
                    if (slot != null && slot.IsAnimated) count++;
                return count;
            }
        }

        /// <summary>获取指定实体槽位当前激活武器的枪口挂点（供火光/激光同源消费）。</summary>
        public bool TryGetActiveMuzzle(int slotIndex, out Transform muzzle)
        {
            muzzle = null;
            if (slotIndex < 0 || slotIndex >= _slots.Length) return false;
            CharacterAnimationSlot slot = _slots[slotIndex];
            muzzle = slot?.ActiveMuzzle;
            return muzzle != null;
        }

        /// <summary>通知指定实体槽位触发一次开火程序化微动（后坐弹簧 + 枪栓/护木往复）。</summary>
        public void NotifyFire(int slotIndex)
        {
            if (_disposed || slotIndex < 0 || slotIndex >= _slots.Length) return;
            _slots[slotIndex]?.OnFire();
        }

        /// <summary>BattleEntityView 落位后调用；原生 Animator 随 Unity 帧循环采样，姿态约束在 LateUpdate 落地。</summary>
        public void Tick(float realDelta)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CharacterLocomotionDriver));
            float dt = Mathf.Max(0f, realDelta);
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_view.TryGetView(i, out GameObject go) || !go.activeInHierarchy)
                {
                    ReleaseSlot(i);
                    continue;
                }
                if (_slots[i] != null && (_slots[i].View != go || _slots[i].NeedsRebind)) ReleaseSlot(i);
                CharacterAnimationSlot slot = _slots[i];
                if (slot == null)
                {
                    slot = new CharacterAnimationSlot(go, i, _gripCatalog, _cameraPitchOf,
                        _aimPointOf, _aimMoveSpeed, ref _warnedMissingGripCatalog,
                        _weaponPresentation, _weaponPrefabs, _archetypeControllers, _map);
                    _slots[i] = slot;
                }
                bool local = _view.IsLocalSlot(i);
                _view.TryGetReloadSeconds(i, out float reloadSeconds);
                _view.TryGetSwitchSeconds(i, out float switchSeconds);
                int weaponDefId = _view.TryGetWeaponDefId(i, out int defId) ? defId : -1;
                slot.Apply(dt, _view.HasSnapshotSource && !local, local,
                    _view.IsAiming(i), _view.IsFireStance(i), _view.IsReloading(i), _view.IsDead(i),
                    reloadSeconds, weaponDefId, _view.IsSwitchingWeapon(i), switchSeconds,
                    _view.IsGrounded(i), _view.IsClimbing(i), _view.VerticalSpeed(i), _view.MeleeActionId(i));
            }
        }

        private void ReleaseSlot(int index)
        {
            CharacterAnimationSlot slot = _slots[index];
            _slots[index] = null;
            slot?.Dispose();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Exception failure = null;
            for (int i = 0; i < _slots.Length; i++)
            {
                try { ReleaseSlot(i); }
                catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
            }
            if (failure != null) throw failure;
        }

        string IModuleStats.StatsName => "Animation";

        void IModuleStats.Snapshot(Dictionary<string, string> into)
        {
            into.Clear();
            into["views"] = AnimatedViews.ToString();
        }
    }
}
