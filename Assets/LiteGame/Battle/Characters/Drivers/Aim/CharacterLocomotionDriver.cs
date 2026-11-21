using System;
using System.Collections.Generic;
using LiteFramework.Core.Diagnostics;
using LiteGame.Battle.View.Entities;
using LiteSim.Simulation;
using UnityEngine;

namespace LiteGame.Battle.Characters.Drivers.Aim
{
    /// <summary>把视图运动与权威战斗事实写入原生 Animator；槽位随视图建立和释放。</summary>
    public sealed class CharacterLocomotionDriver : IDisposable, IModuleStats
    {
        private readonly BattleEntityView _view;
        private readonly float _aimMoveSpeed;
        private readonly CharacterAnimationSlot[] _slots = new CharacterAnimationSlot[SimConfig.MaxEntities];
        private readonly Func<float> _cameraPitchOf;
        private readonly Func<Vector3?> _aimPointOf;
        private readonly WeaponGripCatalog _gripCatalog;
        private bool _warnedMissingGripCatalog;
        private bool _disposed;

        public CharacterLocomotionDriver(BattleEntityView view, float aimMoveSpeed, Func<float> cameraPitchOf = null,
            Func<Vector3?> aimPointOf = null, WeaponGripCatalog gripCatalog = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            if (float.IsNaN(aimMoveSpeed) || float.IsInfinity(aimMoveSpeed) || aimMoveSpeed <= 0f)
                throw new ArgumentOutOfRangeException(nameof(aimMoveSpeed));
            _aimMoveSpeed = aimMoveSpeed;
            _cameraPitchOf = cameraPitchOf;
            _aimPointOf = aimPointOf;
            _gripCatalog = gripCatalog;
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
                        _aimPointOf, _aimMoveSpeed, ref _warnedMissingGripCatalog);
                    _slots[i] = slot;
                }
                bool local = _view.IsLocalSlot(i);
                _view.TryGetReloadSeconds(i, out float reloadSeconds);
                slot.Apply(dt, _view.HasSnapshotSource && !local, local,
                    _view.IsAiming(i), _view.IsFireStance(i), _view.IsReloading(i), _view.IsDead(i), reloadSeconds);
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
