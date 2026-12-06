using LiteMath;
using LiteSim.Combat.Config;
using LiteSim.Combat.Events;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.Weapon;
using LiteSim.World;

namespace LiteSim.Combat.Shooting
{
    /// <summary>
    /// 射击判定系统（§3.3 顺序第 3 位，§3.4 hitscan）： 实体圆柱 + **静态障碍**取最近交点（几何单源 <see cref="SimRaycast"/>，与瞄准激光同源）。
    /// </summary>
    public static class ShootingSystem
    {
        /// <summary><paramref name="rules"/> = 本局测试规则（null = 无规则——沿传 WeaponSystem.TryConsumeShot）。
        /// <paramref name="resolveCombat"/> = false 时进入**预测模式**：武器消费/开火窗/Fire/ObstacleHit
        /// 与 RNG 推进照常，但不写 Damage 命令、不产 Hit/Crit 事件——客户端不能自行决定命中/伤害/
        /// 死亡（《状态同步专项设计》§6.1/§6.2，权威结果只由快照与权威反馈面驱动）。</summary>
        public static void Run(WorldState s, in MapData map, SimInputFrame[] inputs, in CombatConfig values,
            WeaponCatalog weapons, MatchTestRules rules = null, bool resolveCombat = true)
        {
            if (s.Match.Phase == MatchPhase.Finished) return; // lint-allow R3（整数阶段）

            // 每帧回缩全部活体的动态散布热度（按当前武器定制回正速率，未指定回落全局默认值）。
            if (s.SpreadBloom != null)
            {
                for (int slot = 0; slot < SimConstants.MaxEntities; slot++)
                {
                    byte b = s.SpreadBloom[slot];
                    if (b == 0) continue;
                    byte decay = WeaponSystem.IsEquipped(s, slot, weapons, out WeaponDef eqDef, out _)
                        && eqDef.BloomDecayPerFrame > 0
                        ? (byte)eqDef.BloomDecayPerFrame
                        : SimSpread.BloomDecayPerFrame;
                    s.SpreadBloom[slot] = b > decay ? (byte)(b - decay) : (byte)0;
                }
            }

            for (int i = 0; i < inputs.Length; i++)
            {
                bool wantFire = (inputs[i].Buttons & SimInputFrame.ButtonFire) != 0u;
                bool wantRight = (inputs[i].Buttons & SimInputFrame.ButtonAim) != 0u;
                if (!wantFire && !wantRight) continue;
                if (!s.TryResolve(inputs[i].EntityId, out int shooterSlot)) continue;

                ref EntityState shooter = ref s.Entities[shooterSlot];

                // 死亡射手与攀爬态不开火（Hp≤0 尸体不受操控；攀爬期间禁开火，跳跃滞空允许正常开火）
                if (shooter.Hp <= 0) continue;
                if ((shooter.Flags & EntityFlags.Climbing) != 0u) continue;

                // **武器门**（WeaponSystem 单源）：已装备实体需过"节拍 ∧ 弹匣 ∧ 非换弹/切枪 ∧ 半自动扳机"—— 拦截发生在**一切副作用之前**（不写 Fire 事件、不置开火窗、不消费 RngState）； 该帧不开火 = 整条跳过。
                bool fireFlag = (inputs[i].Buttons & SimInputFrame.ButtonFireFlag) != 0u;
                bool equipped = WeaponSystem.IsEquipped(s, shooterSlot, weapons, out WeaponDef wdef, out _);

                // 近战匕首分支：左键轻挥连击（ComboA/B，45伤，2.2m，宽扇形），右键重击突刺（75伤，2.5m，窄扇形）
                if (equipped && wdef.IsMelee)
                {
                    bool heavy = !wantFire && wantRight;
                    if (!fireFlag && !WeaponSystem.TryConsumeMelee(s, shooterSlot, s.Frame, weapons, heavy, out wdef, out _))
                        continue;
                    if (!fireFlag) shooter.InvulnerableUntilFrame = 0;
                    shooter.FireStanceFrames = wdef.ResolveFireStanceFrames(values.FireStanceFrames);
                    s.Events.Write(FrameEventKind.Fire, shooter.Id, 0L, 0, shooter.Pos);
                    if (resolveCombat && (inputs[i].Buttons & SimInputFrame.ButtonDeferHit) == 0u)
                        ResolveMeleeHit(s, in map, shooterSlot, in shooter, in inputs[i], in wdef, heavy, in values, rules);
                    continue;
                }

                if (!wantFire) continue;
                if (equipped && !fireFlag && !WeaponSystem.TryConsumeShot(s, shooterSlot, s.Frame, weapons, out wdef, rules)) continue;
                if (!fireFlag) shooter.InvulnerableUntilFrame = 0;
                float range = equipped ? wdef.Range : values.HitscanRange;
                int baseDamage = equipped ? MatchTestRules.ResolveWeaponDamage(rules, wdef.Damage) : values.BaseDamage;
                int pellets = equipped ? wdef.Pellets : 1;
                if (pellets < 1) pellets = 1;

                // 从逻辑枪口指向 AimPoint，再施加武器散布。
                var muzzle = values.Geometry.MuzzleOrigin(shooter.Pos, shooter.Yaw);

                float dx = 0f, dy = 0f, dz = 0f;
                bool hasPoint = SimMath.MulAdd3(inputs[i].AimPointX, inputs[i].AimPointX,
                    inputs[i].AimPointY, inputs[i].AimPointY,
                    inputs[i].AimPointZ, inputs[i].AimPointZ) > 0f;
                if (hasPoint)
                {
                    double ax = inputs[i].AimPointX - muzzle.X;
                    double ay = inputs[i].AimPointY - muzzle.Y;
                    double az = inputs[i].AimPointZ - muzzle.Z;
                    double len = SimMath.Sqrt((float)(ax * ax + ay * ay + az * az));
                    if (len > 1e-6)
                    {
                        float inv = (float)(1.0 / len);
                        dx = (float)ax * inv; dy = (float)ay * inv; dz = (float)az * inv;
                    }
                    else { hasPoint = false; }                     // 与枪口重合 → 无效开火
                }

                // 开火驻留窗置满（与 Fire 事件**同点**——View 侧窗口同触发同长度同刷新， 事件刷新制重置满窗、上限即窗长；限速由 InputSystem 次帧起生效——本系统在输入之后跑）。
                shooter.FireStanceFrames = equipped
                    ? wdef.ResolveFireStanceFrames(values.FireStanceFrames)
                    : (byte)values.FireStanceFrames;

                s.Events.Write(FrameEventKind.Fire, shooter.Id, 0L, 0, shooter.Pos);

                // 本发先采样击发瞬间瞄准态，栓动大狙随后立即退出瞄准/开镜（不可开镜连射）。
                bool aiming = (shooter.Flags & EntityFlags.Aiming) != 0u;
                if (equipped && wdef.BoltAction)
                    shooter.Flags &= ~EntityFlags.Aiming;

                // 无效开火（无点/与枪口重合）：窗与 Fire 事件照写（节奏/表现语义不变），不产命中
                if (!hasPoint) continue;

                // **动态散布 + 中心收束弹丸**：按武器定制腰射/首发/移动/连发热度与开镜过渡进度计算主散布角。
                byte currentBloom = s.SpreadBloom != null ? s.SpreadBloom[shooterSlot] : (byte)0;
                float adsProgress = equipped && aiming
                    ? wdef.ResolveAdsProgress(s.Internals[shooterSlot].AdsTransitionRemaining)
                    : 1f;
                float spreadDeg = equipped
                    ? SimSpread.ComputeEffectiveSpreadDegrees(in wdef, aiming, in shooter.Vel,
                        values.MoveSpeed, currentBloom, values.Geometry.HipSpreadFactor, adsProgress)
                    : 0f;
                if (s.SpreadBloom != null)
                {
                    byte bloomStep = equipped && wdef.BloomPerShot > 0 ? (byte)wdef.BloomPerShot : SimSpread.BloomStepPerShot;
                    int nextBloom = currentBloom + bloomStep;
                    s.SpreadBloom[shooterSlot] = nextBloom > 255 ? (byte)255 : (byte)nextBloom;
                }

                // **弹丸环**（pellets=1 即单弹丸原口径）：前 PelletCenterCount 颗走收束核，其余走主散布锥；
                // 弹丸序恒定（0..pellets-1）⇒ 随机流逐位确定。
                var aimDir = new SimVector3(dx, dy, dz);
                for (int p = 0; p < pellets; p++)
                {
                    float pelletSpreadDeg = equipped && p < wdef.PelletCenterCount
                        ? spreadDeg * wdef.PelletCenterSpreadRatio
                        : spreadDeg;
                    float spreadRad = pelletSpreadDeg * SimSpread.DegToRad;
                    var dir = aimDir;
                    if (spreadRad > 0f)
                    {
                        var rng = new SimRng(s.RngState);
                        float angle = rng.NextFloat01() * spreadRad;      // 偏转角：均匀 [0, spread]
                        float azimuth = rng.NextFloat01() * SimTrig.TwoPi; // 方位角：均匀 [0, 2π)
                        s.RngState = rng.State;
                        dir = SimSpread.Deflect(in aimDir, angle, azimuth);
                    }

                    // 判定单源（SimRaycast）：人形多胶囊最近者 + 障碍最近者取近——障碍更近 ⇒ 截停。
                    SimRaycast.RaycastEntities(s, shooterSlot, in muzzle,
                        in dir, range, out int hitSlot, out float hitT, out HitboxZone hitZone,
                        values.Geometry);
                    bool blockedByObstacle = SimRaycast.RaycastObstacles(map, in muzzle, in dir, range, out float obstacleT)
                        && (hitSlot < 0 || obstacleT < hitT);

                    if (hitSlot < 0 || blockedByObstacle)
                    {
                        // 着墙：该弹丸被障碍截停 → ObstacleHit 帧事件（弹孔/着墙反馈的权威产出点）。
                        if (blockedByObstacle)
                        {
                            s.Events.Write(FrameEventKind.ObstacleHit, shooter.Id, 0L, 0,
                                new SimVector3(muzzle.X + dir.X * obstacleT,
                                               muzzle.Y + dir.Y * obstacleT,
                                               muzzle.Z + dir.Z * obstacleT));
                        }

                        continue;                                     // 该弹丸未命中实体（截停/脱靶）
                    }

                    ref EntityState hit = ref s.Entities[hitSlot];
                    if (s.Frame < hit.InvulnerableUntilFrame) continue; // 保护目标挡子弹，但不产命中/伤害

                    // **命中点取三维**（沿弹丸方向）：爆头判据的输入。
                    var hitPos = new SimVector3(
                        muzzle.X + dir.X * hitT,
                        muzzle.Y + dir.Y * hitT,
                        muzzle.Z + dir.Z * hitT);

                    // 固定基础伤害（已取消随机伤害浮动）× 距离衰减 × 部位倍率（Head/Torso/Limb）。
                    bool headshot = hitZone == HitboxZone.Head;   // lint-allow R3（枚举判等，非浮点精度比较）
                    int dmg = ComputeHitDamage(equipped, in wdef, baseDamage, hitT, hitZone, values.Geometry.HeadshotDamageShift);

                    // 回溯请求只延后命中副作用；权威帧的散布/随机流仍正常推进一次。
                    if ((inputs[i].Buttons & SimInputFrame.ButtonDeferHit) != 0u) continue;
                    // 客户端预测模式：散布/伤害随机流已按上方消费（与服务端前向步进同序），但
                    // 命中/伤害/死亡是权威事实——不写命令、不产 Hit/Crit 事件（权威反馈面另行下发）。
                    if (!resolveCombat) continue;
                    s.Cmds.Write(WorldCommandKind.Damage, hit.Id, shooter.Id, dmg);
                    // 命中事件为帧内瞬态，不参与状态校验或快照。
                    s.Events.Write(headshot ? FrameEventKind.Crit : FrameEventKind.Hit,
                        hit.Id, shooter.Id, dmg, hitPos);
                }
            }
        }

        /// <summary>近战扇形挥砍判定：取近战射程与扇形角内最近且无障碍遮挡的活体目标。</summary>
        private static void ResolveMeleeHit(WorldState s, in MapData map, int shooterSlot, in EntityState shooter,
            in SimInputFrame input, in WeaponDef wdef, bool heavy, in CombatConfig values, MatchTestRules rules)
        {
            float range = heavy ? wdef.Range + 0.35f : wdef.Range;
            float maxDist = range + values.Geometry.BodyRadius;
            float maxDistSq = maxDist * maxDist;
            float minCos = heavy ? 0.65f : 0.35f;

            float fwdX = SimTrig.Cos(shooter.Yaw);
            float fwdZ = SimTrig.Sin(shooter.Yaw);
            float adx = input.AimPointX - shooter.Pos.X;
            float adz = input.AimPointZ - shooter.Pos.Z;
            float ad2 = SimMath.MulAdd2(adx, adx, adz, adz);
            if (ad2 > 0.01f)
            {
                float inv = 1f / SimMath.Sqrt(ad2);
                fwdX = adx * inv;
                fwdZ = adz * inv;
            }

            float chestH = values.Geometry.HitscanHeight * 0.6f;
            var origin = new SimVector3(shooter.Pos.X, shooter.Pos.Y + chestH, shooter.Pos.Z);

            int bestSlot = -1;
            float bestDistSq = maxDistSq + 1f;
            SimVector3 bestHitPos = default;

            for (int targetSlot = 0; targetSlot < SimConstants.MaxEntities; targetSlot++)
            {
                if (targetSlot == shooterSlot) continue; // lint-allow R3（整型槽位比较）
                if ((s.AliveBitmap[targetSlot >> 5] & (1u << (targetSlot & 31))) == 0u) continue;
                ref EntityState target = ref s.Entities[targetSlot];
                if (target.Hp <= 0 || s.Frame < target.InvulnerableUntilFrame) continue;

                float dy = target.Pos.Y - shooter.Pos.Y;
                if (dy < -1.2f || dy > values.Geometry.HitscanHeight + 0.6f) continue;

                float dx = target.Pos.X - shooter.Pos.X;
                float dz = target.Pos.Z - shooter.Pos.Z;
                float d2 = SimMath.MulAdd2(dx, dx, dz, dz);
                if (d2 > maxDistSq || d2 >= bestDistSq) continue;

                if (d2 > 0.0001f)
                {
                    float dist = SimMath.Sqrt(d2);
                    float dot = SimMath.MulAdd2(dx / dist, fwdX, dz / dist, fwdZ);
                    if (dot < minCos) continue;
                }

                float rayDistSq = SimMath.MulAdd3(dx, dx, dy, dy, dz, dz);
                if (rayDistSq > 0.0001f)
                {
                    float rayDist = SimMath.Sqrt(rayDistSq);
                    float invRayDist = 1f / rayDist;
                    var dir = new SimVector3(dx * invRayDist, dy * invRayDist, dz * invRayDist);
                    if (SimRaycast.RaycastObstacles(map, in origin, in dir, rayDist, out float obT) && obT < rayDist)
                        continue;
                }

                bestSlot = targetSlot;
                bestDistSq = d2;
                bestHitPos = new SimVector3(target.Pos.X, target.Pos.Y + chestH, target.Pos.Z);
            }

            if (bestSlot < 0) return;

            int baseDmg = MatchTestRules.ResolveWeaponDamage(rules, wdef.Damage);
            int dmg = heavy ? baseDmg * 2 : baseDmg; // 45 轻挥 / 90 重击
            ref EntityState hit = ref s.Entities[bestSlot];
            s.Cmds.Write(WorldCommandKind.Damage, hit.Id, shooter.Id, dmg);
            s.Events.Write(heavy ? FrameEventKind.Crit : FrameEventKind.Hit,
                hit.Id, shooter.Id, dmg, bestHitPos);
        }

        /// <summary>计算单弹丸命中伤害：基础伤害 × 距离线性衰减 × 部位倍率（四舍五入且正伤害保底 1）。</summary>
        private static int ComputeHitDamage(bool equipped, in WeaponDef wdef, int baseDamage,
            float hitDistance, HitboxZone hitZone, int fallbackHeadshotShift)
        {
            if (baseDamage <= 0) return 0;
            if (!equipped)
                return hitZone == HitboxZone.Head ? baseDamage << fallbackHeadshotShift : baseDamage; // lint-allow R3

            float falloffScale = 1f;
            if (wdef.FalloffEnd > wdef.FalloffStart && hitDistance > wdef.FalloffStart)
            {
                float t = (hitDistance - wdef.FalloffStart) / (wdef.FalloffEnd - wdef.FalloffStart);
                if (t > 1f) t = 1f;
                falloffScale = 1f - t * (1f - wdef.MinDamageRatio);
            }

            float zoneMult = hitZone == HitboxZone.Head // lint-allow R3（枚举判等）
                ? wdef.HeadMult
                : (hitZone == HitboxZone.Limb ? wdef.LimbMult : 1f); // lint-allow R3
            int dmg = (int)(baseDamage * falloffScale * zoneMult + 0.5f);
            return dmg < 1 ? 1 : dmg;
        }
    }
}
