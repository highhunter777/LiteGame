using LiteSim.Combat.Config;
using LiteSim.Determinism;
using LiteSim.Map;
using LiteSim.Pipeline;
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
        /// 以单位方向求最近的活体人形受击盒交点，跳过指定槽位。未命中时返回槽位 -1 和距离 maxT。
        /// </summary>
        public static bool RaycastEntities(WorldState state, int skipSlot,
            in SimVector3 origin, in SimVector3 direction, float maxT,
            out int hitSlot, out float t, in CombatGeometry geometry)
            => RaycastEntities(state, skipSlot, in origin, in direction, maxT,
                out hitSlot, out t, out _, in geometry);

        /// <summary>
        /// 以单位方向求最近的活体人形多胶囊交点及命中部位（Broad-Phase 外包圆柱粗筛 + Narrow-Phase 局部多胶囊精测）。
        /// </summary>
        public static bool RaycastEntities(WorldState state, int skipSlot,
            in SimVector3 origin, in SimVector3 direction, float maxT,
            out int hitSlot, out float t, out HitboxZone hitZone, in CombatGeometry geometry,
            HumanoidHitboxProfile hitbox = null)
        {
            float ox = origin.X, oy = origin.Y, oz = origin.Z;
            float dx = direction.X, dy = direction.Y, dz = direction.Z;
            hitSlot = -1;
            hitZone = HitboxZone.Torso;
            float hitT = maxT;

            HitboxCapsule[] stateCapsules = hitbox == null && state.HitboxCapsules != null && state.HitboxCapsules.Length > 0
                ? state.HitboxCapsules : null;
            if (hitbox == null && stateCapsules == null) hitbox = HumanoidHitboxProfile.Default;
            float outerR = stateCapsules != null ? state.HitboxOuterRadius : hitbox.OuterRadius;
            float outerH = stateCapsules != null ? state.HitboxOuterHeight : hitbox.OuterHeight;
            float broadR = geometry.HitscanRadius > outerR ? geometry.HitscanRadius : outerR;
            float broadR2 = broadR * broadR;
            float broadTop = geometry.HitscanHeight > outerH ? geometry.HitscanHeight : outerH;

            float h2 = SimMath.MulAdd2(dx, dx, dz, dz);
            float h = SimMath.Sqrt(h2);
            bool vertical = h <= ParallelEpsilon;
            float invH = vertical ? 0f : 1f / h;
            float ndx = dx * invH;
            float ndz = dz * invH;

            for (int j = 0; j < SimConstants.MaxEntities; j++)
            {
                if (j == skipSlot) continue;                                  // lint-allow R3（整型等值，非浮点精度比较）
                if ((state.AliveBitmap[j >> 5] & (1u << (j & 31))) == 0u) continue;

                ref EntityState tgt = ref state.Entities[j];
                if (tgt.Hp <= 0) continue;                                    // 死亡目标不可命中（尸体非有效目标）

                // 1. Broad-Phase：外包圆柱快速过滤，不碰外包柱的射线零开销跳过。
                if (vertical)
                {
                    float vx = tgt.Pos.X - ox;
                    float vz = tgt.Pos.Z - oz;
                    if (!VerticalCylinderHit(SimMath.MulAdd2(vx, vx, vz, vz) <= broadR2,
                            tgt.Pos.Y, tgt.Pos.Y + broadTop, oy, dy, out float broadT) || broadT > hitT)
                        continue;
                }
                else
                {
                    float mx = tgt.Pos.X - ox;
                    float mz = tgt.Pos.Z - oz;
                    float b = SimMath.MulAdd2(mx, ndx, mz, ndz);
                    float m2 = SimMath.MulAdd2(mx, mx, mz, mz);
                    if (b < 0f && m2 > broadR2) continue;

                    float px = mx - b * ndx;
                    float pz = mz - b * ndz;
                    float c2 = SimMath.MulAdd2(px, px, pz, pz);
                    if (!SlabCylinderHit(c2, broadR2, b, tgt.Pos.Y, tgt.Pos.Y + broadTop, oy, dy, invH, out float broadT)
                        || broadT > hitT)
                        continue;
                }

                // 2. Narrow-Phase：将射线转入目标局部系（X=右、Y=上、Z=前，与 MuzzleOrigin 同 Yaw 口径）逐胶囊求交。
                float cy = SimTrig.Cos(tgt.Yaw);
                float sy = SimTrig.Sin(tgt.Yaw);
                float relOx = ox - tgt.Pos.X;
                float relOy = oy - tgt.Pos.Y;
                float relOz = oz - tgt.Pos.Z;

                var localOrigin = new SimVector3(
                    SimMath.MulAdd2(relOx, sy, -relOz, cy),
                    relOy,
                    SimMath.MulAdd2(relOx, cy, relOz, sy));
                var localDir = new SimVector3(
                    SimMath.MulAdd2(dx, sy, -dz, cy),
                    dy,
                    SimMath.MulAdd2(dx, cy, dz, sy));

                int capsuleCount = stateCapsules != null ? stateCapsules.Length : hitbox.Count;
                for (int k = 0; k < capsuleCount; k++)
                {
                    ref readonly HitboxCapsule cap = ref (stateCapsules != null ? ref stateCapsules[k] : ref hitbox[k]);
                    if (!SimCapsuleRaycast.Intersect(in localOrigin, in localDir, in cap.LocalA, in cap.LocalB, cap.Radius, hitT, out float capT))
                        continue;

                    // 更近交点胜出；同距贴界时按 Head > Torso > Limb 优先。
                    bool better = hitSlot < 0 || capT < hitT - 1e-5f
                        || (SimMath.Abs(capT - hitT) <= 1e-5f && (byte)cap.Zone < (byte)hitZone);
                    if (better)
                    {
                        hitT = capT;
                        hitSlot = j;
                        hitZone = cap.Zone;
                    }
                }
            }

            t = hitT;
            return hitSlot >= 0;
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
                // **水平射线**：高度恒为 oy —— 直接判定原点高度是否在带内
                // （不做区间化，避免放过"整条射线都在带外"的情形）。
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
        public static bool RaycastObstacles(in MapData map,
            in SimVector3 origin, in SimVector3 direction, float maxT, out float t)
        {
            float nearest = maxT;
            bool found = false;
            float horizontalSq = SimMath.MulAdd2(direction.X, direction.X, direction.Z, direction.Z);
            for (int i = 0; i < map.ObstacleCount; i++)
            {
                ref readonly MapObstacle obstacle = ref map.Obstacles[i];
                float enter = 0f;
                float leave = nearest;
                if (!ClipAxis(origin.Y, direction.Y, obstacle.Center.Y,
                        obstacle.Center.Y + obstacle.Height, ref enter, ref leave)) continue;

                bool intersects = obstacle.Kind is MapObstacleKind.Circle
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

        private static bool ClipCircle(in SimVector3 origin, in SimVector3 direction, in MapObstacle obstacle,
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
