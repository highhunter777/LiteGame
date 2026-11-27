using LiteSim.Combat.Config;
using LiteSim.Combat.Events;
using LiteSim.Map;
using LiteSim.Pipeline;
using LiteSim.World;
namespace LiteSim.Match
{
    /// <summary>FFA 比分/整数帧时限与热身切赛。整帧伤害结算完后裁决；并列最高击杀为平局。</summary>
    public static class MatchSystem
    {
        public static void Start(WorldState s, in MatchRules rules)
        {
            // 同时验证 default(MatchRules)，防止绕过构造器装配非法规则。
            var validated = new MatchRules(rules.DurationFrames, rules.KillLimit,
                rules.RespawnDelayFrames, rules.SpawnProtectionFrames,
                rules.WarmupFrames, rules.LoadoutWindowFrames);
            bool hasWarmup = validated.WarmupFrames > 0;
            s.Match = new MatchState
            {
                Phase = hasWarmup ? MatchPhase.Warmup : MatchPhase.Running,
                Round = 1,
                Timer = hasWarmup ? validated.WarmupFrames : validated.DurationFrames,
                DurationFrames = validated.DurationFrames,
                LoadoutWindowFrames = validated.LoadoutWindowFrames,
                KillLimit = validated.KillLimit,
                RespawnDelayFrames = validated.RespawnDelayFrames,
                SpawnProtectionFrames = validated.SpawnProtectionFrames,
            };
        }

        public static void Tick(WorldState s, MapData map = null, CombatConfig? values = null, ModePolicy policy = null)
        {
            if (s.Match.Phase == MatchPhase.Warmup) // lint-allow R3（整数阶段）
            {
                if (s.Match.Timer > 0) s.Match.Timer--;
                if (s.Match.Timer <= 0)
                    EndWarmupAndStartMatch(s, map, values ?? s.Values);
                return;
            }
            if (s.Match.Phase != MatchPhase.Running) return; // lint-allow R3（整数阶段）
            ModePolicy resolved = policy ?? ModePolicies.Default;
            if (resolved.CheckEndCondition(s, out MatchEndReason reason))
                Finish(s, reason, resolved);
        }

        /// <summary>热身结束切入正式对局：清零全员 K/D、重置出生点与满血满弹（保留已选配装）、开启复活保护与首命 10s 选枪窗。</summary>
        private static void EndWarmupAndStartMatch(WorldState s, MapData map, in CombatConfig values)
        {
            s.Match.Phase = MatchPhase.Running;
            s.Match.Timer = s.Match.DurationFrames;
            s.Cmds.Clear();

            int spawnCount = map != null ? map.SpawnPointCount : 0;
            uint used = 0u;
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if (!IsPlayer(s, i)) continue;
                ref EntityState e = ref s.Entities[i];
                long id = e.Id;
                int spawnIndex = e.SpawnPointIndex;
                var pos = e.Pos;
                if (spawnCount > 0)
                {
                    spawnIndex = SpawnPointSelector.Pick(map, used,
                        SpawnPointSelector.Mix((uint)s.Frame ^ SpawnPointSelector.Mix((uint)id ^ (uint)(id >> 32))));
                    used |= 1u << spawnIndex;
                    pos = map.SpawnPoints[spawnIndex];
                }
                s.ResetCombatRuntime(i);
                s.Internals[i] = new EntityInternalState { JumpArmed = 1 };
                e = new EntityState
                {
                    Id = id,
                    Hp = values.EntityHp,
                    Kills = 0,
                    Deaths = 0,
                    Flags = EntityFlags.Player,
                    SpawnPointIndex = spawnIndex,
                    Pos = pos,
                    LifeStartFrame = s.Frame,
                    InvulnerableUntilFrame = s.Frame + s.Match.SpawnProtectionFrames,
                };
                s.Events.Write(FrameEventKind.Respawn, id, 0L, 0, e.Pos);
            }
        }

        public static void Finish(WorldState s, MatchEndReason reason, ModePolicy policy = null)
        {
            if (s.Match.Phase == MatchPhase.Finished) return; // lint-allow R3（整数阶段）
            ModePolicy resolved = policy ?? ModePolicies.Default;
            s.Match.Phase = MatchPhase.Finished;
            s.Match.EndReason = reason;
            s.Match.Timer = 0;
            s.Match.Winner = resolved.SelectWinner(s);
            s.Cmds.Clear();
        }

        public static bool IsPlayer(WorldState s, int slot) =>
            s.IsAlive(slot) && (s.Entities[slot].Flags & EntityFlags.Player) != 0u;
    }
}
