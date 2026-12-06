using LiteMath;
using LiteMath.Geometry;
using LiteSim.Combat.Config;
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
        public const float ParallelEpsilon = SimGeometryRaycast.ParallelEpsilon;

        /// <summary>
        /// 实体圆闸**接触容差**（垂距平方，m²）：垂距允许超出半径至多 √(R²+本值)≈R+本值/(2R)（≈0.05mm）。
        /// </summary>
        public const float TouchEpsilon = SimGeometryRaycast.TouchEpsilon;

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
                    if (!SimGeometryRaycast.VerticalCylinderHit(SimMath.MulAdd2(vx, vx, vz, vz) <= broadR2,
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
                    if (!SimGeometryRaycast.SlabCylinderHit(c2, broadR2, b, tgt.Pos.Y, tgt.Pos.Y + broadTop, oy, dy, invH, out float broadT)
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
                if (!SimGeometryRaycast.ClipAxis(origin.Y, direction.Y, obstacle.Center.Y,
                        obstacle.Center.Y + obstacle.Height, ref enter, ref leave)) continue;

                bool intersects = obstacle.Kind is MapObstacleKind.Circle
                    ? SimGeometryRaycast.ClipCircleXZ(in origin, in direction,
                        obstacle.Center.X, obstacle.Center.Z, obstacle.Radius, horizontalSq, ref enter, ref leave)
                    : SimGeometryRaycast.ClipAxis(origin.X, direction.X, obstacle.Center.X - obstacle.HalfX,
                          obstacle.Center.X + obstacle.HalfX, ref enter, ref leave)
                      && SimGeometryRaycast.ClipAxis(origin.Z, direction.Z, obstacle.Center.Z - obstacle.HalfZ,
                          obstacle.Center.Z + obstacle.HalfZ, ref enter, ref leave);
                if (!intersects || enter >= nearest) continue;

                nearest = enter;
                found = true;
            }
            t = nearest;
            return found;
        }
    }
}
