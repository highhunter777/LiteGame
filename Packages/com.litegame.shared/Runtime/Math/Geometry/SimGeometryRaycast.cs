namespace LiteMath.Geometry
{
    /// <summary>
    /// 通用确定性三维几何射线求交原语（零业务依赖，供战斗射线、障碍裁剪与工具复用）：
    /// 含有限高圆柱 slab 求交、竖直圆柱求交、轴向 slab 裁剪与水平圆柱裁剪。
    /// </summary>
    public static class SimGeometryRaycast
    {
        /// <summary>slab 平行判定阈值：|d| ≤ 本值的轴视为平行于该轴。</summary>
        public const float ParallelEpsilon = 1e-8f;

        /// <summary>实体圆闸接触容差（垂距平方，m²）：垂距允许超出半径至多 √(R²+本值)≈R+本值/(2R)。</summary>
        public const float TouchEpsilon = 1e-5f;

        /// <summary>
        /// 斜射线 × 有限高圆柱的 Y 带 slab 求交：XZ 圆区间 <c>[tIn, tOut]</c> 与 Y 区间 <c>[yBot, yTop]</c> 求交。
        /// </summary>
        public static bool SlabCylinderHit(float c2, float r2, float b,
            float yBot, float yTop, float oy, float dy, float invH, out float tHit)
        {
            tHit = 0f;
            if (c2 - r2 > TouchEpsilon) return false;

            float sq = c2 < r2 ? SimMath.Sqrt(r2 - c2) : 0f;
            float tIn = b - sq;
            float tOut = b + sq;
            if (tIn < 0f) tIn = 0f;
            if (tOut < tIn) return false;

            float k = dy * invH;
            if (k == 0f)
            {
                if (oy < yBot || oy > yTop) return false;
                tHit = tIn * invH;
                return true;
            }

            float lo = (k > 0f ? yBot - oy : yTop - oy) / k;
            float hi = (k > 0f ? yTop - oy : yBot - oy) / k;
            if (hi < lo) return false;

            float enter = tIn > lo ? tIn : lo;
            float leave = tOut < hi ? tOut : hi;
            if (leave < enter) return false;

            tHit = enter * invH;
            return true;
        }

        /// <summary>
        /// 垂直射线 × 有限高圆柱：水平垂距已在半径内时，Y 带 <c>[yBot, yTop]</c> 与竖直行程求交。
        /// </summary>
        public static bool VerticalCylinderHit(bool withinRadius, float yBot, float yTop,
            float oy, float dy, out float tHit)
        {
            tHit = 0f;
            if (!withinRadius) return false;

            float tLo, tHi;
            if (dy > 0f)
            {
                tLo = (yBot - oy) / dy;
                tHi = (yTop - oy) / dy;
            }
            else
            {
                float a = (yTop - oy) / dy;
                float b2 = (yBot - oy) / dy;
                tLo = a < b2 ? a : b2;
                tHi = a < b2 ? b2 : a;
            }
            if (tHi < 0f) return false;
            tHit = tLo < 0f ? 0f : tLo;
            return true;
        }

        /// <summary>单轴 slab 裁剪，将 [enter, leave] 收缩至射线在 [min, max] 内的参数区间。</summary>
        public static bool ClipAxis(float origin, float direction, float min, float max,
            ref float enter, ref float leave)
        {
            if (SimMath.Abs(direction) <= ParallelEpsilon) return origin >= min && origin <= max;

            float inverse = 1f / direction;
            float first = (min - origin) * inverse;
            float last = (max - origin) * inverse;
            if (direction < 0f) (first, last) = (last, first);
            return ClipInterval(first, last, ref enter, ref leave);
        }

        /// <summary>水平圆（XZ 平面）裁剪，保留原三维射线参数。</summary>
        public static bool ClipCircleXZ(in SimVector3 origin, in SimVector3 direction,
            float centerX, float centerZ, float radius, float horizontalSq,
            ref float enter, ref float leave)
        {
            float x = centerX - origin.X;
            float z = centerZ - origin.Z;
            float radiusSq = radius * radius;
            if (horizontalSq <= ParallelEpsilon * ParallelEpsilon)
                return SimMath.MulAdd2(x, x, z, z) <= radiusSq;

            float projection = SimMath.MulAdd2(x, direction.X, z, direction.Z);
            float cross = SimMath.MulAdd2(x, direction.Z, -z, direction.X);
            float discriminant = SimMath.MulAdd2(radiusSq, horizontalSq, -cross, cross);
            if (discriminant < 0f) return false;

            float halfWidth = SimMath.Sqrt(discriminant);
            return ClipInterval((projection - halfWidth) / horizontalSq,
                (projection + halfWidth) / horizontalSq, ref enter, ref leave);
        }

        /// <summary>参数区间求交，收缩 [enter, leave]。</summary>
        public static bool ClipInterval(float first, float last, ref float enter, ref float leave)
        {
            if (first > enter) enter = first;
            if (last < leave) leave = last;
            return enter <= leave;
        }
    }
}
