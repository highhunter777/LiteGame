using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik
{
    /// <summary>
    /// 零 GC 脚部贴地两骨 IK 驱动（在 <c>CharacterAnimatorPosture.LateUpdate</c> 武器与手部 IK 之前执行）：
    /// 站立/低速贴地时通过射线采样地面（无碰撞体时回落角色根节点底面高度），自适应微沉骨盆并复用
    /// <see cref="TwoBoneIkSolver"/> 将双脚稳固贴合地面，彻底消除手枪 Idle 等姿态下的脚部浮空。
    /// </summary>
    internal sealed class FootGroundIkDriver
    {
        private const float RayStartUp = 0.45f;
        private const float RayLength = 0.90f;
        private const float MaxPelvisDrop = 0.25f;
        private const float MaxFootLift = 0.30f;
        private const float PelvisSmoothSpeed = 14f;
        private const float DefaultAnkleHeight = 0.085f;
        private const float MinGroundNormalY = 0.65f;

        private Transform _hips;
        private Transform _leftThigh, _leftCalf, _leftFoot;
        private Transform _rightThigh, _rightCalf, _rightFoot;
        private float _leftAnkleHeight = DefaultAnkleHeight;
        private float _rightAnkleHeight = DefaultAnkleHeight;
        private float _smoothedPelvisOffset;
        private bool _bound;

        private readonly RaycastHit[] _hitBuffer = new RaycastHit[4];

        public void Bind(Animator animator)
        {
            Unbind();
            if (animator == null || !animator.isHuman) return;

            _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            _leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _leftCalf = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _rightCalf = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            _rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            _leftAnkleHeight = animator.leftFeetBottomHeight > 0.01f ? animator.leftFeetBottomHeight : DefaultAnkleHeight;
            _rightAnkleHeight = animator.rightFeetBottomHeight > 0.01f ? animator.rightFeetBottomHeight : DefaultAnkleHeight;
            _bound = _hips != null && _leftThigh != null && _leftCalf != null && _leftFoot != null
                  && _rightThigh != null && _rightCalf != null && _rightFoot != null;
        }

        public void Unbind()
        {
            _bound = false;
            _hips = null;
            _leftThigh = _leftCalf = _leftFoot = null;
            _rightThigh = _rightCalf = _rightFoot = null;
            _smoothedPelvisOffset = 0f;
        }

        public void Apply(Transform characterRoot, float weight, float dt)
        {
            if (!_bound || characterRoot == null || weight <= 0.0001f)
            {
                _smoothedPelvisOffset = Mathf.MoveTowards(_smoothedPelvisOffset, 0f,
                    (dt > 0f ? dt : Time.deltaTime) * PelvisSmoothSpeed * 0.25f);
                return;
            }

            float w = Mathf.Clamp01(weight);
            float baseGroundY = characterRoot.position.y;
            Vector3 forward = characterRoot.forward;

            // 1. 采样左右脚目标贴地高度与地面法线
            Vector3 leftAnimPos = _leftFoot.position;
            Vector3 rightAnimPos = _rightFoot.position;
            Quaternion leftAnimRot = _leftFoot.rotation;
            Quaternion rightAnimRot = _rightFoot.rotation;

            SampleGround(characterRoot, leftAnimPos, baseGroundY, _leftAnkleHeight,
                out float leftTargetY, out Vector3 leftNormal);
            SampleGround(characterRoot, rightAnimPos, baseGroundY, _rightAnkleHeight,
                out float rightTargetY, out Vector3 rightNormal);

            float leftDeltaY = Mathf.Clamp(leftTargetY - leftAnimPos.y, -MaxPelvisDrop, MaxFootLift);
            float rightDeltaY = Mathf.Clamp(rightTargetY - rightAnimPos.y, -MaxPelvisDrop, MaxFootLift);

            // 2. 若任意脚需要下探（动画浮空或下坡），骨盆自适应微沉以保证腿部可自然伸达地面
            float desiredPelvisOffset = Mathf.Min(0f, Mathf.Min(leftDeltaY, rightDeltaY)) * w;
            float safeDt = dt > 0f ? dt : Time.deltaTime;
            _smoothedPelvisOffset = Mathf.Lerp(_smoothedPelvisOffset, desiredPelvisOffset,
                1f - Mathf.Exp(-PelvisSmoothSpeed * safeDt));

            if (Mathf.Abs(_smoothedPelvisOffset) > 0.0001f)
                _hips.position += Vector3.up * _smoothedPelvisOffset;

            // 3. 求解双腿两骨 IK（膝盖 Hint 放在小腿正前方，防膝盖反折）
            Vector3 leftTargetPos = new Vector3(leftAnimPos.x, leftTargetY, leftAnimPos.z);
            Vector3 rightTargetPos = new Vector3(rightAnimPos.x, rightTargetY, rightAnimPos.z);

            Quaternion leftTargetRot = AlignFootRotation(leftAnimRot, leftNormal);
            Quaternion rightTargetRot = AlignFootRotation(rightAnimRot, rightNormal);

            Vector3 leftKneeHint = _leftCalf.position + forward * 0.5f;
            Vector3 rightKneeHint = _rightCalf.position + forward * 0.5f;

            TwoBoneIkSolver.Solve(_leftThigh, _leftCalf, _leftFoot, leftTargetPos, leftTargetRot, leftKneeHint, w);
            TwoBoneIkSolver.Solve(_rightThigh, _rightCalf, _rightFoot, rightTargetPos, rightTargetRot, rightKneeHint, w);
        }

        private void SampleGround(Transform characterRoot, Vector3 footPos, float fallbackGroundY, float ankleHeight,
            out float targetAnkleY, out Vector3 groundNormal)
        {
            Vector3 origin = new Vector3(footPos.x, fallbackGroundY + RayStartUp, footPos.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, _hitBuffer, RayLength, ~0, QueryTriggerInteraction.Ignore);

            float bestDist = float.MaxValue;
            bool found = false;
            RaycastHit bestHit = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hitBuffer[i];
                if (hit.collider == null || hit.transform.IsChildOf(characterRoot) || hit.transform == characterRoot)
                    continue;
                if (hit.normal.y < MinGroundNormalY)
                    continue;
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }

            if (found)
            {
                targetAnkleY = bestHit.point.y + ankleHeight;
                groundNormal = bestHit.normal;
            }
            else
            {
                targetAnkleY = fallbackGroundY + ankleHeight;
                groundNormal = Vector3.up;
            }
        }

        private static Quaternion AlignFootRotation(Quaternion animFootRot, Vector3 groundNormal)
        {
            if (Vector3.Dot(groundNormal, Vector3.up) > 0.9995f)
                return animFootRot;
            return Quaternion.FromToRotation(Vector3.up, groundNormal) * animFootRot;
        }
    }
}
