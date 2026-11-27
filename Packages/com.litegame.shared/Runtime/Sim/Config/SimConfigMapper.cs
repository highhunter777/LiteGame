using LiteSim.Combat.Config;
using LiteSim.Determinism;
using System.IO;
using LiteSim;
using LiteSim.Combat;

namespace LiteSim.Config
{
    /// <summary>表到 Sim 数值的共用投影。服务端源链接同一文件，避免维护第二份映射。</summary>
    public static class SimConfigMapper
    {
        public const int DefaultRowId = 1;

        /// <summary>投影前检查必要定义，缺行或非法数值时拒绝发布。</summary>
        public static string Validate(cfg.TbCombat combat, cfg.TbMovement movement,
            cfg.TbEntity entity, cfg.TbCombatGeom geometry, cfg.TbHitbox hitbox = null)
        {
            if (combat == null || combat.GetOrDefault(DefaultRowId) == null)
                return "tbcombat 缺 id=1 行（玩法数值）";
            cfg.Combat row = combat.GetOrDefault(DefaultRowId);
            if (float.IsNaN(row.MoveSpeed) || float.IsInfinity(row.MoveSpeed) || row.MoveSpeed <= 0f)
                return "tbcombat id=1 move_speed 必须为正有限数值";
            if (float.IsNaN(row.AimMoveSpeed) || float.IsInfinity(row.AimMoveSpeed) || row.AimMoveSpeed < 0f)
                return "tbcombat id=1 aim_move_speed 必须为非负有限数值";
            // 窗长落进 EntityState.FireStanceFrames（public byte，且进公共快照/双口径 checksum/proto）——
            // 越界会在强转处静默截断，故在装载闸门 fail-fast，不让错表起得来。
            if (row.FireStanceFrames < 1 || row.FireStanceFrames > byte.MaxValue)
                return "tbcombat id=1 fire_stance_frames 必须落在 1..255（落 EntityState.FireStanceFrames 的 byte）";
            cfg.Movement move = movement?.GetOrDefault(DefaultRowId);
            if (move == null)
                return "tbmovement 缺 id=1 行（重力唯一表源）";
            if (float.IsNaN(move.Gravity) || float.IsInfinity(move.Gravity))
                return "tbmovement id=1 gravity 必须为有限数值";
            if (!Positive(move.JumpSpeed))
                return "tbmovement id=1 jump_speed 必须为正有限数值";
            if (!Finite(move.AirControl) || move.AirControl < 0f || move.AirControl > 1f)
                return "tbmovement id=1 air_control 必须落在 [0,1]";
            if (!Finite(move.StepUpHeight) || move.StepUpHeight < 0f)
                return "tbmovement id=1 step_up_height 必须为非负有限数值";
            if (!Positive(move.ClimbMinHeight) || !Positive(move.ClimbMaxHeight) || move.ClimbMaxHeight < move.ClimbMinHeight)
                return "tbmovement id=1 climb_min_height/climb_max_height 必须为正且 max >= min";
            if (!Positive(move.ClimbProbeDist) || !Positive(move.ClimbDurationSec))
                return "tbmovement id=1 climb_probe_dist/climb_duration_sec 必须为正有限数值";
            cfg.Entity definition = entity?.GetOrDefault(DefaultRowId);
            if (definition == null)
                return "tbentity 缺 id=1 行（默认角色定义）";
            if (definition.InitialHp <= 0)
                return "tbentity id=1 initial_hp 必须为正整数";
            cfg.CombatGeom geom = geometry?.GetOrDefault(DefaultRowId);
            if (geom == null)
                return "tbcombatgeom 缺 id=1 行（判定几何）";
            if (!Positive(geom.BodyRadius) || !Positive(geom.HitscanHeight) || !Positive(geom.HitscanRadius))
                return "tbcombatgeom id=1 body_radius/hitscan_height/hitscan_radius 必须为正有限数值";
            if (!Positive(geom.HeadRatio) || geom.HeadRatio > 1f || !Positive(geom.HeadRadius))
                return "tbcombatgeom id=1 head_ratio 必须落在 (0,1]，head_radius 必须为正";
            if (!Finite(geom.MuzzleFwd) || !Finite(geom.MuzzleRight) || !Finite(geom.MuzzleHeight))
                return "tbcombatgeom id=1 muzzle_fwd/right/height 必须为有限数值";
            if (!Finite(geom.HeadshotDamageShift) || geom.HeadshotDamageShift < 0f)
                return "tbcombatgeom id=1 headshot_damage_shift 必须为非负有限数值";
            if (!Positive(geom.HipSpreadFactor))
                return "tbcombatgeom id=1 hip_spread_factor 必须为正有限数值";
            if (geom.CorpseFrames < 0)
                return "tbcombatgeom id=1 corpse_frames 必须为非负整数";
            if (!Positive(geom.HardMaxSpeed) || !Positive(geom.FaceTurnRadPerSec))
                return "tbcombatgeom id=1 hard_max_speed/face_turn_rad_per_sec 必须为正有限数值";
            if (hitbox != null)
            {
                if (hitbox.DataList == null || hitbox.DataList.Count == 0)
                    return "tbhitbox 至少需要 1 颗胶囊定义";
                for (int i = 0; i < hitbox.DataList.Count; i++)
                {
                    cfg.Hitbox h = hitbox.DataList[i];
                    if (h.Zone < (int)HitboxZone.Head || h.Zone > (int)HitboxZone.Limb)
                        return $"tbhitbox id={h.Id} zone={h.Zone} 越界（须为 0=Head/1=Torso/2=Limb）";
                    if (!Finite(h.Ax) || !Finite(h.Ay) || !Finite(h.Az)
                        || !Finite(h.Bx) || !Finite(h.By) || !Finite(h.Bz) || !Positive(h.Radius))
                        return $"tbhitbox id={h.Id} 端点或半径非法";
                }
            }
            return null;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Positive(float value) => Finite(value) && value > 0f;

        /// <summary>表组合为固定对局快照。Gravity 与 EntityHp 是投影值，没有独立表列。</summary>
        public static CombatConfig BuildCombatValues(cfg.TbCombat combat, cfg.TbMovement movement,
            cfg.TbEntity entity, cfg.TbCombatGeom geometry, cfg.TbHitbox hitbox = null)
        {
            string error = Validate(combat, movement, entity, geometry, hitbox);
            if (error != null) throw new InvalidDataException(error);
            cfg.Combat row = combat.Get(DefaultRowId);
            cfg.Movement move = movement.Get(DefaultRowId);
            cfg.CombatGeom geom = geometry.Get(DefaultRowId);
            var values = new CombatGeometry(geom.BodyRadius, geom.HitscanHeight, geom.HitscanRadius,
                geom.HeadRatio, geom.HeadRadius, geom.MuzzleFwd, geom.MuzzleRight, geom.MuzzleHeight,
                geom.HeadshotDamageShift, geom.HipSpreadFactor, geom.CorpseFrames,
                geom.HardMaxSpeed, geom.FaceTurnRadPerSec);
            var moveValues = new LiteSim.Movement.MovementConfig(
                move.WalkSpeed, move.RunSpeed, move.SprintSpeed, move.Acceleration,
                move.SprintDuration, move.SlideSpeed, move.SlideFriction, move.SlideTurnPenalty,
                move.AirControl, move.Gravity, move.JumpSpeed, move.DoubleJumpCount, move.DoubleJumpSpeed,
                move.GrappleDistance, move.GrappleSpeed, move.GrappleCooldown,
                move.BlinkDistance, move.BlinkCooldown,
                move.StepUpHeight, move.ClimbMinHeight, move.ClimbMaxHeight,
                move.ClimbProbeDist, move.ClimbDurationSec);
            return new CombatConfig(row.MoveSpeed, move.Gravity, row.HitscanRange,
                row.BaseDamage, row.DamageSpread, entity.Get(DefaultRowId).InitialHp,
                row.AimMoveSpeed, row.FireStanceFrames, values, moveValues);
        }

        /// <summary>从 <c>tbhitbox</c> 表投影确定性人形多胶囊受击盒（两端共用）。</summary>
        public static HumanoidHitboxProfile BuildHitboxProfile(cfg.TbHitbox hitbox)
        {
            if (hitbox == null || hitbox.DataList == null || hitbox.DataList.Count == 0)
                return HumanoidHitboxProfile.Default;

            var capsules = new HitboxCapsule[hitbox.DataList.Count];
            for (int i = 0; i < hitbox.DataList.Count; i++)
            {
                cfg.Hitbox h = hitbox.DataList[i];
                capsules[i] = new HitboxCapsule(h.Name, (HitboxZone)h.Zone,
                    new SimVector3(h.Ax, h.Ay, h.Az),
                    new SimVector3(h.Bx, h.By, h.Bz),
                    h.Radius);
            }
            return new HumanoidHitboxProfile(capsules);
        }
    }
}
