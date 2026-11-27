using LiteCodec.Snapshot;
using LiteSim.Determinism;
using LiteSim.Pipeline;
using LiteSim.World;
using LiteSim.World.Aoi;
using Xunit;

namespace LiteNet.Tests
{
    /// <summary>Ack-Baseline 字段级差分丢包自愈与活体位图变化转全量验证。</summary>
    public sealed class SnapshotStickyTests
    {
        private static WorldState TwoPlayers()
        {
            var state = new WorldState { RngState = 1UL };
            state.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(0f, 0f, 0f) }, out _);
            state.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(1f, 0f, 0f) }, out _);
            return state;
        }

        [Fact]
        public void 血量变化_丢包后仍在粘滞窗重复下发()
        {
            var state = TwoPlayers();
            var encoder = new BinarySnapshotEncoder();
            var decoder = new BinarySnapshotDecoder();
            var vis = new ClientVisibilityHistory();
            var mirror = new WorldState();
            var slots = new int[SimConstants.MaxEntities];
            var cks = new uint[SimConstants.MaxEntities];

            encoder.BeginFrame(1, in state);
            var first = encoder.EncodeForClient(1, state, 0, 0, SimVector3.Zero, AoiConfig.Default.Radius, 0L, vis, forceFull: true);
            Assert.True(decoder.TryDecodeAndApply(first, mirror, out var h1, slots, cks, out _));
            Assert.True(h1.IsFull, "首帧全量");

            // Frame 3: 血量变化但丢包（客户端 ack 停在 Frame 1）
            state.Entities[0].Hp = 40;
            encoder.BeginFrame(3, in state);
            _ = encoder.EncodeForClient(3, state, 0, 1, SimVector3.Zero, AoiConfig.Default.Radius, 0L, vis);

            // Frame 5: 血量相对 Frame 3 没变，但相对客户端已 ack 的 Frame 1 变了 -> 自动携带 Hp=40 实现丢包自愈
            encoder.BeginFrame(5, in state);
            var healed = encoder.EncodeForClient(5, state, 0, 1, SimVector3.Zero, AoiConfig.Default.Radius, 0L, vis);
            Assert.True(decoder.TryDecodeAndApply(healed, mirror, out var h5, slots, cks, out int cnt5));
            Assert.False(h5.IsFull);
            Assert.True(cnt5 > 0);
            Assert.Equal(40, mirror.Entities[0].Hp);

            // 客户端 ack Frame 5 后，无新变化则 Frame 7 携带 0 槽位
            encoder.BeginFrame(7, in state);
            var quiet = encoder.EncodeForClient(7, state, 0, 5, SimVector3.Zero, AoiConfig.Default.Radius, 0L, vis);
            Assert.True(decoder.TryDecodeAndApply(quiet, mirror, out var h7, slots, cks, out int cnt7));
            Assert.False(h7.IsFull);
            Assert.Equal(0, cnt7);
        }

        [Fact]
        public void 活体数不变但位图变化_仍转全量()
        {
            var state = TwoPlayers();
            var encoder = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();
            encoder.BeginFrame(1, in state);
            encoder.EncodeForClient(1, state, 0, 0, SimVector3.Zero, AoiConfig.Default.Radius, 0L, vis, forceFull: true);

            state.Despawn(state.Entities[0].Id);
            state.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(2f, 0f, 0f) }, out _);
            encoder.BeginFrame(3, in state);
            var snap = encoder.EncodeForClient(3, state, 0, 1, SimVector3.Zero, AoiConfig.Default.Radius, 0L, vis);

            Assert.True(BinarySnapshotDecoder.TryPeekHeader(snap, out var hdr));
            Assert.True(hdr.IsFull, "位图变化必须全量（否则客户端把缺席槽位当未变化，留下幽灵/误杀）");
        }
    }
}
