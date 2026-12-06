using UnityEngine;

namespace LiteGame.Business.Lobby.Loadout.Presentation
{
    /// <summary>
    /// 大厅 / 背包 3D 展示角色的后置姿态修正（LateUpdate 执行，位于 Animator 评估之后）：
    /// 1) 使武器 <c>Grip_RightHand</c> 精确重合右手腕骨，消除换枪错位；
    /// 2) 对左臂执行零 GC 解析两骨 IK 贴合护木锚点（优先 <c>Grip_LeftHand_Idle</c>，回落 <c>Grip_LeftHand</c>）。
    /// </summary>
    internal sealed class LobbyStageIkBehaviour : MonoBehaviour
    {
        private const float MinBoneLength = 1e-4f;
        private const float MaxExtensionRatio = 0.999f;
        private const float WeightBlendSpeed = 10f;

        private Transform _rightHand;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _leftHand;

        private Transform _weaponRoot;
        private Transform _rightGrip;
        private Transform _leftGrip;
        private Transform _leftElbowHint;
        private float _targetLeftIkWeight = 1f;
        private float _currentLeftIkWeight;

        public void Initialize(Animator animator)
        {
            if (animator == null || !animator.isHuman) return;
            _rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            _leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        }

        public void BindWeapon(Transform weaponRoot, Transform rightGrip, Transform leftGrip, Transform leftElbowHint)
        {
            _weaponRoot = weaponRoot;
            _rightGrip = rightGrip;
            _leftGrip = leftGrip;
            _leftElbowHint = leftElbowHint;
            _currentLeftIkWeight = leftGrip != null ? _targetLeftIkWeight : 0f;
        }

        public void ClearWeapon()
        {
            _weaponRoot = null;
            _rightGrip = null;
            _leftGrip = null;
            _leftElbowHint = null;
            _currentLeftIkWeight = 0f;
        }

        public void SetLeftIkWeight(float weight) => _targetLeftIkWeight = Mathf.Clamp01(weight);

        private void LateUpdate()
        {
            if (_weaponRoot == null) return;

            if (_rightHand != null && _rightGrip != null)
            {
                Quaternion gripInWeaponRot = Quaternion.Inverse(_weaponRoot.rotation) * _rightGrip.rotation;
                Vector3 gripInWeaponPos = _weaponRoot.InverseTransformPoint(_rightGrip.position);
                Quaternion rot = _rightHand.rotation * Quaternion.Inverse(gripInWeaponRot);
                Vector3 pos = _rightHand.position - rot * Vector3.Scale(gripInWeaponPos, _weaponRoot.lossyScale);
                _weaponRoot.SetPositionAndRotation(pos, rot);
            }

            float want = _leftGrip != null ? _targetLeftIkWeight : 0f;
            _currentLeftIkWeight = Mathf.MoveTowards(_currentLeftIkWeight, want, Time.unscaledDeltaTime * WeightBlendSpeed);
            if (_leftGrip != null && _currentLeftIkWeight > 0.0001f)
            {
                Vector3? hintPos = _leftElbowHint != null ? _leftElbowHint.position : (Vector3?)null;
                SolveTwoBone(_leftUpperArm, _leftLowerArm, _leftHand, _leftGrip.position, _leftGrip.rotation, hintPos, _currentLeftIkWeight);
            }
        }

        private static void SolveTwoBone(Transform root, Transform mid, Transform tip,
            Vector3 targetPosition, Quaternion targetRotation, Vector3? hintPosition, float weight)
        {
            if (root == null || mid == null || tip == null || weight <= 0.0001f) return;
            float w = Mathf.Clamp01(weight);

            Vector3 aPos = root.position;
            Vector3 bPos = mid.position;
            Vector3 cPos = tip.position;

            Vector3 ab = bPos - aPos;
            Vector3 bc = cPos - bPos;
            float lenA = ab.magnitude;
            float lenB = bc.magnitude;
            if (lenA < MinBoneLength || lenB < MinBoneLength) return;

            Vector3 goalPos = Vector3.Lerp(cPos, targetPosition, w);
            Quaternion goalRot = Quaternion.Slerp(tip.rotation, targetRotation, w);

            Vector3 ac = cPos - aPos;
            Vector3 at = goalPos - aPos;
            if (ac.magnitude < MinBoneLength || at.magnitude < MinBoneLength) return;

            float minReach = Mathf.Abs(lenA - lenB) + 0.001f;
            float maxReach = (lenA + lenB) * MaxExtensionRatio;
            float clampedDist = Mathf.Clamp(at.magnitude, minReach, maxReach);

            float oldAngle = AngleBetween(aPos - bPos, cPos - bPos);
            float cosNew = Mathf.Clamp((lenA * lenA + lenB * lenB - clampedDist * clampedDist) / (2f * lenA * lenB), -1f, 1f);
            float newAngle = Mathf.Acos(cosNew);

            Vector3 bendAxis = Vector3.Cross(ab, bc);
            if (bendAxis.sqrMagnitude < 1e-6f)
            {
                Vector3 hintDir = hintPosition.HasValue ? (hintPosition.Value - aPos) : -root.right;
                bendAxis = Vector3.Cross(at, hintDir);
                if (bendAxis.sqrMagnitude < 1e-6f) bendAxis = Vector3.up;
            }
            bendAxis.Normalize();

            float deltaBendDeg = (oldAngle - newAngle) * Mathf.Rad2Deg;
            if (Mathf.Abs(deltaBendDeg) > 0.001f)
                mid.rotation = Quaternion.AngleAxis(deltaBendDeg, bendAxis) * mid.rotation;

            Vector3 curAC = tip.position - root.position;
            if (curAC.sqrMagnitude > 1e-8f)
            {
                Quaternion aimRot = Quaternion.FromToRotation(curAC.normalized, at.normalized);
                root.rotation = aimRot * root.rotation;
            }

            if (hintPosition.HasValue)
            {
                Vector3 axis = (tip.position - root.position).normalized;
                Vector3 curPole = Vector3.ProjectOnPlane(mid.position - root.position, axis);
                Vector3 wantPole = Vector3.ProjectOnPlane(hintPosition.Value - root.position, axis);
                if (curPole.sqrMagnitude > 1e-6f && wantPole.sqrMagnitude > 1e-6f)
                {
                    float twistDeg = Vector3.SignedAngle(curPole, wantPole, axis);
                    root.rotation = Quaternion.AngleAxis(twistDeg, axis) * root.rotation;
                }
            }

            tip.rotation = goalRot;
        }

        private static float AngleBetween(Vector3 u, Vector3 v)
        {
            float denom = u.magnitude * v.magnitude;
            if (denom < 1e-8f) return 0f;
            return Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, v) / denom, -1f, 1f));
        }
    }
}
