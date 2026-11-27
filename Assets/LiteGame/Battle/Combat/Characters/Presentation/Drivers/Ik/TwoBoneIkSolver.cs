using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik
{
    /// <summary>
    /// 零 GC 解析两骨 IK 求解器（在 LateUpdate 胸腔俯仰、枪口对齐与贴墙收枪完成后执行，
    /// 彻底消除 RigBuilder 跨帧滞后与俯仰双倍叠加误差）。
    /// </summary>
    public static class TwoBoneIkSolver
    {
        private const float MinBoneLength = 1e-4f;
        private const float MaxExtensionRatio = 0.999f;

        /// <summary>
        /// 按余弦定理精确求解 <paramref name="root"/> → <paramref name="mid"/> → <paramref name="tip"/> 链条，
        /// 将末端对齐到 <paramref name="targetPosition"/> / <paramref name="targetRotation"/>。
        /// </summary>
        public static void Solve(Transform root, Transform mid, Transform tip,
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
            float acLen = ac.magnitude;
            float atLen = at.magnitude;
            if (acLen < MinBoneLength || atLen < MinBoneLength) return;

            float minReach = Mathf.Abs(lenA - lenB) + 0.001f;
            float maxReach = (lenA + lenB) * MaxExtensionRatio;
            float clampedDist = Mathf.Clamp(atLen, minReach, maxReach);

            // 1. 先按当前弯曲平面将肘部角度调到目标距离对应的余弦角。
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

            // 2. 旋转大臂使末端向量对齐目标向量。
            Vector3 curAC = tip.position - root.position;
            if (curAC.sqrMagnitude > 1e-8f)
            {
                Quaternion aimRot = Quaternion.FromToRotation(curAC.normalized, at.normalized);
                root.rotation = aimRot * root.rotation;
            }

            // 3. 绕大臂-目标轴拧转，将肘部对齐到 Hint 平面（保持肘部自然下垂，不翻转）。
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

            // 4. 末端手腕精确贴合锚点旋转。
            tip.rotation = goalRot;
        }

        private static float AngleBetween(Vector3 u, Vector3 v)
        {
            float denom = Mathf.Sqrt(u.sqrMagnitude * v.sqrMagnitude);
            if (denom < 1e-6f) return 0f;
            return Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, v) / denom, -1f, 1f));
        }
    }
}
