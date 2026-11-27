using LiteSim.Combat.Config;
using LiteSim.Combat.Shooting;
using LiteSim.Combat;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Movement;
using LiteSim.Weapon;
using LiteSim.World;

namespace LiteSim.Pipeline
{
    /// <summary>
    /// Step 纯函数（《状态同步实施方案》§5.1 前提）： 固定顺序——复活 → 输入 → 移动 → 武器 → 射击 → 命令轮次/计分 → 清理 → 帧推进 → 对局裁决。
    /// </summary>
    public static class SimStep
    {
        public static void Step(WorldState s, in MapData map, SimInputFrame[] inputs, in CombatConfig values,
            WeaponCatalog weapons, bool advanceMatch = true, MatchTestRules rules = null, bool resolveCombat = true)
        {
            var ctx = new SimStepContext(map, inputs, in values, weapons, ModePolicies.Default, advanceMatch, rules, resolveCombat);
            Step(s, in ctx);
        }

        /// <summary>主步进入口：固定冻结阶段序（Respawn → Input → [Action] → Movement → Weapon → Shooting → [Projectile/Zone/Item/Status] → FlushCommands → Cleanup → Frame++ → Match）。</summary>
        public static void Step(WorldState s, in SimStepContext ctx)
        {
            if (s.Match.Phase == MatchPhase.Finished) { s.Cmds.Clear(); return; } // lint-allow R3（整数阶段）
            s.Values = ctx.Combat;
            SortInputs(ctx.Inputs);

            RespawnSystem.Run(s, in ctx.Map, in ctx.Combat);

            InputSystem.Run(s, ctx.Inputs, in ctx.Combat, ctx.Weapons);
            MovementSystem.Run(s, ctx.Inputs, in ctx.Map, in ctx.Combat);
            WeaponSystem.Run(s, ctx.Inputs, ctx.Weapons, ctx.TestRules);
            ShootingSystem.Run(s, in ctx.Map, ctx.Inputs, in ctx.Combat, ctx.Weapons, ctx.TestRules, ctx.ResolveCombat);

            FlushCommands(s, ctx.TestRules);

            CleanupSystem.Run(s);

            s.Frame++;
            if (ctx.AdvanceMatch) MatchSystem.Tick(s, ctx.Map, ctx.Combat, ctx.Mode);
        }

        /// <summary>
        /// 命令结算：固定轮次（最多 3 轮，§3.7）——每轮只消费上一轮产生的区段， 轮内产生的新命令进入下一轮窗口；轮末清空缓冲（命令是帧内瞬态，不进快照）。
        /// </summary>
        public static void FlushCommands(WorldState s, MatchTestRules rules = null)
        {
            int start = 0;
            for (int round = 0; round < 3; round++)
            {
                int end = s.Cmds.Count;
                if (end <= start) break;

                DamageSystem.Run(s, start, end, rules);
                ScoreSystem.Run(s, start, end);
                start = end;
            }
            s.Cmds.Clear();
        }

        /// <summary>就地稳定插入排序（按 EntityId 升序；零分配，R4 合规——不用 LINQ/库排序）。</summary>
        private static void SortInputs(SimInputFrame[] inputs)
        {
            for (int i = 1; i < inputs.Length; i++)
            {
                SimInputFrame key = inputs[i];
                int j = i - 1;
                while (j >= 0 && inputs[j].EntityId > key.EntityId)
                {
                    inputs[j + 1] = inputs[j];
                    j--;
                }
                inputs[j + 1] = key;
            }
        }
    }
}
