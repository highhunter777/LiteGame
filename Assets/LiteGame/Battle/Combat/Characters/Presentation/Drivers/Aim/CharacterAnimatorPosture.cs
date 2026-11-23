using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip;
using System;
using LiteFramework.Core.Logging;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim
{
    /// <summary>原生 Animator 完成采样后，按握持、俯仰、枪口顺序应用产品骨骼约束。</summary>
    [DisallowMultipleComponent]
    public sealed class CharacterAnimatorPosture : MonoBehaviour
    {
        private SlotWeaponConstraints _constraints;
        private Func<float> _cameraPitchOf;
        private Func<Vector3?> _aimPointOf;
        private bool _local;
        private bool _aiming;
        private bool _firing;
        private bool _reloading;

        internal bool Faulted { get; private set; }

        internal void Bind(SlotWeaponConstraints constraints, Func<float> cameraPitchOf,
            Func<Vector3?> aimPointOf)
        {
            Faulted = false;
            _constraints = constraints;
            _cameraPitchOf = cameraPitchOf;
            _aimPointOf = aimPointOf;
            enabled = true;
        }

        internal void SetFacts(bool local, bool aiming, bool firing, bool reloading)
        {
            _local = local;
            _aiming = aiming;
            _firing = firing;
            _reloading = reloading;
        }

        internal void Unbind()
        {
            enabled = false;
            _constraints = default;
            _cameraPitchOf = null;
            _aimPointOf = null;
            _local = _aiming = _firing = _reloading = false;
        }

        private void OnDisable() => Unbind();

        private void LateUpdate()
        {
            try { Apply(); }
            catch (Exception failure)
            {
                Faulted = true;
                Unbind();
                Log.Error(failure, nameof(CharacterAnimatorPosture));
            }
        }

        private void Apply()
        {
            _constraints.Grip?.Update(_reloading);
            if (!_local) return;
            if (_cameraPitchOf != null)
                _constraints.Posture?.Update(_aiming || _firing, _cameraPitchOf());
            if ((_aiming || _firing) && _aimPointOf != null && _aimPointOf() is Vector3 point)
                _constraints.WeaponAim?.Update(_aiming, _firing, point);
        }
    }
}
