using LiteSim.Determinism;
using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteSim.Match
{
    /// <summary>
    /// 不可变玩法模式策略（无状态静态委托集合，对齐三轴解耦的 ModeId 轴）。
    /// 新增 TDM / 占点等模式只需注册新的 <see cref="ModePolicy"/> 实例，不改动 <see cref="MatchSystem"/> 主循环。
    /// </summary>
    public sealed class ModePolicy
    {
        public delegate bool CanDamageHandler(WorldState s, int attackerSlot, int targetSlot);
        public delegate bool CheckEndHandler(WorldState s, out MatchEndReason reason);
        public delegate long SelectWinnerHandler(WorldState s);

        public GameModeId ModeId { get; }
        public CanDamageHandler CanDamage { get; }
        public CheckEndHandler CheckEndCondition { get; }
        public SelectWinnerHandler SelectWinner { get; }

        public ModePolicy(
            GameModeId modeId,
            CanDamageHandler canDamage,
            CheckEndHandler checkEndCondition,
            SelectWinnerHandler selectWinner)
        {
            ModeId = modeId;
            CanDamage = canDamage;
            CheckEndCondition = checkEndCondition;
            SelectWinner = selectWinner;
        }
    }

    /// <summary>内置模式策略单源静态分派表（全枚举覆盖校验，运行期 O(1) 无分配）。</summary>
    public static class ModePolicies
    {
        public static readonly ModePolicy Deathmatch = new ModePolicy(
            modeId: GameModeId.Deathmatch,
            canDamage: AlwaysAllowDamage,
            checkEndCondition: CheckFfaEndCondition,
            selectWinner: SelectFfaWinner);

        public static readonly ModePolicy Training = new ModePolicy(
            modeId: GameModeId.Training,
            canDamage: AlwaysAllowDamage,
            checkEndCondition: NeverEnd,
            selectWinner: NoWinner);

        public static readonly StaticTable<GameModeId, ModePolicy> Table =
            StaticTable<GameModeId, ModePolicy>.CreateBuilder()
                .Register(GameModeId.Deathmatch, Deathmatch)
                .Register(GameModeId.Training, Training)
                .Build(requireExhaustive: true);

        public static ModePolicy Default => Deathmatch;

        public static ModePolicy Get(GameModeId modeId) => Table.Get(modeId);

        private static bool AlwaysAllowDamage(WorldState s, int attackerSlot, int targetSlot) => true;

        private static bool NeverEnd(WorldState s, out MatchEndReason reason)
        {
            reason = MatchEndReason.None;
            return false;
        }

        private static long NoWinner(WorldState s) => 0L;

        private static bool CheckFfaEndCondition(WorldState s, out MatchEndReason reason)
        {
            if (s.Match.KillLimit > 0)
            {
                for (int i = 0; i < SimConstants.MaxEntities; i++)
                {
                    if (MatchSystem.IsPlayer(s, i) && s.Entities[i].Kills >= s.Match.KillLimit)
                    {
                        reason = MatchEndReason.KillLimit;
                        return true;
                    }
                }
            }
            if (s.Match.Timer > 0)
            {
                s.Match.Timer--;
                if (s.Match.Timer == 0)
                {
                    reason = MatchEndReason.TimeLimit;
                    return true;
                }
            }
            reason = MatchEndReason.None;
            return false;
        }

        private static long SelectFfaWinner(WorldState s)
        {
            long winner = 0L;
            int best = -1;
            bool tied = false;
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if (!MatchSystem.IsPlayer(s, i)) continue;
                ref EntityState e = ref s.Entities[i];
                if (e.Kills > best) { best = e.Kills; winner = e.Id; tied = false; }
                else if (e.Kills == best) tied = true; // lint-allow R3（整数比分）
            }
            return tied ? 0L : winner;
        }
    }
}
