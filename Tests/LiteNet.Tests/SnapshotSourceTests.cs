using LiteMath;
using LiteSync.Pipeline;
using LiteGame.Battle.Simulation.Prediction.Logic;
using LiteSync.Aoi;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Input;
using LiteSim.Pipeline;
using LiteSim.Determinism;
using LiteSim.Map;
using System;
using System.Collections.Generic;
using LiteProtocol;
using LiteSync.Snapshot;
using LiteSim;
using Xunit;
using LiteSim.Match;
using LiteSim.World;

namespace LiteNet.Tests
{
    /// <summary>
    /// 二进制差分快照载波用例：首帧全量 / 增量重建 == 权威态 / 静止增量趋零 / 活体变化转全量 / 全量兜底 / AOI / 分配器重建 / 私有面隔离。
    /// </summary>
    public sealed class SnapshotSourceTests
    {
        private static WorldState BuildWorld(out MapData map)
        {
            map = new MapData { GroundY = 0f, HalfWidth = 50f, HalfDepth = 50f };
            map.SpawnPoints[0] = new SimVector3(-10f, 0f, 0f);
            map.SpawnPoints[1] = new SimVector3(10f, 0f, 0f);
            map.SpawnPointCount = 2;

            var s = new WorldState { Frame = 1, RngState = 0x1234UL };
            s.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = map.SpawnPoints[0] }, out _);
            s.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = map.SpawnPoints[1] }, out _);
            return s;
        }

        private static WorldState Mirror() => new WorldState();

        private static readonly SimInputFrame[] NoInput = { new SimInputFrame(), new SimInputFrame() };

        private static SimInputFrame[] Move(WorldState state, int playerId, float moveX)
        {
            var inputs = new SimInputFrame[2];
            inputs[playerId] = new SimInputFrame { EntityId = state.Entities[playerId].Id, MoveX = moveX };
            return inputs;
        }

        private static byte[] CopySegment(ArraySegment<byte> seg)
        {
            var copy = new byte[seg.Count];
            Buffer.BlockCopy(seg.Array, seg.Offset, copy, 0, seg.Count);
            return copy;
        }

        [Fact]
        public void 首次构建_必为全量_且槽位数等于活体数()
        {
            var state = BuildWorld(out _);
            var enc = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();

            enc.BeginFrame(state.Frame, in state);
            var seg = enc.EncodeForClient(state.Frame, state, ackInput: 0, clientAckSnapshotFrame: 0,
                SimVector3.Zero, 0f, 0L, vis);

            Assert.True(BinarySnapshotDecoder.TryPeekHeader(seg, out var hdr));
            Assert.True(hdr.IsFull);
            Assert.Equal(state.AliveCount(), enc.LastSlotCount);
            Assert.Equal(SimChecksum.ComputePublicChecksum(state), hdr.Checksum);
        }

        [Fact]
        public void 增量重建_每帧套用后与权威checksum一致()
        {
            var state = BuildWorld(out MapData map);
            var mirror = Mirror();
            var pump = new FramePump();

            pump.Step(1, state, map, Move(state, 0, 1f), CombatConfig.Default, WeaponCatalog.Default);

            var current = new SimInputFrame[2];
            foreach (float radius in new[] { 0f, AoiConfig.Default.Radius })
            {
                var enc = new BinarySnapshotEncoder();
                var vis = new ClientVisibilityHistory();
                var dec = new BinarySnapshotDecoder();
                int ack = 0;

                enc.BeginFrame(state.Frame, in state);
                var first = enc.EncodeForClient(state.Frame, state, 0, ack, state.Entities[0].Pos, radius, 0L, vis, forceFull: true);
                Assert.True(dec.TryDecodeAndApply(first, mirror, out var firstHdr, null, null, out _));
                ack = firstHdr.Frame;

                for (int i = 0; i < 8; i++)
                {
                    current[0] = default; current[1] = default;
                    current[i % 2] = new SimInputFrame { EntityId = state.Entities[i % 2].Id, MoveX = i % 3 == 0 ? -1f : 1f };
                    pump.Step(1, state, map, current, CombatConfig.Default, WeaponCatalog.Default);

                    enc.BeginFrame(state.Frame, in state);
                    var seg = enc.EncodeForClient(state.Frame, state, 0, ack, state.Entities[0].Pos, radius, 0L, vis, forceFull: false);
                    Assert.True(dec.TryDecodeAndApply(seg, mirror, out var hdr, null, null, out _));
                    ack = hdr.Frame;

                    if (hdr.IsFull)
                        Assert.Equal(SimChecksum.ComputePublicChecksum(state), hdr.Checksum);
                    Assert.Equal(state.Frame, mirror.Frame);

                    Assert.Equal(state.AliveCount(), mirror.AliveCount());
                    for (int s = 0; s < SimConstants.MaxEntities; s++)
                    {
                        if (!state.IsAlive(s) || !mirror.IsAlive(s)) continue;
                        Assert.Equal(BitConverter.SingleToInt32Bits(state.Entities[s].Pos.X), BitConverter.SingleToInt32Bits(mirror.Entities[s].Pos.X));
                        Assert.Equal(BitConverter.SingleToInt32Bits(state.Entities[s].Pos.Z), BitConverter.SingleToInt32Bits(mirror.Entities[s].Pos.Z));
                        Assert.Equal(BitConverter.SingleToInt32Bits(state.Entities[s].Vel.X), BitConverter.SingleToInt32Bits(mirror.Entities[s].Vel.X));
                        Assert.Equal(BitConverter.SingleToInt32Bits(state.Entities[s].Yaw), BitConverter.SingleToInt32Bits(mirror.Entities[s].Yaw));
                        Assert.Equal(state.Entities[s].Hp, mirror.Entities[s].Hp);
                    }
                }
            }
        }

        [Fact]
        public void AOI裁剪时_未可见槽位不更新但可见槽位逐位准确()
        {
            var state = BuildWorld(out MapData map);
            var enc = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();
            var dec = new BinarySnapshotDecoder();
            var mirror = Mirror();
            var pump = new FramePump();

            enc.BeginFrame(state.Frame, in state);
            var first = enc.EncodeForClient(state.Frame, state, 0, 0, state.Entities[0].Pos, AoiConfig.Default.Radius, 0L, vis, forceFull: true);
            Assert.True(dec.TryDecodeAndApply(first, mirror, out var firstHdr, null, null, out _));
            int ack = firstHdr.Frame;

            state.Entities[1].Pos = new SimVector3(45f, 0f, 0f);
            for (int i = 0; i < 5; i++)
                pump.Step(1, state, map, Move(state, 1, 1f), CombatConfig.Default, WeaponCatalog.Default);

            // p0 稍微动一下进入增量集，p1 在 30m 外应被 AOI 裁掉
            state.Entities[0].Shield = 15;
            enc.BeginFrame(state.Frame, in state);
            var seg = enc.EncodeForClient(state.Frame, state, 0, ack, state.Entities[0].Pos, AoiConfig.Default.Radius, 0L, vis, forceFull: false);
            var slots = new int[SimConstants.MaxEntities];
            var chks = new uint[SimConstants.MaxEntities];
            Assert.True(dec.TryDecodeAndApply(seg, mirror, out var hdr, slots, chks, out int count));

            bool p0Visible = false;
            for (int i = 0; i < count; i++) if (slots[i] == 0) p0Visible = true;
            Assert.True(p0Visible, "视点自身必须可见（不漏发）");
            Assert.True(count < state.AliveCount() || hdr.IsFull,
                $"远离的实体应被 AOI 裁掉（slots={count} alive={state.AliveCount()} full={hdr.IsFull}）");

            enc.BeginFrame(state.Frame + 1, in state);
            var all = enc.EncodeForClient(state.Frame + 1, state, 0, ack, state.Entities[0].Pos, 0f, 0L, vis, forceFull: true);
            Assert.True(dec.TryDecodeAndApply(all, mirror, out _, slots, chks, out int allCount));
            Assert.Equal(state.AliveCount(), allCount);
        }

        [Fact]
        public void 全量帧不裁AOI_首帧与周期全量都带视野外实体_增量仍按可见裁剪()
        {
            var state = BuildWorld(out _);
            var enc = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();
            var dec = new BinarySnapshotDecoder();
            var mirror = Mirror();
            var slots = new int[SimConstants.MaxEntities];
            var chks = new uint[SimConstants.MaxEntities];

            state.Entities[1].Pos = new SimVector3(45f, 0f, 0f);
            SimVector3 viewer = state.Entities[0].Pos;

            enc.BeginFrame(state.Frame, in state);
            var first = enc.EncodeForClient(state.Frame, state, 0, 0, viewer, AoiConfig.Default.Radius, 0L, vis);
            Assert.True(dec.TryDecodeAndApply(first, mirror, out var firstHdr, slots, chks, out int firstCount));
            Assert.True(firstHdr.IsFull);
            Assert.Equal(state.AliveCount(), firstCount);

            state.Frame++;
            enc.BeginFrame(state.Frame, in state);
            var cycle = enc.EncodeForClient(state.Frame, state, 0, firstHdr.Frame, viewer, AoiConfig.Default.Radius, 0L, vis, forceFull: true);
            Assert.True(dec.TryDecodeAndApply(cycle, mirror, out var cycleHdr, slots, chks, out int cycleCount));
            Assert.True(cycleHdr.IsFull);
            Assert.Equal(state.AliveCount(), cycleCount);

            state.Frame++;
            state.Entities[0].Shield = 11;
            enc.BeginFrame(state.Frame, in state);
            var delta = enc.EncodeForClient(state.Frame, state, 0, cycleHdr.Frame, viewer, AoiConfig.Default.Radius, 0L, vis, forceFull: false);
            Assert.True(dec.TryDecodeAndApply(delta, mirror, out var deltaHdr, slots, chks, out int deltaCount));
            Assert.False(deltaHdr.IsFull);
            Assert.Equal(1, deltaCount);
            Assert.Equal(0, slots[0]);
        }

        [Fact]
        public void 和解采纳镜像时_AOI外实体不被误杀()
        {
            var state = BuildWorld(out MapData map);
            state.Entities[1].Pos = new SimVector3(45f, 0f, 0f);

            byte[] full = BinarySnapshotEncoder.EncodeFullCopy(state.Frame, state, 0, 0L);
            var mirror = Mirror();
            var dec = new BinarySnapshotDecoder();
            Assert.True(dec.TryDecodeAndApply(new ArraySegment<byte>(full), mirror, out var hdr, null, null, out _));
            Assert.True(hdr.IsFull);
            Assert.Equal(2, mirror.AliveCount());

            var local = new WorldState { Frame = state.Frame, RngState = state.RngState };
            local.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = new SimVector3(-10f, 0f, 0f) }, out _);
            local.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = new SimVector3(10f, 0f, 0f) }, out _);
            var rollback = new RollbackSim(local, map, NoInput, CombatConfig.Default, WeaponCatalog.Default);

            rollback.OnRealInput(state.Frame + 1, Move(rollback.State, 0, 1f));
            rollback.Tick(1f / 60f);
            bool reconciled = rollback.OnAuthoritativeSnapshot(state.Frame, mirror, hdr.Checksum);
            Assert.True(reconciled, "预测超前权威帧 → 必和解");

            Assert.True(rollback.State.IsAlive(1));
            Assert.Equal(45f, rollback.State.Entities[1].Pos.X, 3);
        }

        [Fact]
        public void 静止场景_增量趋零()
        {
            var state = BuildWorld(out MapData map);
            var enc = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();
            var pump = new FramePump();

            enc.BeginFrame(state.Frame, in state);
            enc.EncodeForClient(state.Frame, state, 0, 0, SimVector3.Zero, 0f, 0L, vis, forceFull: true);
            int ack = state.Frame;

            for (int i = 0; i < 3; i++)
            {
                pump.Step(1, state, map, NoInput, CombatConfig.Default, WeaponCatalog.Default);
                enc.BeginFrame(state.Frame, in state);
                enc.EncodeForClient(state.Frame, state, 0, ack, SimVector3.Zero, 0f, 0L, vis, forceFull: false);
                ack = state.Frame;
            }
            Assert.Equal(0, enc.LastDeltaCount);
            Assert.Equal(4, state.Frame);

            var both = new SimInputFrame[2];
            both[0] = new SimInputFrame { EntityId = state.Entities[0].Id, MoveX = 1f };
            both[1] = new SimInputFrame { EntityId = state.Entities[1].Id, MoveX = -1f };
            pump.Step(1, state, map, both, CombatConfig.Default, WeaponCatalog.Default);
            enc.BeginFrame(state.Frame, in state);
            enc.EncodeForClient(state.Frame, state, 0, ack, SimVector3.Zero, 0f, 0L, vis, forceFull: false);
            Assert.Equal(2, enc.LastDeltaCount);
        }

        [Fact]
        public void 活体集合变化_自动转全量()
        {
            var state = BuildWorld(out MapData map);
            var enc = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();
            var pump = new FramePump();

            enc.BeginFrame(state.Frame, in state);
            enc.EncodeForClient(state.Frame, state, 0, 0, SimVector3.Zero, 0f, 0L, vis, forceFull: true);
            int ack = state.Frame;
            Assert.Equal(2, state.AliveCount());

            state.Despawn(state.Entities[1].Id);
            pump.Step(1, state, map, NoInput, CombatConfig.Default, WeaponCatalog.Default);
            enc.BeginFrame(state.Frame, in state);
            var seg = enc.EncodeForClient(state.Frame, state, 0, ack, SimVector3.Zero, 0f, 0L, vis, forceFull: false);
            Assert.True(BinarySnapshotDecoder.TryPeekHeader(seg, out var hdr));
            Assert.True(hdr.IsFull, "活体集合变化后必须转全量");
            Assert.Equal(1, enc.LastSlotCount);
            ack = state.Frame;

            state.Spawn(new EntityState { Hp = 50, Pos = new SimVector3(3f, 0f, 3f) }, out _);
            pump.Step(1, state, map, NoInput, CombatConfig.Default, WeaponCatalog.Default);
            enc.BeginFrame(state.Frame, in state);
            seg = enc.EncodeForClient(state.Frame, state, 0, ack, SimVector3.Zero, 0f, 0L, vis, forceFull: false);
            Assert.True(BinarySnapshotDecoder.TryPeekHeader(seg, out hdr));
            Assert.True(hdr.IsFull, "新生成实体后必须转全量");
            Assert.Equal(2, enc.LastSlotCount);
        }

        [Fact]
        public void 全量兜底判据_ack落后与周期()
        {
            var state = BuildWorld(out _);
            var enc = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();

            enc.BeginFrame(state.Frame, in state);
            var seg = enc.EncodeForClient(state.Frame, state, ackInput: 1, clientAckSnapshotFrame: 0, SimVector3.Zero, 0f, 0L, vis);
            Assert.True(BinarySnapshotDecoder.TryPeekHeader(seg, out var hdr));
            Assert.Equal(1, hdr.AckInput);

            Assert.True(enc.NeedsFull(enc.LastBroadcastFrame - ProtocolConstants.FullResendAckLagFrames - 1),
                "ack 落后超阈值应触发全量");
            Assert.False(enc.NeedsFull(enc.LastBroadcastFrame - 1), "ack 紧跟不应触发全量");
        }

        [Fact]
        public void AOI_关闭全可见_开启按格裁剪且自己必在()
        {
            var state = BuildWorld(out _);
            state.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = new SimVector3(45f, 0f, 45f) }, out int farSlot);

            var visible = new List<int>();
            var aoi = new AoiFilter(AoiConfig.Default);
            SimVector3 viewer = state.Entities[0].Pos;

            aoi.CollectVisible(in state, viewer, radius: 0f, visible);
            Assert.Equal(state.AliveCount(), visible.Count);

            visible.Clear();
            aoi.CollectVisible(in state, viewer, radius: AoiConfig.Default.Radius, visible);
            Assert.Contains(0, visible);
            Assert.DoesNotContain(farSlot, visible);
            Assert.True(visible.Count < state.AliveCount());
            Assert.Equal(state.AliveCount(), visible.Count + 1);
        }

        [Fact]
        public void 快照重建后_镜像分配器不与权威Id撞车()
        {
            var state = BuildWorld(out _);
            var mirror = Mirror();
            var dec = new BinarySnapshotDecoder();

            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(state.Frame, state, 0, 0L);
            Assert.True(dec.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out _, null, null, out _));

            long newId = mirror.Spawn(new EntityState { Hp = 10, Pos = new SimVector3(1f, 0f, 1f) }, out _);
            Assert.NotEqual(state.Entities[0].Id, newId);
            Assert.NotEqual(state.Entities[1].Id, newId);
        }

        [Fact]
        public void 私有面_只附本人_比赛状态层随每份快照()
        {
            var state = BuildWorld(out _);
            var enc = new BinarySnapshotEncoder();
            var visA = new ClientVisibilityHistory();
            var visB = new ClientVisibilityHistory();
            var visBare = new ClientVisibilityHistory();

            state.Weapons[0 * SimConstants.WeaponSlotsPerEntity].MagAmmo = 30;
            state.Weapons[1 * SimConstants.WeaponSlotsPerEntity].MagAmmo = 8;
            state.Actions[1 * SimConstants.ActionSlotsPerEntity + 2].CooldownEnd = 600;
            state.MatchBag[1 * SimConstants.MatchBagSlotsPerEntity + 3].ItemDefId = 701;
            state.Match = new MatchState { Phase = 1, Timer = 10800, Round = 1 };

            long idA = state.Entities[0].Id;
            long idB = state.Entities[1].Id;

            enc.BeginFrame(state.Frame, in state);
            byte[] rawA = CopySegment(enc.EncodeForClient(state.Frame, state, 0, 0, state.Entities[0].Pos, AoiConfig.Default.Radius, idA, visA));
            byte[] rawB = CopySegment(enc.EncodeForClient(state.Frame, state, 0, 0, state.Entities[1].Pos, AoiConfig.Default.Radius, idB, visB));
            byte[] rawBare = CopySegment(enc.EncodeForClient(state.Frame, state, 0, 0, state.Entities[0].Pos, AoiConfig.Default.Radius, 0L, visBare));

            var decA = new BinarySnapshotDecoder(); var mirA = Mirror();
            var decB = new BinarySnapshotDecoder(); var mirB = Mirror();
            var decBare = new BinarySnapshotDecoder(); var mirBare = Mirror();

            Assert.True(decA.TryDecodeAndApply(new ArraySegment<byte>(rawA), mirA, out var hdrA, null, null, out _));
            Assert.True(decB.TryDecodeAndApply(new ArraySegment<byte>(rawB), mirB, out var hdrB, null, null, out _));
            Assert.True(decBare.TryDecodeAndApply(new ArraySegment<byte>(rawBare), mirBare, out var hdrBare, null, null, out _));

            Assert.Equal(1, mirA.Match.Phase);
            Assert.Equal(10800, mirA.Match.Timer);
            Assert.Equal(1, mirB.Match.Round);

            Assert.True(hdrA.HasPrivateState);
            Assert.Equal(30, mirA.Weapons[0].MagAmmo);
            Assert.Equal(0, mirA.Actions[1 * SimConstants.ActionSlotsPerEntity + 2].CooldownEnd);
            Assert.Equal(0, mirA.MatchBag[1 * SimConstants.MatchBagSlotsPerEntity + 3].ItemDefId);

            Assert.True(hdrB.HasPrivateState);
            Assert.Equal(8, mirB.Weapons[1 * SimConstants.WeaponSlotsPerEntity].MagAmmo);
            Assert.Equal(600, mirB.Actions[1 * SimConstants.ActionSlotsPerEntity + 2].CooldownEnd);
            Assert.Equal(701, mirB.MatchBag[1 * SimConstants.MatchBagSlotsPerEntity + 3].ItemDefId);

            Assert.False(hdrBare.HasPrivateState);
        }

        [Fact]
        public void 视野外实体变化_增量不触发和解_视野内差异仍和解()
        {
            var state = BuildWorld(out MapData map);
            var enc = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();
            var dec = new BinarySnapshotDecoder();
            var pump = new FramePump();

            state.Entities[1].Pos = new SimVector3(45f, 0f, 0f);

            var mirror = Mirror();
            enc.BeginFrame(state.Frame, in state);
            var first = enc.EncodeForClient(state.Frame, state, 0, 0, state.Entities[0].Pos, AoiConfig.Default.Radius, 0L, vis, forceFull: true);
            Assert.True(dec.TryDecodeAndApply(first, mirror, out var firstHdr, null, null, out _));
            int ack = firstHdr.Frame;

            var local = new WorldState { Frame = state.Frame, RngState = state.RngState };
            local.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = state.Entities[0].Pos }, out _);
            local.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = state.Entities[1].Pos }, out _);
            var rollback = new RollbackSim(local, map, NoInput, CombatConfig.Default, WeaponCatalog.Default);

            var slotBuf = new int[SimConstants.MaxEntities];
            var chkBuf = new uint[SimConstants.MaxEntities];
            bool Reconcile(ArraySegment<byte> seg, out BinarySnapshotHeader hdr, out int count)
            {
                Assert.True(dec.TryDecodeAndApply(seg, mirror, out hdr, slotBuf, chkBuf, out count));
                if (hdr.IsFull) return rollback.OnAuthoritativeSnapshot(hdr.Frame, mirror, hdr.Checksum);
                var info = new ReconcileFrameInfo(false, 0u, hdr.Checksum, hdr.MatchChecksum,
                    count, slotBuf, chkBuf);
                bool rec = rollback.OnAuthoritativeSnapshot(hdr.Frame, mirror, in info);
                if (!rec) BinarySnapshotCodec.CopyPrivateAndMatch(mirror, rollback.State, 0L);
                return rec;
            }

            for (int i = 0; i < 6; i++)
            {
                pump.Step(1, state, map, Move(state, 1, 1f), CombatConfig.Default, WeaponCatalog.Default);
                rollback.Tick(1f / 60f);
                enc.BeginFrame(state.Frame, in state);
                var seg = enc.EncodeForClient(state.Frame, state, 0, ack, state.Entities[0].Pos, AoiConfig.Default.Radius, 0L, vis, forceFull: false);
                bool rec = Reconcile(seg, out var hdr, out int cnt);
                ack = hdr.Frame;
                Assert.False(hdr.IsFull);
                Assert.Equal(0, cnt);
                Assert.False(rec, "视野外变化不得触发和解（P2-A 根因）");
            }

            pump.Step(1, state, map, Move(state, 0, 1f), CombatConfig.Default, WeaponCatalog.Default);
            rollback.Tick(1f / 60f);
            enc.BeginFrame(state.Frame, in state);
            var inView = enc.EncodeForClient(state.Frame, state, 0, ack, state.Entities[0].Pos, AoiConfig.Default.Radius, 0L, vis, forceFull: false);
            bool inViewRec = Reconcile(inView, out var inViewHdr, out int inViewCnt);
            Assert.False(inViewHdr.IsFull);
            Assert.True(inViewCnt >= 1);
            Assert.True(inViewRec, "视野内差异仍应和解");
            Assert.Equal(BitConverter.SingleToInt32Bits(state.Entities[0].Pos.X),
                BitConverter.SingleToInt32Bits(rollback.State.Entities[0].Pos.X));
        }
    }
}
