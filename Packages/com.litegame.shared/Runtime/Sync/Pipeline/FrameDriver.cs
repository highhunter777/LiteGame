using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Weapon;
using LiteSim.Pipeline;
using LiteSim.World;
using System;

namespace LiteSync.Pipeline
{
    /// <summary>
    /// 帧驱动器（《状态同步实施方案》§3.2）：累加器 + 追帧（MaxCatchUp = 5）+ 固定 dt。
    /// </summary>
    public sealed class FrameDriver
    {
        private float _accumulator;

        /// <summary>上一次 Tick 实际推进的逻辑帧数（诊断/HUD 用）。</summary>
        public int StepsLastTick { get; private set; }

        /// <summary>
        /// 本帧将推进的逻辑帧数（**纯查询**——与 <see cref="Tick"/> 同判据，不改累加器/不推帧）。
        /// </summary>
        public int PeekSteps(float realDelta)
        {
            float accumulator = _accumulator + realDelta;
            int steps = 0;
            while (steps < SimConstants.MaxCatchUp && accumulator >= SimConstants.Dt)
            {
                accumulator -= SimConstants.Dt;
                steps++;
            }
            return steps;
        }

        /// <summary>
        /// 推进逻辑帧。
        /// </summary>
        public void Tick(float realDelta, WorldState s, in MapData map, SimInputFrame[] inputs,
            in CombatConfig values, WeaponCatalog weapons, Action<WorldState> onLogicalFrame = null,
            MatchTestRules rules = null, bool resolveCombat = true)
        {
            _accumulator += realDelta;

            int steps = 0;
            while (steps < SimConstants.MaxCatchUp && _accumulator >= SimConstants.Dt)
            {
                SimStep.Step(s, map, inputs, values, weapons, rules: rules, resolveCombat: resolveCombat);

                if (onLogicalFrame != null) onLogicalFrame(s);
                s.Events.Clear(); // 消费后清空（无消费方也清——帧事件是帧内瞬态）

                _accumulator -= SimConstants.Dt;
                steps++;
            }

            // 追帧上限打满仍有积压 → 丢弃余量（防死亡螺旋；确定性不受影响——同一输入序列同一行为）
            if (_accumulator >= SimConstants.Dt) _accumulator = 0f;

            StepsLastTick = steps;
        }
    }
}
