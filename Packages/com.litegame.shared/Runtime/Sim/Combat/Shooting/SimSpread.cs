using LiteSim.Determinism;

namespace LiteSim.Combat.Shooting
{
    /// <summary>
    /// 散布锥偏转（射击判定的确定性弹道扰动单源——《游戏业务系统总设计》§5 散布）： 把瞄准方向在以其为轴的立体角锥内偏转。
    /// </summary>
    public static class SimSpread
    {
        /// <summary>度 → 弧度（表列以度落值；常量折叠，与 SimTrig.Pi 同源）。</summary>
        public const float DegToRad = SimTrig.Pi / 180f;

        /// <summary>单发连射热度增量（0..255 量化域；约 4~5 发连射达满散布）。</summary>
        public const byte BloomStepPerShot = 56;

        /// <summary>每逻辑帧散布热度回缩量（60Hz 下约 0.6s 从满热度完全回正，恢复首发精度）。</summary>
        public const byte BloomDecayPerFrame = 7;

        /// <summary>静止判定水平速度阈值（m/s；低于此值视为静止，单弹丸首发散布为 0°）。</summary>
        public const float StationarySpeedEpsilon = 0.1f;

        /// <summary>腰射满速移动时的基础散布权重（占腰射最大散布的比例）。</summary>
        public const float HipMoveSpreadWeight = 0.45f;

        /// <summary>开镜满速移动时的基础散布权重（占开镜最大散布的比例）。</summary>
        public const float AdsMoveSpreadWeight = 0.20f;

        /// <summary>
        /// 计算当前有效散布角（度）：单弹丸武器在静止且热度归零时首发严格 0°（必中准心）；
        /// 连发按热度线性扩圈、移动按速度叠加底噪、多弹丸武器（霰弹）始终保留基础弹丸散布。
        /// </summary>
        public static float ComputeEffectiveSpreadDegrees(float baseSpreadDeg, bool aiming,
            in SimVector3 vel, float moveSpeed, byte bloom, float hipSpreadFactor, int pellets = 1)
        {
            if (baseSpreadDeg <= 0f) return 0f;
            float maxSpread = aiming ? baseSpreadDeg : baseSpreadDeg * hipSpreadFactor;

            // 多弹丸（霰弹）：始终保持基础弹丸分布，连发热度在其上微幅放大。
            if (pellets > 1)
                return maxSpread * (1f + (bloom / 255f) * 0.25f);

            float hSpeed = SimMath.Sqrt(SimMath.MulAdd2(vel.X, vel.X, vel.Z, vel.Z));
            float moveRatio = hSpeed > StationarySpeedEpsilon && moveSpeed > 0f
                ? hSpeed / moveSpeed : 0f;
            if (moveRatio > 1f) moveRatio = 1f;

            float moveFactor = moveRatio * (aiming ? AdsMoveSpreadWeight : HipMoveSpreadWeight);
            float bloomFactor = bloom / 255f;
            float totalFactor = moveFactor + bloomFactor;
            if (totalFactor > 1f) totalFactor = 1f;
            return maxSpread * totalFactor;
        }

        /// <summary>瞄准方向近竖直阈值（水平投影长度 ≤ 本值时换 x 轴参考——(dz,0,−dx) 在竖直向退化）。</summary>
        private const float HorizontalEpsilon = 1e-6f;

        /// <summary>
        /// 偏转方向。零偏转角返回原方向（恒等）。<paramref name="deflectionAngle"/>/万 <paramref name="azimuth"/>
        /// 均为弧度；两值同量级时结果只依赖两角与 dir（同输入逐位同输出）。
        /// </summary>
        public static SimVector3 Deflect(in SimVector3 dir, float deflectionAngle, float azimuth)
        {
            if (deflectionAngle <= 0f) return dir;

            float h2 = SimMath.MulAdd2(dir.X, dir.X, dir.Z, dir.Z);
            float ux, uy, uz;
            if (h2 > HorizontalEpsilon * HorizontalEpsilon)
            {
                float invH = 1f / SimMath.Sqrt(h2);                 // 上轴参考：u = 归一(上 × dir) = (dz, 0, −dx)/h
                ux = dir.Z * invH;
                uy = 0f;
                uz = -dir.X * invH;
            }
            else
            {
                // 近竖直：x 轴参考——u = 归一(x轴 × dir) = (0, −dz, dy)/|·|（竖直向时 |·| ≈ 1）
                float l2 = SimMath.MulAdd2(dir.Y, dir.Y, dir.Z, dir.Z);
                if (l2 <= HorizontalEpsilon * HorizontalEpsilon) return dir;   // 零向量防御：不偏转
                float invL = 1f / SimMath.Sqrt(l2);
                ux = 0f;
                uy = -dir.Z * invL;
                uz = dir.Y * invL;
            }

            // v = dir × u（u 单位且 ⟂ dir ⇒ v 单位）
            float vx = dir.Y * uz - dir.Z * uy;
            float vy = dir.Z * ux - dir.X * uz;
            float vz = dir.X * uy - dir.Y * ux;

            float sa = SimTrig.Sin(deflectionAngle);
            float ca = SimTrig.Cos(deflectionAngle);
            float sf = SimTrig.Sin(azimuth);
            float cf = SimTrig.Cos(azimuth);

            // 偏转平面内合成：dir' = ca·dir + sa·(cf·u + sf·v)
            float px = ca * dir.X + sa * (cf * ux + sf * vx);
            float py = ca * dir.Y + sa * (cf * uy + sf * vy);
            float pz = ca * dir.Z + sa * (cf * uz + sf * vz);

            // 重归一（查表三角的 cos²+sin² 误差 ~1e-8——归一后单位方向，maxT 沿向长度语义保持）
            float len = SimMath.Sqrt(SimMath.MulAdd3(px, px, py, py, pz, pz));
            if (len <= 0f) return dir;
            float inv = 1f / len;
            return new SimVector3(px * inv, py * inv, pz * inv);
        }
    }
}
