using LiteMath;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Determinism;
using System;
using LiteSync.Snapshot;
using LiteSim;
using Xunit;
using LiteSim.Action;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteNet.Tests
{
    /// <summary>
    /// 客户端二进制快照镜像用例：全量 = 整体重建（缺席槽位判死 + 清空全部运行态）；增量 = 按 Ack-Baseline 字段差分覆盖变化槽位。
    /// </summary>
    public sealed class SnapshotReassemblerTests
    {
        private static WorldState BuildWorld()
        {
            var s = new WorldState { Frame = 1, RngState = 0x1234UL };
            s.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = new SimVector3(-10f, 0f, 0f) }, out int slotA);
            s.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = new SimVector3(10f, 0f, 0f) }, out int slotB);

            s.Entities[slotA].Shield = 60;
            s.Entities[slotA].Kills = 3;
            s.Entities[slotA].SelectedWeapon = 1;
            s.Actions[slotA * SimConstants.ActionSlotsPerEntity] = new ActionState
            {
                ActionId = 301, StartFrame = 120, Phase = ActionPhase.Windup, CastToken = 7,
            };

            s.Resources[slotA] = 42;
            s.Weapons[slotA * SimConstants.WeaponSlotsPerEntity].MagAmmo = 30;
            s.Actions[slotA * SimConstants.ActionSlotsPerEntity + 2].CooldownEnd = 600;
            s.Status[slotA * SimConstants.StatusSlotsPerEntity].EffectId = 51;
            s.MatchBag[slotA * SimConstants.MatchBagSlotsPerEntity].ItemDefId = 701;

            s.Match = new MatchState { Phase = 1, Timer = 10800, Round = 1 };
            return s;
        }

        private static long IdOf(WorldState s, int slot) => s.Entities[slot].Id;

        [Fact]
        public void 全量快照_公共战斗面主动作摘要比赛状态全量重建()
        {
            WorldState s = BuildWorld();
            long idA = IdOf(s, 0);

            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, ackInput: 0, viewerEntityId: idA);

            var mirror = new WorldState();
            var decoder = new BinarySnapshotDecoder();
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out BinarySnapshotHeader hdr, null, null, out _));
            Assert.Equal(SimChecksum.ComputePublicChecksum(s), hdr.Checksum);

            Assert.Equal(60, mirror.Entities[0].Shield);
            Assert.Equal(3, mirror.Entities[0].Kills);
            Assert.Equal(1, mirror.Entities[0].SelectedWeapon);

            ActionState active = mirror.Actions[0 * SimConstants.ActionSlotsPerEntity];
            Assert.Equal(301, active.ActionId);
            Assert.Equal(120, active.StartFrame);
            Assert.Equal(ActionPhase.Windup, active.Phase);
            Assert.Equal(0, active.CastToken);

            Assert.Equal(1, mirror.Match.Phase);
            Assert.Equal(10800, mirror.Match.Timer);
            Assert.Equal(1, mirror.Match.Round);

            Assert.Equal(42, mirror.Resources[0]);
            Assert.Equal(30, mirror.Weapons[0].MagAmmo);
            Assert.Equal(600, mirror.Actions[0 * SimConstants.ActionSlotsPerEntity + 2].CooldownEnd);
            Assert.Equal(51, mirror.Status[0].EffectId);
            Assert.Equal(701, mirror.MatchBag[0].ItemDefId);

            Assert.Equal(0, mirror.Resources[1]);
            Assert.Equal(0, mirror.Weapons[1 * SimConstants.WeaponSlotsPerEntity].MagAmmo);
        }

        [Fact]
        public void 全量快照_清空镜像残留运行态()
        {
            WorldState s = BuildWorld();
            long idA = IdOf(s, 0);

            var mirror = new WorldState();
            mirror.Entities[9] = new EntityState { Id = 123456L, Hp = 99, Shield = 77 };
            mirror.AliveBitmap[0] = 0xFFFFFFFFu;
            mirror.Resources[9] = 55;
            mirror.Weapons[9 * SimConstants.WeaponSlotsPerEntity].MagAmmo = 7;
            mirror.MatchBag[9 * SimConstants.MatchBagSlotsPerEntity].ItemDefId = 13;
            mirror.Match = new MatchState { Phase = 2, Timer = 1 };

            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, ackInput: 0, viewerEntityId: idA);
            var decoder = new BinarySnapshotDecoder();
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out _, null, null, out _));

            Assert.False(mirror.IsAlive(9));
            Assert.Equal(0, mirror.Entities[9].Hp);
            Assert.Equal(0, mirror.Resources[9]);
            Assert.Equal(0, mirror.Weapons[9 * SimConstants.WeaponSlotsPerEntity].MagAmmo);
            Assert.Equal(0, mirror.MatchBag[9 * SimConstants.MatchBagSlotsPerEntity].ItemDefId);
            Assert.Equal(s.AliveCount(), mirror.AliveCount());
            Assert.Equal(1, mirror.Match.Phase);
        }

        [Fact]
        public void 增量快照_只覆盖变化槽位_私有与比赛仍随包刷新()
        {
            WorldState s = BuildWorld();
            long idA = IdOf(s, 0);
            var encoder = new BinarySnapshotEncoder();
            var vis = new ClientVisibilityHistory();
            var decoder = new BinarySnapshotDecoder();
            var mirror = new WorldState();

            encoder.BeginFrame(s.Frame, in s);
            var fullSeg = encoder.EncodeForClient(s.Frame, s, 0, 0, SimVector3.Zero, 0f, idA, vis, forceFull: true);
            Assert.True(decoder.TryDecodeAndApply(fullSeg, mirror, out var fullHdr, null, null, out _));
            Assert.True(fullHdr.IsFull);

            int ackFrame = s.Frame;
            s.Frame++;
            s.Entities[0].Shield = 30;
            s.Weapons[0].MagAmmo = 29;
            s.Match.Timer = 10799;

            encoder.BeginFrame(s.Frame, in s);
            var deltaSeg = encoder.EncodeForClient(s.Frame, s, 0, ackFrame, SimVector3.Zero, 0f, idA, vis, forceFull: false);
            Assert.True(decoder.TryDecodeAndApply(deltaSeg, mirror, out var deltaHdr, null, null, out _));
            Assert.False(deltaHdr.IsFull);

            Assert.Equal(30, mirror.Entities[0].Shield);
            Assert.Equal(CombatConfigPort.EntityHp, mirror.Entities[1].Hp);
            Assert.Equal(29, mirror.Weapons[0].MagAmmo);
            Assert.Equal(10799, mirror.Match.Timer);
        }

        [Fact]
        public void Overlay原语_只刷私有与比赛_不动公共面()
        {
            WorldState s = BuildWorld();
            long idA = IdOf(s, 0);
            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, 0, idA);

            var mirror = new WorldState();
            var decoder = new BinarySnapshotDecoder();
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out _, null, null, out _));

            var local = new WorldState();
            local.Spawn(new EntityState { Hp = 12, Pos = new SimVector3(99f, 0f, 0f) }, out int localSlot);
            local.Entities[localSlot].Shield = 7;

            BinarySnapshotCodec.CopyPrivateAndMatch(mirror, local, idA);

            Assert.Equal(7, local.Entities[localSlot].Shield);
            Assert.Equal(12, local.Entities[localSlot].Hp);
            Assert.Equal(42, local.Resources[localSlot]);
            Assert.Equal(30, local.Weapons[localSlot * SimConstants.WeaponSlotsPerEntity].MagAmmo);
            Assert.Equal(1, local.Match.Phase);
        }
    }
}
