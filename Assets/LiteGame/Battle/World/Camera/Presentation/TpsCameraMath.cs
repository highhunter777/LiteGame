using UnityEngine;

namespace LiteGame.Battle.World.Camera.Presentation
{
    /// <summary>
    /// TPS 相机视角数学（纯函数）：视角状态 → Cinemachine POV 轴角、恒定臂长俯仰弧。
    /// </summary>
    public static class TpsCameraMath
    {
        /// <summary>yaw（弧度）→ POV 水平轴（度，归一化到 [-180,180)）。</summary>
        public static float PovHorizontalDegrees(float yawRad)
            => NormalizeDegrees(yawRad * Mathf.Rad2Deg);

        /// <summary>pitch（弧度，正 = 上仰）→ POV 垂直轴（度，正 = 向下）。</summary>
        public static float PovVerticalDegrees(float pitchRad)
            => -pitchRad * Mathf.Rad2Deg;

        /// <summary>
        /// 恒定臂长俯仰弧：把相对枢轴的基准臂 (armY, armZ) 绕角色右轴旋转 -pitch × follow， 返回旋转后的 (y, z)。
        /// </summary>
        public static Vector2 PitchArm(float pitchRad, float follow, float armY, float armZ)
        {
            float arc = -pitchRad * follow;
            float cos = Mathf.Cos(arc);
            float sin = Mathf.Sin(arc);
            return new Vector2(
                armY * cos - armZ * sin,   // y
                armY * sin + armZ * cos);  // z
        }

        /// <summary>角度归一化到 [-180,180)。</summary>
        public static float NormalizeDegrees(float degrees)
            => Mathf.Repeat(degrees + 180f, 360f) - 180f;
    }
}
