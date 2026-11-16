using LiteGame.App.Diagnostics.Logging;
using LiteSim.Combat.Config;
using LiteGame.Modules.Config;
using LiteFramework.Core.Logging;
using LiteGame.Battle.Animation.Config;
using System;
using System.Collections.Generic;
using LiteFramework;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Weapons;
using LiteSim.Movement;
using cfg;
using LiteGame.Battle;

namespace LiteGame.Battle.Config
{
    /// <summary>战斗配置投影与读口发布；调用前必须完成配置候选校验。</summary>
    public sealed class BattleConfigPublisher
    {
        private readonly Func<CombatValues, CombatValues> _combatOverrides;
        public BattleConfigPublisher(Func<CombatValues, CombatValues> combatOverrides = null)
            => _combatOverrides = combatOverrides;
        public BattleStrategyProfile Strategy { get; private set; }
        public CombatValues TableCombatValues { get; private set; }
        public BattleStrategyProfile Prepare(Tables tables)
            => BattleStrategyProfileFactory.Create(tables.Tbbattlestrategy);
        public void Publish(Tables tables, BattleStrategyProfile strategy)
        {
            ApplyCombatValues(tables);
            ApplyMovementValues(tables);
            ApplyWeaponTable(tables);
            ApplyAnimationProfile(tables);
            Strategy = strategy;
        }
        /// <summary>
        /// 玩法数值装载（表 → CombatValues 并原子发布）：LiteSim 零依赖，由外部喂 primitives。
        /// 默认值须与表一致（L1 守卫）；调用前须完成配置候选校验。
        /// </summary>
        private void ApplyCombatValues(Tables tables)
        {
            CombatValues tableValues = SimConfigMapper.BuildCombatValues(tables.Tbcombatnum,
                tables.Tbmovementconfig, tables.Tbentityconfig, tables.Tbcombatgeom);
            TableCombatValues = tableValues;              // 覆写合并的源值（不含覆写——进房单点从这里出发）

            // 装载期合并口：委托由构造参数给入（产品装配为 null）；无覆写时结果与表值逐字段相同。
            CombatValues values = tableValues;
            if (_combatOverrides != null)
            {
                CombatValues merged = _combatOverrides(tableValues);
                if (!SameGeometry(merged.Geometry, tableValues.Geometry))
                    Log.Info("判定参数覆写已合并（装载期合并口；落表走 SimParamsExporter）", GameLogTags.Config);
                values = merged;
            }

            CombatConfig.Publish(values);

            Log.Info(
                $"玩法数值装载：move={values.MoveSpeed} gravity={values.Gravity} " +
                $"hitscan={values.HitscanRange} hit={values.Geometry.HitscanRadius}(表) body={values.Geometry.BodyRadius}:{values.Geometry.HitscanHeight}(表) " +
                $"dmg={values.BaseDamage}±{values.DamageSpread} hp={values.EntityHp}", GameLogTags.Config);
        }

        /// <summary>判定几何逐字段相等（只用于"覆写是否真的改了值"的诊断日志——值语义逐列比较即可）。</summary>
        private static bool SameGeometry(in CombatGeometry a, in CombatGeometry b)
            => a.BodyRadius == b.BodyRadius
               && a.HitscanHeight == b.HitscanHeight
               && a.HitscanRadius == b.HitscanRadius
               && a.HeadRatio == b.HeadRatio
               && a.HeadRadius == b.HeadRadius
               && a.MuzzleForward == b.MuzzleForward
               && a.MuzzleRight == b.MuzzleRight
               && a.MuzzleHeight == b.MuzzleHeight
               && a.HeadshotDamageShift == b.HeadshotDamageShift
               && a.HipSpreadFactor == b.HipSpreadFactor
               && a.CorpseFrames == b.CorpseFrames
               && a.HardMaxSpeed == b.HardMaxSpeed
               && a.FaceTurnRadPerSec == b.FaceTurnRadPerSec;

        /// <summary>
        /// 移动数值装载（表 → MovementValues 并发布读口）：与 ApplyCombatValues 同纪律，默认值须与表一致。
        /// 调用前须完成配置候选校验；机制消费随 Sim 系统落地接入。
        /// </summary>
        private static void ApplyMovementValues(Tables tables)
        {
            cfg.movementconfig row = tables.Tbmovementconfig.Get(1);        // 单行表固定 id=1

            MovementConfig.Publish(new MovementValues(
                row.WalkSpeed, row.RunSpeed, row.SprintSpeed, row.Acceleration, row.SprintDuration,
                row.SlideSpeed, row.SlideFriction, row.SlideTurnPenalty,
                row.AirControl, row.Gravity,
                row.JumpSpeed, row.DoubleJumpCount, row.DoubleJumpSpeed,
                row.GrappleDistance, row.GrappleSpeed, row.GrappleCooldown,
                row.BlinkDistance, row.BlinkCooldown));

            Log.Info(
                $"移动数值装载：walk={row.WalkSpeed} run={row.RunSpeed} sprint={row.SprintSpeed} " +
                $"slide={row.SlideSpeed}/{row.SlideFriction} jump={row.JumpSpeed}×{row.DoubleJumpCount + 1} " +
                $"grapple={row.GrappleDistance}/{row.GrappleSpeed} blink={row.BlinkDistance}", GameLogTags.Config);
        }

        /// <summary>武器表装载（表 → <see cref="WeaponTable"/> 实例并**原子发布读口**）：多行逐条 primitive 喂入；
        /// 击发模式字符串在装载边界翻译成 bool（Sim 不认字符串语义），槽位默认映射（<c>slot</c> 列 → id）同窗注册
        /// （切枪装备/懒装备的"槽位 → 定义"单源）。机制经参数接收实例（技术债 #1 家族）。
        /// 调用契约：配置候选校验已过（fire_mode/slot 合法性闸在前——此处不再兜底）。</summary>
        private static void ApplyWeaponTable(Tables tables)
        {
            var table = new WeaponTable();
            int count = 0;
            foreach (cfg.weapon row in tables.Tbweapon.DataList)
            {
                bool automatic = row.FireMode == WeaponConfig.FireModeAuto;
                if (table.SetRow(row.Id, row.Damage, row.Rpm, row.MagazineSize, row.ReserveAmmo, row.MaxReserveAmmo,
                        row.ReloadFrames, row.Range, row.Spread, row.Pellets, row.SwitchFrames, automatic))
                {
                    table.SetSlotDefault(row.Slot, row.Id);
                    count++;
                }
                else
                    Log.Warning($"武器表行被忽略（id 越界）：id={row.Id} {row.Name}", GameLogTags.Config);
            }
            WeaponConfig.Publish(table);   // 原子发布（客户端单世界读口；机制经参数接收——R13 纪律把守）

            if (table.TryGet(WeaponConfig.DefaultRifleId, out WeaponDef rifle))
                Log.Info($"武器表装载：{count} 行（默认步枪 dmg={rifle.Damage} rpm={rifle.Rpm} " +
                    $"mag={rifle.MagazineSize} 节拍={rifle.FireIntervalFrames}帧）", GameLogTags.Config);
        }

        /// <summary>
        /// 动画 Profile 装载（表 → AnimationProfileRow 列表并原子发布）；语义校验已在前置步骤完成。
        /// 消费方经 <see cref="AnimationProfileLoader.FromRows"/> 按模型族装配，失败炸在装配期。
        /// </summary>
        private static void ApplyAnimationProfile(Tables tables)
        {
            var rows = AnimationProfileTableMapper.ToRows(tables.Tbanimationprofile);
            AnimationProfileConfig.Publish(rows);

            var families = new HashSet<string>();
            foreach (var row in rows) families.Add(row.ModelFamily);
            Log.Info($"动画 Profile 行装载：{rows.Count} 行/{families.Count} 族（读口 AnimationProfileConfig.Rows）", GameLogTags.Config);
        }
    }
}
