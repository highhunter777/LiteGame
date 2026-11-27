using LiteSim.Pipeline;
using System;

namespace LiteSim.Match
{
    /// <summary>FFA 房间规则。服务器模板装配一次，运行态随 Match 公共快照下发。</summary>
    public readonly struct MatchRules
    {
        public const int DefaultWarmupFrames = 15 * SimConstants.TickRate;
        public const int DefaultLoadoutWindowFrames = 10 * SimConstants.TickRate;

        public readonly int DurationFrames;
        public readonly int KillLimit;
        public readonly int RespawnDelayFrames;
        public readonly int SpawnProtectionFrames;
        public readonly int WarmupFrames;
        public readonly int LoadoutWindowFrames;

        public MatchRules(int durationFrames, int killLimit, int respawnDelayFrames, int spawnProtectionFrames,
            int warmupFrames = 0, int loadoutWindowFrames = 0)
        {
            if (durationFrames < 0 || durationFrames > int.MaxValue / 2)
                throw new ArgumentOutOfRangeException(nameof(durationFrames));
            if (killLimit < 0) throw new ArgumentOutOfRangeException(nameof(killLimit));
            if (respawnDelayFrames < 1 || respawnDelayFrames > int.MaxValue / 2)
                throw new ArgumentOutOfRangeException(nameof(respawnDelayFrames));
            if (spawnProtectionFrames < 0 || spawnProtectionFrames > int.MaxValue / 2)
                throw new ArgumentOutOfRangeException(nameof(spawnProtectionFrames));
            if (warmupFrames < 0 || warmupFrames > int.MaxValue / 2)
                throw new ArgumentOutOfRangeException(nameof(warmupFrames));
            if (loadoutWindowFrames < 0 || loadoutWindowFrames > int.MaxValue / 2)
                throw new ArgumentOutOfRangeException(nameof(loadoutWindowFrames));
            DurationFrames = durationFrames;
            KillLimit = killLimit;
            RespawnDelayFrames = respawnDelayFrames;
            SpawnProtectionFrames = spawnProtectionFrames;
            WarmupFrames = warmupFrames;
            LoadoutWindowFrames = loadoutWindowFrames;
        }

        public static MatchRules Default => new MatchRules(3 * 60 * SimConstants.TickRate, 20,
            3 * SimConstants.TickRate, 2 * SimConstants.TickRate,
            DefaultWarmupFrames, DefaultLoadoutWindowFrames);
    }

    public static class MatchPhase
    {
        public const int Unmanaged = 0;
        public const int Running = 1;
        public const int Finished = 2;
        public const int Warmup = 3;

        /// <summary>对局活跃期（热身或正式进行中——允许伤害、击杀登记与复活）。</summary>
        public static bool IsActive(int phase) => phase == Running || phase == Warmup; // lint-allow R3（整数阶段）
    }

    public enum MatchEndReason
    {
        None = 0,
        TimeLimit = 1,
        KillLimit = 2,
        External = 3,
    }
}
