using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik;
using System;
using LiteFramework.Core.Logging;
using LiteSim.Map;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim
{
    /// <summary>
    /// 原生 Animator 完成采样后应用产品骨骼约束，顺序固定：
    /// 武器摆放（右手随动 ↔ 胸腔肩托混合）→ 胸腔俯仰与枪口对齐 → 贴墙收枪 → 右手 / 左手两骨 IK 到武器锚点。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterAnimatorPosture : MonoBehaviour
    {
        private readonly WeaponWallPullback _wallPullback = new WeaponWallPullback();
        private readonly FootGroundIkDriver _footGroundIk = new FootGroundIkDriver();
        private float _footIkWeight;

        private SlotWeaponConstraints _constraints;
        private Func<float> _cameraPitchOf;
        private Func<Vector3?> _aimPointOf;
        private SlotWeaponPresenter _weapons;
        private Transform _chestBone;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _leftHand;
        private float _shoulderWeight;
        private float _leftAimGripWeight;
        private float _leftRunGripWeight;
        private float _rightIkWeight;
        private float _reloadActionWeight;
        private float _leftReloadActionWeight;
        private float _leftIkWeight;
        private float _lastDt;
        private bool _allowWallPullback;
        private float _weaponAimWeight = 1f;
        private bool _local;
        private bool _aiming;
        private bool _firing;
        private bool _reloading;

        internal bool Faulted { get; private set; }
        internal float WallPullbackWeight => _wallPullback.Weight;

        internal void Bind(SlotWeaponConstraints constraints, Func<float> cameraPitchOf,
            Func<Vector3?> aimPointOf, Animator animator = null, MapData map = null,
            SlotWeaponPresenter weapons = null)
        {
            Faulted = false;
            _constraints = constraints;
            _cameraPitchOf = cameraPitchOf;
            _aimPointOf = aimPointOf;
            _weapons = weapons;
            _wallPullback.SetMap(map);
            if (animator != null && animator.avatar != null && animator.isHuman)
            {
                _chestBone = animator.GetBoneTransform(HumanBodyBones.Chest);
                _rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                _leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                _footGroundIk.Bind(animator);
            }
            enabled = true;
        }

        internal void SetFacts(bool local, bool aiming, bool firing, bool reloading)
        {
            _local = local;
            _aiming = aiming;
            _firing = firing;
            _reloading = reloading;
        }

        /// <summary>每帧由槽位写入：肩托混合权重、双手 IK 权重、换弹动作权重、枪口对齐平滑权重与贴墙许可。</summary>
        internal void SetWeaponWeights(float shoulderWeight, float rightIkWeight, float leftIkWeight,
            bool allowWallPullback, float dt, float reloadActionWeight = 0f, float weaponAimWeight = 1f,
            float? leftAimGripWeight = null, float leftReloadActionWeight = 0f, float leftRunGripWeight = 0f)
        {
            _shoulderWeight = Mathf.Clamp01(shoulderWeight);
            _leftAimGripWeight = Mathf.Clamp01(leftAimGripWeight ?? shoulderWeight);
            _leftRunGripWeight = Mathf.Clamp01(leftRunGripWeight);
            _rightIkWeight = Mathf.Clamp01(rightIkWeight);
            _reloadActionWeight = Mathf.Clamp01(reloadActionWeight);
            _leftReloadActionWeight = Mathf.Clamp01(leftReloadActionWeight);
            _leftIkWeight = Mathf.Clamp01(leftIkWeight);
            _allowWallPullback = allowWallPullback;
            _weaponAimWeight = Mathf.Clamp01(weaponAimWeight);
            _lastDt = dt;
        }

        internal void SetFootIkWeight(float weight, float dt)
        {
            _footIkWeight = Mathf.Clamp01(weight);
            if (dt > 0f) _lastDt = dt;
        }

        internal void Unbind()
        {
            enabled = false;
            _constraints = default;
            _cameraPitchOf = null;
            _aimPointOf = null;
            _weapons = null;
            _wallPullback.SetMap(null);
            _footGroundIk.Unbind();
            _footIkWeight = 0f;
            _chestBone = null;
            _rightUpperArm = _rightLowerArm = _rightHand = null;
            _leftUpperArm = _leftLowerArm = _leftHand = null;
            _shoulderWeight = _leftAimGripWeight = _leftRunGripWeight = _rightIkWeight = _reloadActionWeight = _leftReloadActionWeight = _leftIkWeight = 0f;
            _lastDt = 0f;
            _allowWallPullback = false;
            _weaponAimWeight = 1f;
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
            // 先执行站立/低速脚部贴地 IK（骨盆自适应微沉 + 双腿求解），再做武器与上半身手部 IK，确保全身零延迟协同。
            _footGroundIk.Apply(transform, _footIkWeight, _lastDt);
            _constraints.Grip?.Update(_reloading);

            Transform weaponRoot = _weapons?.ActiveWeaponRoot;
            if (weaponRoot != null)
            {
                PlaceWeapon(weaponRoot);
                if (_weapons.ActiveMuzzle != null)
                    _constraints.WeaponAim?.SetActiveMuzzle(_weapons.ActiveMuzzle);
            }

            float pitchDeg = _local && _cameraPitchOf != null ? _cameraPitchOf() : 0f;
            if (_local)
            {
                if (_cameraPitchOf != null)
                    _constraints.Posture?.Update(_aiming || _firing, pitchDeg);
                if (_weaponAimWeight > 0.0001f && (_aiming || _firing) && _wallPullback.Weight < 0.65f
                    && _aimPointOf != null && _aimPointOf() is Vector3 point)
                    _constraints.WeaponAim?.Update(_aiming, _firing, point, _weaponAimWeight);
            }

            if (weaponRoot != null)
                _wallPullback.Apply(_chestBone, weaponRoot, _weapons.ActiveMuzzle, pitchDeg, _allowWallPullback, _lastDt);
            else
                _wallPullback.Reset();

            if (weaponRoot == null) return;
            SolveRightHand();
            SolveLeftHand();
        }

        /// <summary>
        /// 武器摆放：随动画模式（使武器 Grip_RightHand 精确重合到右手腕骨，换枪/待机零分离）与
        /// 肩托模式（枪托对齐胸腔枢轴肩窝）按权重混合，再叠加后坐基准。
        /// </summary>
        private void PlaceWeapon(Transform weaponRoot)
        {
            Transform socket = _weapons.Socket;
            Transform pivot = _weapons.Pivot;
            Transform gripR = _weapons.ActiveRightGrip;

            Vector3 pos;
            Quaternion rot;
            if (_rightHand != null && gripR != null)
            {
                Quaternion gripRInWeaponRot = Quaternion.Inverse(weaponRoot.rotation) * gripR.rotation;
                Vector3 gripRInWeaponPos = weaponRoot.InverseTransformPoint(gripR.position);
                rot = _rightHand.rotation * Quaternion.Inverse(gripRInWeaponRot);
                pos = _rightHand.position - rot * Vector3.Scale(gripRInWeaponPos, weaponRoot.lossyScale);
            }
            else if (socket != null)
            {
                pos = socket.position;
                rot = socket.rotation;
            }
            else
            {
                Transform parent = weaponRoot.parent;
                pos = parent != null ? parent.position : weaponRoot.position;
                rot = parent != null ? parent.rotation : weaponRoot.rotation;
            }

            if (pivot != null && (_shoulderWeight > 0.0001f || (_rightHand == null && socket == null)))
            {
                float w = (_rightHand == null && socket == null) ? 1f : _shoulderWeight;
                Vector3 shoulderPos = pivot.TransformPoint(_weapons.ShoulderedLocalPosition);
                pos = Vector3.Lerp(pos, shoulderPos, w);
                rot = Quaternion.Slerp(rot, pivot.rotation, w);
            }

            pos += rot * _weapons.BaseLocalPosition;
            rot *= _weapons.BaseLocalRotation;
            weaponRoot.SetPositionAndRotation(pos, rot);
        }

        private void SolveRightHand()
        {
            Transform grip = _weapons.ActiveRightGrip;
            Transform action = _weapons.ActiveReloadActionGrip;
            Transform hint = _weapons.ActiveRightElbowHint;
            if (_reloadActionWeight > 0.0001f && action != null)
            {
                if (grip != null)
                {
                    Vector3 targetPos = Vector3.Lerp(grip.position, action.position, _reloadActionWeight);
                    Quaternion targetRot = Quaternion.Slerp(grip.rotation, action.rotation, _reloadActionWeight);
                    SolveHandPose(_rightUpperArm, _rightLowerArm, _rightHand, targetPos, targetRot, hint, _rightIkWeight);
                    return;
                }
                SolveHand(_rightUpperArm, _rightLowerArm, _rightHand, action, hint, _reloadActionWeight);
                return;
            }
            SolveHand(_rightUpperArm, _rightLowerArm, _rightHand, grip, hint, _rightIkWeight);
        }

        private void SolveLeftHand()
        {
            Transform aimGrip = _weapons.ActiveLeftGrip;
            Transform idleGrip = _weapons.ActiveLeftIdleGrip;
            Transform runGrip = _weapons.ActiveLeftRunGrip;
            Transform action = _weapons.ActiveReloadActionGrip;
            Transform hint = _weapons.ActiveLeftElbowHint;
            if (_leftReloadActionWeight > 0.0001f && action != null)
            {
                SolveHand(_leftUpperArm, _leftLowerArm, _leftHand, action, hint, _leftReloadActionWeight);
                return;
            }
            Transform primary = aimGrip != null ? aimGrip : (idleGrip != null ? idleGrip : runGrip);
            if (primary == null) return;

            Vector3 targetPos = primary.position;
            Quaternion targetRot = primary.rotation;
            if (aimGrip != null && idleGrip != null)
            {
                targetPos = Vector3.Lerp(idleGrip.position, aimGrip.position, _leftAimGripWeight);
                targetRot = Quaternion.Slerp(idleGrip.rotation, aimGrip.rotation, _leftAimGripWeight);
            }
            if (runGrip != null && _leftRunGripWeight > 0.0001f)
            {
                targetPos = Vector3.Lerp(targetPos, runGrip.position, _leftRunGripWeight);
                targetRot = Quaternion.Slerp(targetRot, runGrip.rotation, _leftRunGripWeight);
            }
            SolveHandPose(_leftUpperArm, _leftLowerArm, _leftHand, targetPos, targetRot, hint, _leftIkWeight);
        }

        private static void SolveHand(Transform upper, Transform lower, Transform hand,
            Transform anchor, Transform hint, float weight)
        {
            if (anchor == null) return;
            SolveHandPose(upper, lower, hand, anchor.position, anchor.rotation, hint, weight);
        }

        private static void SolveHandPose(Transform upper, Transform lower, Transform hand,
            Vector3 targetPos, Quaternion targetRot, Transform hint, float weight)
        {
            if (weight <= 0.0001f || upper == null || lower == null || hand == null) return;
            Vector3? hintPos = hint != null ? (Vector3?)hint.position : null;
            TwoBoneIkSolver.Solve(upper, lower, hand, targetPos, targetRot, hintPos, weight);
        }
    }
}
