using LiteGame.Battle.Combat.Characters.Presentation.Combat.Blend;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using System;
using LiteFramework.Core.Logging;
using LiteSim.Simulation;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim
{
    /// <summary>单视图的参数写入、运动测量与姿态绑定；状态迁移由原生 Controller 持有。</summary>
    internal sealed class CharacterAnimationSlot : IDisposable
    {
        private static readonly int SpeedId = Animator.StringToHash(NativeAnimatorContract.Speed);
        private static readonly int MoveAngleId = Animator.StringToHash(NativeAnimatorContract.MoveAngle);
        private static readonly int MovingId = Animator.StringToHash(NativeAnimatorContract.IsMoving);
        private static readonly int CombatId = Animator.StringToHash(NativeAnimatorContract.CombatStance);
        private static readonly int DeadId = Animator.StringToHash(NativeAnimatorContract.IsDead);
        private static readonly int ReloadId = Animator.StringToHash(NativeAnimatorContract.IsReloading);
        private static readonly int LocomotionRateId = Animator.StringToHash(NativeAnimatorContract.LocomotionRate);
        private static readonly int AimRateId = Animator.StringToHash(NativeAnimatorContract.AimRate);
        private static readonly int ReloadRateId = Animator.StringToHash(NativeAnimatorContract.ReloadRate);
        private readonly Animator _animator;
        private readonly CharacterAnimatorPosture _posture;
        private readonly float _walkSeconds;
        private readonly float _runSeconds;
        private readonly float _reloadSeconds;
        private readonly float _aimMoveSpeed;
        private readonly int _reloadLayer;
        private bool _disposed;

        internal GameObject View { get; }
        internal CharacterMotionTracker Motion { get; } = new CharacterMotionTracker();
        internal bool IsAnimated => _animator != null;
        internal bool NeedsRebind => _animator != null && (_posture == null || (!_posture.enabled && !_posture.Faulted));

        internal CharacterAnimationSlot(GameObject view, int index, WeaponGripCatalog catalog,
            Func<float> cameraPitchOf, Func<Vector3?> aimPointOf, float aimMoveSpeed,
            ref bool warnedMissingCatalog)
        {
            View = view;
            _aimMoveSpeed = aimMoveSpeed;
            Motion.Remember(view.transform.position);
            Animator animator = view.GetComponent<Animator>();
            if (animator == null) return;
            if (!Validate(animator, out string failure))
            {
                Log.Warning($"slot {index} 原生动画降级：view「{view.name}」{failure}", LogTag.Anim);
                return;
            }
            _animator = animator;
            _walkSeconds = ClipSeconds(animator, NativeAnimatorContract.WalkClip);
            _runSeconds = ClipSeconds(animator, NativeAnimatorContract.RunClip);
            _reloadSeconds = ClipSeconds(animator, NativeAnimatorContract.ReloadClip);
            _reloadLayer = animator.GetLayerIndex(NativeAnimatorContract.ReloadLayer);
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ResetAnimator();
            SlotWeaponConstraints constraints = SlotWeaponConstraints.Create(
                animator, catalog, index, view, ref warnedMissingCatalog);
            _posture = animator.GetComponent<CharacterAnimatorPosture>()
                ?? animator.gameObject.AddComponent<CharacterAnimatorPosture>();
            _posture.Bind(constraints, cameraPitchOf, aimPointOf);
        }

        internal void Apply(float dt, bool snapshotDriven, bool local, bool aiming,
            bool firing, bool reloading, bool dead, float reloadTargetSeconds)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CharacterAnimationSlot));
            Vector3 position = View.transform.position;
            Motion.TryMeasure(position, View.transform.rotation, dt, snapshotDriven,
                out float speed, out bool moving, out float angle);
            Motion.Remember(position);
            if (_animator == null) return;
            _animator.SetFloat(SpeedId, speed);
            _animator.SetFloat(MoveAngleId, angle);
            _animator.SetBool(MovingId, moving);
            _animator.SetBool(CombatId, !dead && (aiming || firing));
            _animator.SetBool(DeadId, dead);
            _animator.SetBool(ReloadId, !dead && reloading);
            _animator.SetFloat(LocomotionRateId,
                LocomotionBlendMath.LocomotionRate(speed, _walkSeconds, _runSeconds));
            _animator.SetFloat(AimRateId, Mathf.Clamp(speed / _aimMoveSpeed,
                LocomotionBlendMath.AimStepRateMin, LocomotionBlendMath.AimStepRateMax));
            _animator.SetFloat(ReloadRateId, reloadTargetSeconds > 0f
                ? Mathf.Clamp(_reloadSeconds / reloadTargetSeconds,
                    NativeAnimatorContract.ReloadRateMin, NativeAnimatorContract.ReloadRateMax) : 1f);
            // 换弹层权重：只在换弹期拉起。层常开会把上半身洗成绑定姿势（空状态无 motion）。
            _animator.SetLayerWeight(_reloadLayer, !dead && reloading ? 1f : 0f);
            _posture.SetFacts(local, !dead && aiming, !dead && firing, !dead && reloading);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (_posture != null) _posture.Unbind();
            }
            finally
            {
                if (_animator != null) ResetAnimator();
            }
        }

        private void ResetAnimator()
        {
            _animator.Rebind();
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Bool:
                        _animator.SetBool(parameter.nameHash, parameter.defaultBool);
                        break;
                    case AnimatorControllerParameterType.Float:
                        _animator.SetFloat(parameter.nameHash, parameter.defaultFloat);
                        break;
                    case AnimatorControllerParameterType.Int:
                        _animator.SetInteger(parameter.nameHash, parameter.defaultInt);
                        break;
                    case AnimatorControllerParameterType.Trigger:
                        _animator.ResetTrigger(parameter.nameHash);
                        break;
                }
            }
            _animator.SetFloat(LocomotionRateId, 1f);
            _animator.SetFloat(AimRateId, 1f);
            _animator.SetFloat(ReloadRateId, 1f);
            int body = _animator.GetLayerIndex(NativeAnimatorContract.BaseLayer);
            int upper = _animator.GetLayerIndex(NativeAnimatorContract.ReloadLayer);
            _animator.SetLayerWeight(body, 1f);
            _animator.SetLayerWeight(upper, 0f);   // 换弹层平时关闭（空状态无 motion，开权重会洗掉上半身姿势）
            if (!_animator.isActiveAndEnabled) return;
            _animator.Play(NativeAnimatorContract.BaseLayer + "." + NativeAnimatorContract.LocomotionState, body, 0f);
            _animator.Play(NativeAnimatorContract.ReloadLayer + "." + NativeAnimatorContract.EmptyState, upper, 0f);
            _animator.Update(0f);
        }

        private static bool Validate(Animator animator, out string failure)
        {
            if (animator.runtimeAnimatorController == null)
            {
                failure = "缺 Controller";
                return false;
            }
            if (animator.GetLayerIndex(NativeAnimatorContract.BaseLayer) < 0
                || animator.GetLayerIndex(NativeAnimatorContract.ReloadLayer) < 0)
            {
                failure = "Controller 缺产品层";
                return false;
            }
            AnimatorControllerParameter[] parameters = animator.parameters;
            if (!Has(parameters, SpeedId, AnimatorControllerParameterType.Float)
                || !Has(parameters, MoveAngleId, AnimatorControllerParameterType.Float)
                || !Has(parameters, MovingId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, CombatId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, DeadId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, ReloadId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, LocomotionRateId, AnimatorControllerParameterType.Float)
                || !Has(parameters, AimRateId, AnimatorControllerParameterType.Float)
                || !Has(parameters, ReloadRateId, AnimatorControllerParameterType.Float))
            {
                failure = "Controller 参数契约不完整";
                return false;
            }
            if (ClipSeconds(animator, NativeAnimatorContract.WalkClip) <= 0f
                || ClipSeconds(animator, NativeAnimatorContract.RunClip) <= 0f
                || ClipSeconds(animator, NativeAnimatorContract.ReloadClip) <= 0f)
            {
                failure = "Controller 缺 Walk/Run/Reload 片段";
                return false;
            }
            failure = null;
            return true;
        }

        private static bool Has(AnimatorControllerParameter[] parameters, int id,
            AnimatorControllerParameterType type)
        {
            foreach (AnimatorControllerParameter parameter in parameters)
                if (parameter.nameHash == id && parameter.type == type) return true;
            return false;
        }

        private static float ClipSeconds(Animator animator, string name)
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name == name) return clip.length;
            return 0f;
        }
    }
}
