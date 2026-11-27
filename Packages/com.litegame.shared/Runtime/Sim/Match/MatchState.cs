using LiteSim.World;

namespace LiteSim.Match
{
    /// <summary>比赛状态（room 级单实例；全字段为公共面）。</summary>
    public partial struct MatchState
    {
        [StateLayer(StateLayer.Public)]
        public int Phase;

        [StateLayer(StateLayer.Public)]
        public int Team;

        [StateLayer(StateLayer.Public)]
        public int Score;

        [StateLayer(StateLayer.Public)]
        public int Timer;

        [StateLayer(StateLayer.Public)]
        public int Round;

        [StateLayer(StateLayer.Public)]
        public long Winner;

        [StateLayer(StateLayer.Public)]
        public int KillLimit;

        [StateLayer(StateLayer.Public)]
        public int RespawnDelayFrames;

        [StateLayer(StateLayer.Public)]
        public int SpawnProtectionFrames;

        [StateLayer(StateLayer.Public, wireType: "int32")]
        public MatchEndReason EndReason;

        [StateLayer(StateLayer.Public)]
        public int DurationFrames;

        [StateLayer(StateLayer.Public)]
        public int LoadoutWindowFrames;

        /// <summary>权威侧 GM 规则位（1 = 免死 / 2 = 无限弹药；运行态开关，不进 checksum）。</summary>
        [StateLayer(StateLayer.Public, inChecksum: false)]
        public int GmFlags;
    }
}
