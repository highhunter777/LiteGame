using LiteSim.Combat.Config;
using LiteSim.Determinism;
using LiteSim.Map;
using LiteSim.Simulation;
using LiteSim.World;

namespace LiteSim.Combat.Shooting
{
    /// <summary>
    /// 射击与激光共用的三维实体及静态障碍求交。
    /// </summary>
    public static class SimRaycast
    {
        /// <summary>
        /// slab 平行判定阈值：|d| ≤ 本值的轴视为垂直于该轴的平行轴。
        /// </summary>
        public const float ParallelEpsilon = 1e-8f;

        /// <summary>
        /// 实体圆闸**接触容差**（垂距平方，m²）：垂距允许超出半径至多 √(R²+本值)≈R+本值/(2R)（≈0.05mm）。
        /// </summary>
        public const float TouchEpsilon = 1e-5f;

        /// <summary>
        /// 以单位方向求最近的活体双柱交点，跳过指定槽位。未命中时返回槽位 -1 和距离 maxT。
        /// </summary>
        public static bool RaycastEntities(SimWorldState state, int skipSlot,
            in SimVector3 origin, in SimVector3 direction, float maxT,
            out int hitSlot, out float t, in CombatGeometry geometry)
        {
            float ox = origin.X, oy = origin.Y, oz = origin.Z;
            float dx = direction.X, dy = direction.Y, dz = direction.Z;
            hitSlot = -1;
            float hitT = maxT;

            // 双柱几何（几何来自本局 CombatValues.Geometry；机制面零静态读）
            float bodyR2 = geometry.HitscanRadius * geometry.HitscanRadius;
            float headR = geometry.HeadshotRadius;
            float headR2 = headR * headR;
            float headLine = geometry.HeadHitLine;
            float bodyTop = geometry.HitscanHeight;

            // 三维化关键：**XZ 平面内的参数化被 dy 拉伸**。
            float h2 = SimMath.MulAdd2(dx, dx, dz, dz);
            float h = SimMath.Sqrt(h2);
            bool vertical = h <= ParallelEpsilon;

            for (int j = 0; j < SimConfig.MaxEntities; j++)
            {
                if (j == skipSlot) continue;                                  // lint-allow R3（整型等值，非浮点精度比较）
                if ((state.AliveBitmap[j >> 5] & (1u << (j & 31))) == 0u) continue;

                ref EntitySlot tgt = ref state.Entities[j];
                if (tgt.Hp <= 0) continue;                                    // 死亡目标不可命中（尸体非有效目标）

                // 垂直射线：XZ 位置恒定 ⇒ 水平距离 = 原点到目标轴的垂距；逐柱判 Y 带内是否有交点。
                if (vertical)
                {
                    float vx = tgt.Pos.X - ox;
                    float vz = tgt.Pos.Z - oz;
                    float flat2 = SimMath.MulAdd2(vx, vx, vz, vz);

                    // 双柱分别求交（爆头柱=上带 [line, top]，身体柱=下带 [0, line)）；
                    // 只比较真实命中的柱（未命中柱的 out t 是占位 0，不得参与取早）。
                    bool vh = VerticalCylinderHit(flat2 <= headR2, tgt.Pos.Y + headLine, tgt.Pos.Y + bodyTop, oy, dy, out float tHeadV);
                    bool vb = VerticalCylinderHit(flat2 <= bodyR2, tgt.Pos.Y, tgt.Pos.Y + headLine, oy, dy, out float tBodyV);
                    if (vh | vb)
                        PickTwoCylinders(j, ref hitSlot, ref hitT, vh, tHeadV, vb, tBodyV);
                    continue;
                }

                // XZ 平面射线-圆求交（沿**水平距离**参数化）：m = C-O；b = m·D̂；垂距平方 c2。
                float invH = 1f / h;
                float ndx = dx * invH;
                float ndz = dz * invH;
                float mx = tgt.Pos.X - ox;
                float mz = tgt.Pos.Z - oz;
                float b = SimMath.MulAdd2(mx, ndx, mz, ndz);
                // **目标在身后**判定只在**两柱外**成立：起点已在命中形状内（|m| ≤ 命中柱半径）时水平投影 朝哪都算命中（近距枪口贴到目标柱内、准心压近弧下方点时，P−muzzle 的水平分量可能朝 "身后"——旧式一律 b<0 整条拒 = 贴脸打脚落空）。
                float m2 = SimMath.MulAdd2(mx, mx, mz, mz);
                if (b < 0f && m2 > bodyR2) continue;                          // 目标在身后且起点在两柱外

                float px = mx - b * ndx;
                float pz = mz - b * ndz;
                float c2 = SimMath.MulAdd2(px, px, pz, pz);

                // 双柱分别求 Y 带交集（XZ 圆区间 [tIn,tOut] 与该柱 Y 参数区间交叠）——
                // 爆头柱=上带 [line, top]、身体柱=下带 [0, line)（贴界射线两柱同刻命中时 Crit 语义优先）。
                float tHead, tBody;
                bool hitHead = SlabCylinderHit(c2, headR2, b, tgt.Pos.Y + headLine, tgt.Pos.Y + bodyTop, oy, dy, invH, out tHead);
                bool hitBody = SlabCylinderHit(c2, bodyR2, b, tgt.Pos.Y, tgt.Pos.Y + headLine, oy, dy, invH, out tBody);
                if (hitHead | hitBody)
                    PickTwoCylinders(j, ref hitSlot, ref hitT, hitHead, tHead, hitBody, tBody);
            }

            t = hitT;
            return hitSlot >= 0;
        }

        /// <summary>两柱命中归属：只比较真实命中的柱，取更早 t；同刻（贴界射线）判爆头柱
        /// （Crit 优先——与判定侧 relY ≥ 线闭区间一致）。</summary>
        private static void PickTwoCylinders(int slot, ref int hitSlot, ref float hitT,
            bool hitHead, float tHead, bool hitBody, float tBody)
        {
            bool headWins = hitHead && (!hitBody || tHead <= tBody);           // 爆头柱在双柱堆叠位上方——先撞即更早
            float best = headWins ? tHead : tBody;
            if (best < hitT)
            {
                hitT = best;
                hitSlot = slot;
            }
        }

        /// <summary>
        /// 斜射线 × 单柱的 Y 带 slab 求交：XZ 圆区间 <c>[tIn, tOut]</c>（由 c2/r2 解出）与 该柱 Y 区间 <c>[yBot, yTop]</c> 的参数区间求交——**有交集即命中**。
        /// </summary>
        private static bool SlabCylinderHit(float c2, float r2, float b,
            float yBot, float yTop, float oy, float dy, float invH, out float tHit)
        {
            tHit = 0f;
            if (c2 - r2 > TouchEpsilon) return false;                         // 垂距超出该柱半径（含接触容差）

            float sq = c2 < r2 ? SimMath.Sqrt(r2 - c2) : 0f;                  // 容差带内（c2≥r2）视为切线：tIn=tOut=b
            float tIn = b - sq;                                               // 进入该柱（水平距离参数）
            float tOut = b + sq;                                              // 离开该柱
            if (tIn < 0f) tIn = 0f;                                          // 起点已在该柱内
            if (tOut < tIn) return false;

            float k = dy * invH;                                             // dy / h：每单位水平距离的高度增量
            if (k == 0f)
            {
                // **水平射线**：高度恒为 oy —— 沿用"原点高度在带内"的旧闸，与二维旧实现
                // 逐位一致（这一支**不做区间化**，否则会放过"整条射线都在带外"的情形）。
                if (oy < yBot || oy > yTop) return false;
                tHit = tIn * invH;
                return true;
            }

            float lo = (k > 0f ? yBot - oy : yTop - oy) / k;                  // k<0 时上下界自动交换
            float hi = (k > 0f ? yTop - oy : yBot - oy) / k;
            if (hi < lo) return false;                                       // 防御（k≠0 时已按符号排好）

            float enter = tIn > lo ? tIn : lo;
            float leave = tOut < hi ? tOut : hi;
            if (leave < enter) return false;                                  // 区间不相交 ⇒ 从该柱顶/柱底掠过

            tHit = enter * invH;                                              // 折回三维参数（t_3d = t_xz / h）
            return true;
        }

        /// <summary>
        /// 垂直射线 × 单柱：水平垂距已在半径内（调用方先判）后，Y 带 <c>[yBot, yTop]</c> 与竖直行程求交。
        /// </summary>
        private static bool VerticalCylinderHit(bool withinRadius, float yBot, float yTop,
            float oy, float dy, out float tHit)
        {
            tHit = 0f;
            if (!withinRadius) return false;

            // 竖直射线穿过 Y 带的空间跨度：t_lo = (底-oy)/dy、t_hi = (顶-oy)/dy（dy>0 升序）
            float tLo, tHi;
            if (dy > 0f) { tLo = (yBot - oy) / dy; tHi = (yTop - oy) / dy; }
            else { float a = (yTop - oy) / dy; float b2 = (yBot - oy) / dy; tLo = a < b2 ? a : b2; tHi = a < b2 ? b2 : a; }
            if (tHi < 0f) return false;                                       // Y 带整体在射线背后
            tHit = tLo < 0f ? 0f : tLo;                                      // 起点已在柱内 → t=0（同口径）
            return true;
        }

        /// <summary>以单位方向求最近的三维障碍交点。起点在障碍内时距离为零。</summary>
        public static bool RaycastObstacles(in SimMapData map,
            in SimVector3 origin, in SimVector3 direction, float maxT, out float t)
        {
            float nearest = maxT;
            bool found = false;
            float horizontalSq = SimMath.MulAdd2(direction.X, direction.X, direction.Z, direction.Z);
            for (int i = 0; i < map.ObstacleCount; i++)
            {
                ref readonly SimObstacle obstacle = ref map.Obstacles[i];
                float enter = 0f;
                float leave = nearest;
                if (!ClipAxis(origin.Y, direction.Y, obstacle.Center.Y,
                        obstacle.Center.Y + obstacle.Height, ref enter, ref leave)) continue;

                bool intersects = obstacle.Kind is SimObstacleKind.Circle
                    ? ClipCircle(in origin, in direction, in obstacle, horizontalSq, ref enter, ref leave)
                    : ClipAxis(origin.X, direction.X, obstacle.Center.X - obstacle.HalfX,
                          obstacle.Center.X + obstacle.HalfX, ref enter, ref leave)
                      && ClipAxis(origin.Z, direction.Z, obstacle.Center.Z - obstacle.HalfZ,
                          obstacle.Center.Z + obstacle.HalfZ, ref enter, ref leave);
                if (!intersects || enter >= nearest) continue;

                nearest = enter;
                found = true;
            }
            t = nearest;
            return found;
        }

        private static bool ClipAxis(float origin, float direction, float min, float max,
            ref float enter, ref float leave)
        {
            if (SimMath.Abs(direction) <= ParallelEpsilon) return origin >= min && origin <= max;

            float inverse = 1f / direction;
            float first = (min - origin) * inverse;
            float last = (max - origin) * inverse;
            if (direction < 0f) (first, last) = (last, first);
            return ClipInterval(first, last, ref enter, ref leave);
        }

        private static bool ClipCircle(in SimVector3 origin, in SimVector3 direction, in SimObstacle obstacle,
            float horizontalSq, ref float enter, ref float leave)
        {
            float x = obstacle.Center.X - origin.X;
            float z = obstacle.Center.Z - origin.Z;
            float radiusSq = obstacle.Radius * obstacle.Radius;
            if (horizontalSq <= ParallelEpsilon * ParallelEpsilon)
                return SimMath.MulAdd2(x, x, z, z) <= radiusSq;

            // 平面投影与垂距都保留原三维方向参数，直接和 Y 轴区间求交。
            float projection = SimMath.MulAdd2(x, direction.X, z, direction.Z);
            float cross = SimMath.MulAdd2(x, direction.Z, -z, direction.X);
            float discriminant = SimMath.MulAdd2(radiusSq, horizontalSq, -cross, cross);
            if (discriminant < 0f) return false;

            float halfWidth = SimMath.Sqrt(discriminant);
            return ClipInterval((projection - halfWidth) / horizontalSq,
                (projection + halfWidth) / horizontalSq, ref enter, ref leave);
        }

        private static bool ClipInterval(float first, float last, ref float enter, ref float leave)
        {
            if (first > enter) enter = first;
            if (last < leave) leave = last;
            return enter <= leave;
        }
    }
}
