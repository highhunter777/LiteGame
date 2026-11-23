namespace LiteGame.App.Contracts.BattleLifecycle
{
    public enum LocalBattleRule
    {
        ShootingRange,
        Standard
    }

    public readonly struct LocalBattleRequest
    {
        public int MapId { get; }
        public LocalBattleRule Rule { get; }
        public ulong Seed { get; }
        public bool NoDeath { get; }
        public bool InfiniteAmmo { get; }
        public bool UseDevLoopback { get; }

        public LocalBattleRequest(int mapId, LocalBattleRule rule, ulong seed,
            bool noDeath = false, bool infiniteAmmo = false, bool useDevLoopback = false)
        {
            MapId = mapId;
            Rule = rule;
            Seed = seed;
            NoDeath = noDeath;
            InfiniteAmmo = infiniteAmmo;
            UseDevLoopback = useDevLoopback;
        }
    }
}
