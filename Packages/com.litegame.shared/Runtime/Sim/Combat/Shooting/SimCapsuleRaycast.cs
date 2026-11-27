using LiteSim.Determinism;

namespace LiteSim.Combat.Shooting
{
    /// <summary>
    /// 纯确定性三维射线—胶囊解析求交（零 Unity 依赖，仅用 <see cref="SimMath"/>）：
    /// 胶囊定义为线段 <c>[a, b]</c> 与半径 <c>r</c> 的闵可夫斯基和；起点已在胶囊内时返回 <c>tHit = 0</c>。
    /// </summary>
    public static class SimCapsuleRaycast
    {
        private const float DegenerateSegmentSq = 1e-10f;
        private const float ParallelEpsilon = 1e-10f;
        private const float TouchEpsilon = 2e-4f;

        public static bool Intersect(in SimVector3 rayOrigin, in SimVector3 rayDir,
            in SimVector3 a, in SimVector3 b, float radius, float maxT, out float tHit)
        {
            tHit = 0f;
            float r2 = radius * radius;
            float r2Touch = r2 + TouchEpsilon;

            float bax = b.X - a.X;
            float bay = b.Y - a.Y;
            float baz = b.Z - a.Z;
            float baba = Dot(bax, bay, baz, bax, bay, baz);

            // 退化为球体（如短头球）
            if (baba <= DegenerateSegmentSq)
                return IntersectSphere(in rayOrigin, in rayDir, in a, r2Touch, maxT, out tHit);

            float oax = rayOrigin.X - a.X;
            float oay = rayOrigin.Y - a.Y;
            float oaz = rayOrigin.Z - a.Z;

            // 先检查射线起点是否已在胶囊内（最近点距离 ≤ r）
            float oaDotBa = Dot(oax, oay, oaz, bax, bay, baz);
            float u0 = SimMath.Clamp(oaDotBa / baba, 0f, 1f);
            float cx0 = oax - bax * u0;
            float cy0 = oay - bay * u0;
            float cz0 = oaz - baz * u0;
            if (Dot(cx0, cy0, cz0, cx0, cy0, cz0) <= r2Touch)
            {
                tHit = 0f;
                return true;
            }

            float bard = Dot(bax, bay, baz, rayDir.X, rayDir.Y, rayDir.Z);
            float rdoa = Dot(rayDir.X, rayDir.Y, rayDir.Z, oax, oay, oaz);
            float oaoa = Dot(oax, oay, oaz, oax, oay, oaz);

            // 1. 圆柱侧面解析求解（消去线段轴向分量）
            float k2 = baba - bard * bard;
            float k1 = baba * rdoa - oaDotBa * bard;
            float k0 = baba * oaoa - oaDotBa * oaDotBa - r2Touch * baba;

            bool found = false;
            float best = maxT;

            if (k2 > ParallelEpsilon)
            {
                float h = k1 * k1 - k2 * k0;
                if (h >= -1e-6f)
                {
                    float tCyl = (-k1 - (h > 0f ? SimMath.Sqrt(h) : 0f)) / k2;
                    if (tCyl >= 0f && tCyl <= best)
                    {
                        float y = oaDotBa + tCyl * bard;
                        float seam = baba * 1e-3f;
                        if (y >= -seam && y <= baba + seam)
                        {
                            best = tCyl;
                            found = true;
                        }
                    }
                }
            }

            // 2. 两端半球封口（A 端与 B 端球面求交，取更近者）
            if (IntersectSphere(in rayOrigin, in rayDir, in a, r2Touch, best, out float tA))
            {
                best = tA;
                found = true;
            }
            if (IntersectSphere(in rayOrigin, in rayDir, in b, r2Touch, best, out float tB))
            {
                best = tB;
                found = true;
            }

            if (!found) return false;
            tHit = best;
            return true;
        }

        private static bool IntersectSphere(in SimVector3 rayOrigin, in SimVector3 rayDir,
            in SimVector3 center, float r2, float maxT, out float tHit)
        {
            tHit = 0f;
            float ocx = rayOrigin.X - center.X;
            float ocy = rayOrigin.Y - center.Y;
            float ocz = rayOrigin.Z - center.Z;
            float c = Dot(ocx, ocy, ocz, ocx, ocy, ocz) - r2;
            if (c <= 0f)
            {
                tHit = 0f;
                return true;
            }

            float b = Dot(ocx, ocy, ocz, rayDir.X, rayDir.Y, rayDir.Z);
            if (b > 0f) return false;

            float disc = b * b - c;
            if (disc < -1e-6f) return false;

            float t = -b - (disc > 0f ? SimMath.Sqrt(disc) : 0f);
            if (t < 0f || t > maxT) return false;
            tHit = t;
            return true;
        }

        private static float Dot(float ax, float ay, float az, float bx, float by, float bz)
            => SimMath.MulAdd2(ax, bx, ay, by) + az * bz;
    }
}
