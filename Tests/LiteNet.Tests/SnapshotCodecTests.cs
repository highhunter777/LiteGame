using LiteMath;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Determinism;
using System;
using System.Collections.Generic;
using System.Reflection;
using LiteSync.Snapshot;
using LiteSim;
using Xunit;
using LiteSim.Action;
using LiteSim.Inventory;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.Status;
using LiteSim.World;

namespace LiteNet.Tests
{
    /// <summary>二进制快照编解码用例（位级一致 / 公共校验 / 反射守卫 / 私有面单源往返）。</summary>
    public class SnapshotCodecTests
    {
        private static WorldState BuildWorld()
        {
            var s = new WorldState { Frame = 1, RngState = 0x5EEDBEEF12345678UL };
            s.Spawn(new EntityState { Hp = CombatConfigPort.EntityHp, Pos = new SimVector3(0f, 0f, 0f), Yaw = 0.5f }, out int slot0);
            s.Spawn(new EntityState { Hp = 75, Pos = new SimVector3(10f, 0f, -3.25f), Vel = new SimVector3(-1.5f, 0f, 2.25f), Yaw = 3.1f, Flags = 2u }, out int slot1);

            s.Entities[slot0].Shield = 60;
            s.Entities[slot0].Kills = 3;
            s.Entities[slot0].Deaths = 1;
            s.Entities[slot0].SelectedWeapon = 1;
            s.Entities[slot1].FireStanceFrames = (byte)CombatConfigPort.FireStanceFrames;
            s.Entities[slot1].CorpseFrames = (byte)CombatConfig.Default.Geometry.CorpseFrames;
            s.Actions[slot0 * SimConstants.ActionSlotsPerEntity] = new ActionState
            {
                ActionId = 301, StartFrame = 120, Phase = ActionPhase.Active, CastToken = 7,
            };
            return s;
        }

        [Fact]
        public void SlotDelta_活体槽位往返位级一致_含公共战斗面与主动作摘要()
        {
            var s = BuildWorld();
            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, 0, 0L);

            var mirror = new WorldState();
            var decoder = new BinarySnapshotDecoder();
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out _, null, null, out _));

            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if (!s.IsAlive(i)) continue;
                ref EntityState e = ref s.Entities[i];
                ref ActionState active = ref s.Actions[i * SimConstants.ActionSlotsPerEntity];
                ref EntityState back = ref mirror.Entities[i];
                ref ActionState action = ref mirror.Actions[i * SimConstants.ActionSlotsPerEntity];

                Assert.True(mirror.IsAlive(i));
                Assert.Equal(e.Id, back.Id);
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Pos.X), BitConverter.SingleToInt32Bits(back.Pos.X));
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Pos.Y), BitConverter.SingleToInt32Bits(back.Pos.Y));
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Pos.Z), BitConverter.SingleToInt32Bits(back.Pos.Z));
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Vel.X), BitConverter.SingleToInt32Bits(back.Vel.X));
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Vel.Y), BitConverter.SingleToInt32Bits(back.Vel.Y));
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Vel.Z), BitConverter.SingleToInt32Bits(back.Vel.Z));
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Yaw), BitConverter.SingleToInt32Bits(back.Yaw));
                Assert.Equal(e.Hp, back.Hp);
                Assert.Equal(e.Flags, back.Flags);
                Assert.Equal(e.Shield, back.Shield);
                Assert.Equal(e.Kills, back.Kills);
                Assert.Equal(e.Deaths, back.Deaths);
                Assert.Equal(e.SelectedWeapon, back.SelectedWeapon);
                Assert.Equal(e.FireStanceFrames, back.FireStanceFrames);
                Assert.Equal(e.CorpseFrames, back.CorpseFrames);

                Assert.Equal(active.ActionId, action.ActionId);
                Assert.Equal(active.StartFrame, action.StartFrame);
                Assert.Equal(active.Phase, action.Phase);
                Assert.Equal(0, action.CastToken);
                Assert.Equal(0, action.CooldownEnd);
            }
        }

        [Fact]
        public void SlotDelta_逐槽公共校验_单槽折法一致_公共面变化即翻转()
        {
            var s = BuildWorld();
            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, 0, 0L);

            var mirror = new WorldState();
            var decoder = new BinarySnapshotDecoder();
            var slots = new int[SimConstants.MaxEntities];
            var chks = new uint[SimConstants.MaxEntities];
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out _, slots, chks, out int count));
            Assert.Equal(s.AliveCount(), count);

            for (int k = 0; k < count; k++)
            {
                int slot = slots[k];
                ref EntityState e = ref s.Entities[slot];
                ref ActionState active = ref s.Actions[slot * SimConstants.ActionSlotsPerEntity];
                Assert.Equal(SimChecksum.ComputeEntityPublicChecksum(in e, in active), chks[k]);
            }

            uint before = chks[0];
            s.Entities[slots[0]].Hp -= 1;
            byte[] raw2 = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, 0, 0L);
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw2), mirror, out _, slots, chks, out _));
            Assert.NotEqual(before, chks[0]);
        }

        [Fact]
        public void 全量快照_活体数与公共口径checksum与比赛状态对账()
        {
            var s = BuildWorld();
            s.Frame = 42;
            s.Spawn(new EntityState { Hp = 1, Pos = new SimVector3(20f, 0f, 10f) }, out _);
            s.Match = new MatchState { Phase = 1, Team = 0, Score = 0, Timer = 10800, Round = 1, Winner = 0 };

            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(frame: 42, state: s, ackInput: 40, viewerEntityId: 0L);
            var mirror = new WorldState();
            var decoder = new BinarySnapshotDecoder();
            var slots = new int[SimConstants.MaxEntities];
            var chks = new uint[SimConstants.MaxEntities];
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out BinarySnapshotHeader hdr, slots, chks, out int slotCount));

            Assert.True(hdr.IsFull);
            Assert.Equal(42, hdr.Frame);
            Assert.Equal(40, hdr.AckInput);
            Assert.Equal(s.AliveCount(), slotCount);
            Assert.Equal(SimChecksum.ComputePublicChecksum(s), hdr.Checksum);
            Assert.False(hdr.HasPrivateState);

            Assert.True(hdr.HasMatchDelta);
            Assert.Equal(1, mirror.Match.Phase);
            Assert.Equal(10800, mirror.Match.Timer);
            Assert.Equal(1, mirror.Match.Round);
        }

        /// <summary>
        /// **公共面字段全覆盖的 wire 往返守卫**（反射驱动，不逐字段手写）。
        /// </summary>
        [Fact]
        public void 公共面字段_逐字段wire往返_漏同步codec即红()
        {
            const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var checkedFields = new List<string>();
            var decoder = new BinarySnapshotDecoder();

            foreach (FieldInfo f in typeof(EntityState).GetFields(Instance))
            {
                if (f.GetCustomAttribute<StateLayerAttribute>()?.Layer != StateLayer.Public) continue;
                if (!f.FieldType.IsValueType) continue;
                checkedFields.Add(f.Name);

                var world = new WorldState { Frame = 1 };
                world.Spawn(new EntityState
                {
                    Hp = 100, Pos = new SimVector3(1f, 2f, 3f), Vel = new SimVector3(0.5f, 0f, -0.5f),
                    Yaw = 0.25f, Flags = 3u, Shield = 10, Kills = 2, Deaths = 1,
                    SelectedWeapon = 1, FireStanceFrames = 30, CorpseFrames = 12,
                }, out int slot);

                object boxed = world.Entities[slot];
                f.SetValue(boxed, Nudged(f, f.GetValue(boxed)));
                world.Entities[slot] = (EntityState)boxed;

                byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(world.Frame, world, 0, 0L);
                var mirror = new WorldState();
                Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out _, null, null, out _));

                object before = f.GetValue(world.Entities[slot]);
                object after = f.GetValue(mirror.Entities[slot]);
                Assert.True(SameValue(f.FieldType, before, after),
                    $"公共面字段 {f.Name} 经二进制快照往返后值变了（{before} -> {after}）——"
                    + "BinarySnapshotCodec 漏了它，客户端重建会恒为默认值");
            }

            Assert.True(checkedFields.Count >= 12, $"公共面字段数异常（{checkedFields.Count}）——标注体系可能被破坏");
        }

        private static bool SameValue(Type t, object a, object b)
        {
            if (t.Name == "SimVector3")
            {
                var va = (SimVector3)a; var vb = (SimVector3)b;
                return Bits(va.X) == Bits(vb.X) && Bits(va.Y) == Bits(vb.Y) && Bits(va.Z) == Bits(vb.Z);
            }
            if (t == typeof(float)) return Bits((float)a) == Bits((float)b);
            return Equals(a, b);
        }

        private static int Bits(float v) => BitConverter.SingleToInt32Bits(v);

        private static object Nudged(FieldInfo f, object current)
        {
            switch (current)
            {
                case long v: return v + 1000L;
                case int v: return v + 1000;
                case uint v: return v + 1000u;
                case byte v: return (byte)(v + 7);
                case float v: return v + 1.25f;
                case SimVector3 v: return new SimVector3(v.X + 1f, v.Y + 1f, v.Z + 1f);
                default: throw new InvalidOperationException("未覆盖的字段类型：" + f.FieldType.Name);
            }
        }

        [Fact]
        public void 尸体期_经wire往返后公共口径checksum不变_否则尸体期内每帧假和解()
        {
            var s = BuildWorld();
            s.Frame = 7;
            int dead = 0;
            s.Entities[dead].Hp = 0;
            s.Entities[dead].CorpseFrames = (byte)CombatConfig.Default.Geometry.CorpseFrames;

            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(frame: s.Frame, state: s, ackInput: 6, viewerEntityId: 0L);
            var mirror = new WorldState();
            var decoder = new BinarySnapshotDecoder();
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), mirror, out BinarySnapshotHeader hdr, null, null, out _));

            Assert.Equal((byte)CombatConfig.Default.Geometry.CorpseFrames, mirror.Entities[dead].CorpseFrames);
            Assert.True(mirror.IsAlive(dead));

            Assert.Equal(SimChecksum.ComputePublicChecksum(s), hdr.Checksum);
            Assert.Equal(SimChecksum.ComputePublicChecksum(mirror), hdr.Checksum);
        }

        [Fact]
        public void 私有面_打包与应用单源往返()
        {
            var s = BuildWorld();
            long id = s.Entities[0].Id;
            int slot = 0;

            s.Resources[slot] = 42;
            s.Weapons[slot * SimConstants.WeaponSlotsPerEntity + 0] = new WeaponState
            {
                WeaponDefId = 9001, MagAmmo = 30, ReserveAmmo = 90, NextFireFrame = 500,
                ReloadEndFrame = 0, EquipEndFrame = 12, State = WeaponPhase.Ready, ShotSeq = 3,
            };
            s.Weapons[slot * SimConstants.WeaponSlotsPerEntity + 1] = new WeaponState
            {
                WeaponDefId = 9002, MagAmmo = 8, ReserveAmmo = 32, State = WeaponPhase.Reloading, ReloadEndFrame = 480,
            };
            s.Actions[slot * SimConstants.ActionSlotsPerEntity + 1] = new ActionState { ActionId = 301, CooldownEnd = 600, Charges = 1 };
            s.Actions[slot * SimConstants.ActionSlotsPerEntity + 3] = new ActionState { ActionId = 305, CooldownEnd = 180, Charges = 2 };
            s.Status[slot * SimConstants.StatusSlotsPerEntity + 0] = new StatusState { EffectId = 51, EndFrame = 900, Param = 60 };
            s.MatchBag[slot * SimConstants.MatchBagSlotsPerEntity + 11] = new BagSlotState { ItemDefId = 701, Count = 3, QuickSlot = 4 };

            byte[] raw = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, 0, id);
            var dst = new WorldState();
            var decoder = new BinarySnapshotDecoder();
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(raw), dst, out BinarySnapshotHeader hdr, null, null, out _));
            Assert.True(hdr.HasPrivateState);

            Assert.Equal(42, dst.Resources[0]);
            Assert.Equal(9001, dst.Weapons[0].WeaponDefId);
            Assert.Equal(30, dst.Weapons[0].MagAmmo);
            Assert.Equal(WeaponPhase.Ready, dst.Weapons[0].State);
            Assert.Equal(9002, dst.Weapons[1].WeaponDefId);
            Assert.Equal(WeaponPhase.Reloading, dst.Weapons[1].State);
            Assert.Equal(480, dst.Weapons[1].ReloadEndFrame);
            Assert.Equal(301, dst.Actions[0 * SimConstants.ActionSlotsPerEntity + 1].ActionId);
            Assert.Equal(600, dst.Actions[0 * SimConstants.ActionSlotsPerEntity + 1].CooldownEnd);
            Assert.Equal(305, dst.Actions[0 * SimConstants.ActionSlotsPerEntity + 3].ActionId);
            Assert.Equal(51, dst.Status[0].EffectId);
            Assert.Equal(60, dst.Status[0].Param);
            Assert.Equal(701, dst.MatchBag[11].ItemDefId);
            Assert.Equal(4, dst.MatchBag[11].QuickSlot);
        }

        [Fact]
        public void 私有面_实体已死打包为无私有段_应用静默忽略()
        {
            var s = BuildWorld();
            var decoder = new BinarySnapshotDecoder();

            byte[] rawZero = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, 0, viewerEntityId: 0L);
            Assert.True(BinarySnapshotDecoder.TryPeekHeader(new ArraySegment<byte>(rawZero), out var hdr0));
            Assert.False(hdr0.HasPrivateState);

            byte[] rawMissing = BinarySnapshotEncoder.EncodeFullCopy(s.Frame, s, 0, viewerEntityId: 12345L);
            var dst = new WorldState();
            Assert.True(decoder.TryDecodeAndApply(new ArraySegment<byte>(rawMissing), dst, out var hdr1, null, null, out _));
            Assert.False(hdr1.HasPrivateState);
            Assert.Equal(0, dst.Resources[0]);
        }
    }
}
