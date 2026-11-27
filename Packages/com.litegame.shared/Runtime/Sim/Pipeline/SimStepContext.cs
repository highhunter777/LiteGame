using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Weapon;

namespace LiteSim.Pipeline
{
    /// <summary>
    /// 栈上只读帧上下文（零堆分配）：收口 <see cref="SimStep"/> 与所有系统的参数列表。
    /// 后续扩展技能表、状态表时只需追加只读字段，不破坏任何既有系统签名。
    /// </summary>
    public readonly ref struct SimStepContext
    {
        public readonly MapData Map;
        public readonly SimInputFrame[] Inputs;
        public readonly CombatConfig Combat;
        public readonly WeaponCatalog Weapons;
        public readonly ModePolicy Mode;
        public readonly MatchTestRules TestRules;
        public readonly bool AdvanceMatch;
        public readonly bool ResolveCombat;

        public SimStepContext(
            MapData map,
            SimInputFrame[] inputs,
            in CombatConfig combat,
            WeaponCatalog weapons,
            ModePolicy mode = null,
            bool advanceMatch = true,
            MatchTestRules testRules = null,
            bool resolveCombat = true)
        {
            Map = map;
            Inputs = inputs;
            Combat = combat;
            Weapons = weapons;
            Mode = mode ?? ModePolicies.Default;
            AdvanceMatch = advanceMatch;
            TestRules = testRules;
            ResolveCombat = resolveCombat;
        }
    }
}
