using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Determinism;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteSim.Movement
{
    /// <summary>
    /// 移动/重力/跳跃/攀爬系统（§3.3 顺序第 2 位）：
    /// 跳跃与攀爬触发 + 攀爬两段插值 + XZ 平面位移 + 自动跨步 + y 轴重力/顶面承托/顶棚碰头 + 世界边界与障碍去穿插。
    /// </summary>
    public static class MovementSystem
    {
        private const byte CoyoteMaxFrames = 5;
        private const float SurfaceSnapTolerance = 0.08f;
        private const float LandingInsetMargin = 0.15f;
        private const float ClimbFacingMinDot = 0.45f;

        /// <summary>无输入直跑入口（保留供纯位移单元测试使用）。</summary>
        public static void Run(EntityState[] entities, uint[] aliveBitmap, in MapData map, in CombatConfig values)
        {
            RunCore(entities, null, aliveBitmap, in map, in values);
        }

        /// <summary>完整仿真入口：先处理跳跃/攀爬输入，再推进物理与去穿插。</summary>
        public static void Run(WorldState s, SimInputFrame[] inputs, in MapData map, in CombatConfig values)
        {
            if (inputs != null && inputs.Length > 0)
                ProcessJumpAndClimbInputs(s, inputs, in map, in values);
            RunCore(s.Entities, s.Internals, s.AliveBitmap, in map, in values);
        }

        private static void ProcessJumpAndClimbInputs(WorldState s, SimInputFrame[] inputs,
            in MapData map, in CombatConfig values)
        {
            for (int k = 0; k < inputs.Length; k++)
            {
                if (!s.TryResolve(inputs[k].EntityId, out int slotIndex)) continue;
                ref EntityState e = ref s.Entities[slotIndex];
                ref EntityInternalState st = ref s.Internals[slotIndex];
                if (e.Hp <= 0) continue;
                if ((e.Flags & EntityFlags.Climbing) != 0u) continue;

                bool jumpPressed = (inputs[k].Buttons & SimInputFrame.ButtonJump) != 0u;
                if (!jumpPressed)
                {
                    st.JumpArmed = 1;
                    continue;
                }

                bool grounded = (e.Flags & EntityFlags.Airborne) == 0u;
                bool jumpEdge = st.JumpArmed != 0;

                // 优先探测攀爬：地面按下沿贴台 或 滞空按住空格靠近台缘
                if ((jumpEdge || !grounded) && map.ObstacleCount > 0
                    && TryStartClimb(ref e, ref st, in inputs[k], in map, in values))
                {
                    continue;
                }

                // 单段跳：着地或离地宽容窗内且为按下沿
                if (jumpEdge && (grounded || st.CoyoteFrames > 0))
                {
                    e.Vel.Y = values.Movement.JumpSpeed;
                    e.Flags |= EntityFlags.Airborne;
                    st.CoyoteFrames = 0;
                    st.JumpArmed = 0;
                }
            }
        }

        private static bool TryStartClimb(ref EntityState e, ref EntityInternalState st, in SimInputFrame input,
            in MapData map, in CombatConfig values)
        {
            float moveSq = SimMath.MulAdd2(input.MoveX, input.MoveX, input.MoveZ, input.MoveZ);
            float dirX, dirZ;
            if (moveSq > 0.0001f)
            {
                float inv = 1f / SimMath.Sqrt(moveSq);
                dirX = input.MoveX * inv;
                dirZ = input.MoveZ * inv;
            }
            else
            {
                dirX = SimTrig.Cos(e.Yaw);
                dirZ = SimTrig.Sin(e.Yaw);
            }

            float r = values.Geometry.BodyRadius;
            float height = values.Geometry.HitscanHeight;
            float probeDist = r + values.Movement.ClimbProbeDist;
            float minH = values.Movement.ClimbMinHeight;
            float maxH = values.Movement.ClimbMaxHeight;

            bool found = false;
            float bestDist = probeDist + 1f;
            float bestTx = 0f, bestTy = 0f, bestTz = 0f;

            int obstacleCount = map.ObstacleCount;
            for (int o = 0; o < obstacleCount; o++)
            {
                MapObstacle ob = map.Obstacles[o];
                float obTop = ob.Center.Y + ob.Height;
                float deltaH = obTop - e.Pos.Y;
                if (deltaH < minH || deltaH > maxH) continue;

                ClosestPointOnObstacleXZ(e.Pos.X, e.Pos.Z, in ob, out float px, out float pz);
                float dx = px - e.Pos.X;
                float dz = pz - e.Pos.Z;
                float d2 = SimMath.MulAdd2(dx, dx, dz, dz);
                if (d2 > probeDist * probeDist || d2 < 0.000001f) continue;

                float dist = SimMath.Sqrt(d2);
                float nx = dx / dist;
                float nz = dz / dist;
                float dot = SimMath.MulAdd2(nx, dirX, nz, dirZ);
                if (dot < ClimbFacingMinDot) continue;

                float inset = r + LandingInsetMargin;
                float tx = px + nx * inset;
                float tz = pz + nz * inset;
                ClampLandingPointToObstacle(ref tx, ref tz, in ob, r);
                tx = SimMath.Clamp(tx, -map.HalfWidth, map.HalfWidth);
                tz = SimMath.Clamp(tz, -map.HalfDepth, map.HalfDepth);

                if (!HasHeadroomClearance(tx, obTop, tz, r * 0.85f, height, in map, o)) continue;

                if (!found || dist < bestDist)
                {
                    found = true;
                    bestDist = dist;
                    bestTx = tx;
                    bestTy = obTop;
                    bestTz = tz;
                }
            }

            if (!found) return false;

            int totalFrames = (int)(values.Movement.ClimbDurationSec * SimConstants.TickRate + 0.5f);
            if (totalFrames < 1) totalFrames = 1;
            if (totalFrames > 255) totalFrames = 255;

            e.Flags |= EntityFlags.Climbing;
            e.Flags &= ~(EntityFlags.Airborne | EntityFlags.Aiming);
            e.FireStanceFrames = 0;
            st.ClimbStartX = e.Pos.X;
            st.ClimbStartY = e.Pos.Y;
            st.ClimbStartZ = e.Pos.Z;
            st.ClimbTargetX = bestTx;
            st.ClimbTargetY = bestTy;
            st.ClimbTargetZ = bestTz;
            st.ClimbTotalFrames = (byte)totalFrames;
            st.ClimbFramesLeft = (byte)totalFrames;
            e.Vel = default;
            e.Yaw = SimTrig.Atan2(bestTz - e.Pos.Z, bestTx - e.Pos.X);
            st.JumpArmed = 0;
            st.CoyoteFrames = 0;
            return true;
        }

        private static void ClampLandingPointToObstacle(ref float tx, ref float tz, in MapObstacle ob, float bodyRadius)
        {
            switch (ob.Kind)
            {
                case MapObstacleKind.Circle:
                {
                    float dx = tx - ob.Center.X;
                    float dz = tz - ob.Center.Z;
                    float maxR = ob.Radius - bodyRadius * 0.5f;
                    if (maxR <= 0f)
                    {
                        tx = ob.Center.X;
                        tz = ob.Center.Z;
                        return;
                    }
                    float d2 = SimMath.MulAdd2(dx, dx, dz, dz);
                    if (d2 > maxR * maxR)
                    {
                        float scale = maxR / SimMath.Sqrt(d2);
                        tx = ob.Center.X + dx * scale;
                        tz = ob.Center.Z + dz * scale;
                    }
                    return;
                }
                default:
                {
                    float halfX = ob.HalfX - bodyRadius * 0.5f;
                    float halfZ = ob.HalfZ - bodyRadius * 0.5f;
                    tx = halfX > 0f ? SimMath.Clamp(tx, ob.Center.X - halfX, ob.Center.X + halfX) : ob.Center.X;
                    tz = halfZ > 0f ? SimMath.Clamp(tz, ob.Center.Z - halfZ, ob.Center.Z + halfZ) : ob.Center.Z;
                    return;
                }
            }
        }

        private static void RunCore(EntityState[] entities, EntityInternalState[] internals, uint[] aliveBitmap, in MapData map, in CombatConfig values)
        {
            int obstacleCount = map.ObstacleCount;
            float r = values.Geometry.BodyRadius;
            float bodyHeight = values.Geometry.HitscanHeight;
            float stepUpHeight = values.Movement.StepUpHeight;

            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((aliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;

                ref EntityState e = ref entities[i];

                // 攀爬短路：两段平滑插值（前 65% 上升越缘，后 65% 前推落台，不穿箱角）
                if ((e.Flags & EntityFlags.Climbing) != 0u)
                {
                    if (internals == null)
                    {
                        e.Flags &= ~EntityFlags.Climbing;
                    }
                    else
                    {
                        ref EntityInternalState st = ref internals[i];
                        if (e.Hp <= 0 || st.ClimbFramesLeft == 0 || st.ClimbTotalFrames == 0)
                        {
                            e.Flags &= ~EntityFlags.Climbing;
                            st.ClimbFramesLeft = 0;
                        }
                        else
                        {
                            st.ClimbFramesLeft--;
                            float t = (float)(st.ClimbTotalFrames - st.ClimbFramesLeft) / (float)st.ClimbTotalFrames;
                            float ty = SmoothStep01(t / 0.65f);
                            float txz = SmoothStep01((t - 0.35f) / 0.65f);
                            e.Pos.X = st.ClimbStartX + (st.ClimbTargetX - st.ClimbStartX) * txz;
                            e.Pos.Y = st.ClimbStartY + (st.ClimbTargetY - st.ClimbStartY) * ty;
                            e.Pos.Z = st.ClimbStartZ + (st.ClimbTargetZ - st.ClimbStartZ) * txz;
                            e.Vel = default;
                            if (st.ClimbFramesLeft == 0)
                            {
                                e.Pos.X = st.ClimbTargetX;
                                e.Pos.Y = st.ClimbTargetY;
                                e.Pos.Z = st.ClimbTargetZ;
                                e.Flags &= ~(EntityFlags.Climbing | EntityFlags.Airborne);
                                st.CoyoteFrames = CoyoteMaxFrames;
                            }
                            continue;
                        }
                    }
                }

                float prevY = e.Pos.Y;
                bool wasGrounded = (e.Flags & EntityFlags.Airborne) == 0u;

                // 最大速度硬上限（水平合速度）——服务器代码兜底护栏
                float velSq = SimMath.MulAdd2(e.Vel.X, e.Vel.X, e.Vel.Z, e.Vel.Z);
                float hardSq = values.Geometry.HardMaxSpeed * values.Geometry.HardMaxSpeed;
                if (velSq > hardSq)
                {
                    float scale = values.Geometry.HardMaxSpeed / SimMath.Sqrt(velSq);
                    e.Vel.X *= scale;
                    e.Vel.Z *= scale;
                }

                // XZ 平面位移
                e.Pos.X += e.Vel.X * SimConstants.Dt;
                e.Pos.Z += e.Vel.Z * SimConstants.Dt;

                // 自动跨步（着地且遇到 ≤ StepUpHeight 的矮台阶时抬升，适配 0.25m 阶梯）
                if (wasGrounded && e.Vel.Y <= 0f && stepUpHeight > 0f && obstacleCount > 0)
                {
                    float bestStepTop = prevY;
                    for (int o = 0; o < obstacleCount; o++)
                    {
                        MapObstacle ob = map.Obstacles[o];
                        float obTop = ob.Center.Y + ob.Height;
                        float rise = obTop - prevY;
                        if (rise <= 0f || rise > stepUpHeight) continue;
                        if (!OverlapsObstacleXZ(e.Pos.X, e.Pos.Z, r * 0.95f, in ob)) continue;
                        if (obTop > bestStepTop && HasHeadroomClearance(e.Pos.X, obTop, e.Pos.Z, r * 0.9f, bodyHeight, in map, o))
                            bestStepTop = obTop;
                    }
                    if (bestStepTop > prevY)
                    {
                        e.Pos.Y = bestStepTop;
                        prevY = bestStepTop;
                    }
                }

                // y 轴：重力积分 + 障碍顶面承托 + 顶棚碰头 + 地面钳制
                e.Vel.Y += values.Gravity * SimConstants.Dt;
                e.Pos.Y += e.Vel.Y * SimConstants.Dt;

                float supportY = map.GroundY;
                if (obstacleCount > 0)
                {
                    float supportRadius = r * 0.95f;
                    for (int o = 0; o < obstacleCount; o++)
                    {
                        MapObstacle ob = map.Obstacles[o];
                        if (!OverlapsObstacleXZ(e.Pos.X, e.Pos.Z, supportRadius, in ob)) continue;

                        float obBottom = ob.Center.Y;
                        float obTop = ob.Center.Y + ob.Height;

                        // 顶面承托（下落或平走跨过箱顶）
                        if (e.Vel.Y <= 0f && prevY >= obTop - SurfaceSnapTolerance
                            && e.Pos.Y <= obTop + 0.02f && obTop > supportY)
                        {
                            supportY = obTop;
                        }

                        // 顶棚碰头（起跳撞到悬空平台底面）
                        if (e.Vel.Y > 0f && prevY + bodyHeight <= obBottom + SurfaceSnapTolerance
                            && e.Pos.Y + bodyHeight > obBottom)
                        {
                            e.Pos.Y = obBottom - bodyHeight;
                            e.Vel.Y = 0f;
                        }
                    }
                }

                if (e.Pos.Y <= supportY)
                {
                    e.Pos.Y = supportY;
                    e.Vel.Y = 0f;
                    e.Flags &= ~EntityFlags.Airborne;
                    if (internals != null) internals[i].CoyoteFrames = CoyoteMaxFrames;
                }
                else
                {
                    e.Flags |= EntityFlags.Airborne;
                    if (internals != null && internals[i].CoyoteFrames > 0) internals[i].CoyoteFrames--;
                }

                // 世界边界钳制（地图尺寸是判定半的一部分）
                if (e.Pos.X < -map.HalfWidth) e.Pos.X = -map.HalfWidth;
                if (e.Pos.X > map.HalfWidth) e.Pos.X = map.HalfWidth;
                if (e.Pos.Z < -map.HalfDepth) e.Pos.Z = -map.HalfDepth;
                if (e.Pos.Z > map.HalfDepth) e.Pos.Z = map.HalfDepth;
            }

            // 1. 静态障碍去穿插 Pass 1
            if (obstacleCount > 0)
                ResolveAllObstacles(entities, aliveBitmap, in map, in values.Geometry);

            // 2. 实体间确定性圆—圆去穿插（仅活体 Hp > 0 且非攀爬互相阻挡；尸体不挡人）
            bool anySeparated = ResolveEntityCollisions(entities, aliveBitmap, in values.Geometry);

            // 3. 若发生角色间推开，补一次障碍与世界边界夹紧，防止被挤进墙体或出界
            if (anySeparated)
            {
                if (obstacleCount > 0)
                    ResolveAllObstacles(entities, aliveBitmap, in map, in values.Geometry);
                ClampAllToMapBounds(entities, aliveBitmap, in map);
            }
        }

        private static float SmoothStep01(float x)
        {
            float c = SimMath.Clamp(x, 0f, 1f);
            return c * c * (3f - 2f * c);
        }

        private static void ClosestPointOnObstacleXZ(float x, float z, in MapObstacle ob, out float px, out float pz)
        {
            switch (ob.Kind)
            {
                case MapObstacleKind.Circle:
                {
                    float dx = x - ob.Center.X;
                    float dz = z - ob.Center.Z;
                    float d2 = SimMath.MulAdd2(dx, dx, dz, dz);
                    if (d2 <= ob.Radius * ob.Radius || d2 <= 0.0000001f)
                    {
                        px = x;
                        pz = z;
                        return;
                    }
                    float scale = ob.Radius / SimMath.Sqrt(d2);
                    px = ob.Center.X + dx * scale;
                    pz = ob.Center.Z + dz * scale;
                    return;
                }
                default:
                {
                    px = SimMath.Clamp(x, ob.Center.X - ob.HalfX, ob.Center.X + ob.HalfX);
                    pz = SimMath.Clamp(z, ob.Center.Z - ob.HalfZ, ob.Center.Z + ob.HalfZ);
                    return;
                }
            }
        }

        private static bool OverlapsObstacleXZ(float x, float z, float radius, in MapObstacle ob)
        {
            switch (ob.Kind)
            {
                case MapObstacleKind.Circle:
                {
                    float dx = x - ob.Center.X;
                    float dz = z - ob.Center.Z;
                    float sum = ob.Radius + radius;
                    return SimMath.MulAdd2(dx, dx, dz, dz) < sum * sum;
                }
                default:
                {
                    float px = SimMath.Clamp(x, ob.Center.X - ob.HalfX, ob.Center.X + ob.HalfX);
                    float pz = SimMath.Clamp(z, ob.Center.Z - ob.HalfZ, ob.Center.Z + ob.HalfZ);
                    float dx = x - px;
                    float dz = z - pz;
                    return SimMath.MulAdd2(dx, dx, dz, dz) < radius * radius;
                }
            }
        }

        private static bool HasHeadroomClearance(float x, float baseY, float z, float radius, float height,
            in MapData map, int ignoreObstacleIndex)
        {
            float topY = baseY + height;
            float checkBaseY = baseY + 0.05f;
            int count = map.ObstacleCount;
            for (int o = 0; o < count; o++)
            {
                if (o == ignoreObstacleIndex) continue; // lint-allow R3（整型索引比较）
                MapObstacle ob = map.Obstacles[o];
                float obTop = ob.Center.Y + ob.Height;
                if (checkBaseY >= obTop || topY <= ob.Center.Y) continue;
                if (OverlapsObstacleXZ(x, z, radius, in ob)) return false;
            }
            return true;
        }

        private static void ResolveAllObstacles(EntityState[] entities, uint[] aliveBitmap,
            in MapData map, in CombatGeometry geometry)
        {
            int obstacleCount = map.ObstacleCount;
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((aliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;
                ref EntityState e = ref entities[i];
                if ((e.Flags & EntityFlags.Climbing) != 0u) continue;
                for (int o = 0; o < obstacleCount; o++)
                    ResolveObstacle(ref e, map.Obstacles[o], geometry);
            }
        }

        private static void ClampAllToMapBounds(EntityState[] entities, uint[] aliveBitmap, in MapData map)
        {
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((aliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;
                ref EntityState e = ref entities[i];
                if (e.Pos.X < -map.HalfWidth) e.Pos.X = -map.HalfWidth;
                if (e.Pos.X > map.HalfWidth) e.Pos.X = map.HalfWidth;
                if (e.Pos.Z < -map.HalfDepth) e.Pos.Z = -map.HalfDepth;
                if (e.Pos.Z > map.HalfDepth) e.Pos.Z = map.HalfDepth;
            }
        }

        /// <summary>
        /// 活体间 XZ 圆—圆对称分离（按固定槽位升序 i &lt; j 保证确定性）：
        /// Y 区间重叠且水平距 &lt; 2 * BodyRadius 时各推开一半重叠量；圆心重合时固定沿 ±X 推开。
        /// </summary>
        private static bool ResolveEntityCollisions(EntityState[] entities, uint[] aliveBitmap, in CombatGeometry geometry)
        {
            float minDist = geometry.BodyRadius * 2f;
            if (minDist <= 0f) return false;
            float minDistSq = minDist * minDist;
            float height = geometry.HitscanHeight;
            bool separated = false;

            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((aliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;
                ref EntityState a = ref entities[i];
                if (a.Hp <= 0 || (a.Flags & EntityFlags.Climbing) != 0u) continue;

                for (int j = i + 1; j < SimConstants.MaxEntities; j++)
                {
                    if ((aliveBitmap[j >> 5] & (1u << (j & 31))) == 0u) continue;
                    ref EntityState b = ref entities[j];
                    if (b.Hp <= 0 || (b.Flags & EntityFlags.Climbing) != 0u) continue;

                    // Y 区间重叠闸（从头顶跳越时不碰撞）
                    if (a.Pos.Y >= b.Pos.Y + height || b.Pos.Y >= a.Pos.Y + height) continue;

                    float dx = b.Pos.X - a.Pos.X;
                    float dz = b.Pos.Z - a.Pos.Z;
                    float d2 = SimMath.MulAdd2(dx, dx, dz, dz);
                    if (d2 >= minDistSq) continue;

                    separated = true;
                    float dist = SimMath.Sqrt(d2);
                    if (dist > 0.0000001f)
                    {
                        float halfPush = (minDist - dist) * 0.5f;
                        float inv = halfPush / dist;
                        float px = dx * inv;
                        float pz = dz * inv;
                        a.Pos.X -= px;
                        a.Pos.Z -= pz;
                        b.Pos.X += px;
                        b.Pos.Z += pz;
                    }
                    else
                    {
                        float halfMin = minDist * 0.5f;
                        a.Pos.X -= halfMin;
                        b.Pos.X += halfMin;
                    }
                }
            }

            return separated;
        }

        /// <summary>单个实体 × 单个障碍的 XZ 去穿插。y 区间闸先判（悬空/贴顶不碰撞）；
        /// 圆/盒分派走 switch——LiteSim 禁 == 比较（R3），枚举判别同房内惯例（RoomRuntime.Execute 同款）。</summary>
        private static void ResolveObstacle(ref EntityState e, in MapObstacle ob, in CombatGeometry geometry)
        {
            float bodyTop = e.Pos.Y + geometry.HitscanHeight;
            float obTop = ob.Center.Y + ob.Height;
            if (e.Pos.Y >= obTop || bodyTop <= ob.Center.Y) return;

            float r = geometry.BodyRadius;

            switch (ob.Kind)
            {
                case MapObstacleKind.Circle:
                {
                    float dx = e.Pos.X - ob.Center.X;
                    float dz = e.Pos.Z - ob.Center.Z;
                    float minDist = ob.Radius + r;
                    float d2 = SimMath.MulAdd2(dx, dx, dz, dz);
                    if (d2 >= minDist * minDist) return;            // 分离

                    float dist = SimMath.Sqrt(d2);
                    if (dist > 0.0000001f)
                    {
                        float scale = minDist / dist;              // 一步推到圆面（方向 = 障碍圆心 → 实体）
                        e.Pos.X = ob.Center.X + dx * scale;
                        e.Pos.Z = ob.Center.Z + dz * scale;
                    }
                    else
                    {
                        e.Pos.X = ob.Center.X + minDist;           // 圆心重合：确定性兜底，沿 +X 推出
                    }
                    return;
                }
                default:
                {
                    // Box：最近点法（盒外 → 沿法线推出到面外 r；盒内 → 最浅轴推出，X 优先固定 tie-break）
                    float px = SimMath.Clamp(e.Pos.X, ob.Center.X - ob.HalfX, ob.Center.X + ob.HalfX);
                    float pz = SimMath.Clamp(e.Pos.Z, ob.Center.Z - ob.HalfZ, ob.Center.Z + ob.HalfZ);
                    float dx2 = e.Pos.X - px;
                    float dz2 = e.Pos.Z - pz;
                    float d2b = SimMath.MulAdd2(dx2, dx2, dz2, dz2);
                    if (d2b >= r * r) return;                      // 与盒分离

                    if (d2b > 0f)
                    {
                        float dist = SimMath.Sqrt(d2b);
                        float scale = r / dist;
                        e.Pos.X = px + dx2 * scale;                 // 推到最近点外沿身位半径
                        e.Pos.Z = pz + dz2 * scale;
                        return;
                    }

                    // 中心在盒内：最浅穿透轴推出（相等时走 X——固定裁决，不得引入运行时差异）
                    float overlapX = ob.HalfX - SimMath.Abs(e.Pos.X - ob.Center.X);
                    float overlapZ = ob.HalfZ - SimMath.Abs(e.Pos.Z - ob.Center.Z);
                    if (overlapX <= overlapZ)
                    {
                        e.Pos.X = ob.Center.X + (e.Pos.X >= ob.Center.X ? ob.HalfX + r : -(ob.HalfX + r));
                    }
                    else
                    {
                        e.Pos.Z = ob.Center.Z + (e.Pos.Z >= ob.Center.Z ? ob.HalfZ + r : -(ob.HalfZ + r));
                    }
                    return;
                }
            }
        }
    }
}
