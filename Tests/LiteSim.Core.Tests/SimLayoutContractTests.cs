using LiteMath;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Determinism;
using System;
using System.Reflection;
using Xunit;

using LiteSync.Snapshot;
using LiteSim.Action;
using LiteSim.Inventory;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.Status;
using LiteSim.World;
namespace LiteSim.Tests
{
    /// <summary>
    /// 第一批布局契约（《M8 实施指导》§2.1 验收 + §3"布局契约"组）： 用反射把"世界状态无引用类型字段"钉死——任何人往 WorldState 里加 List/class 成员。
    /// </summary>
    public class SimLayoutContractTests
    {
        private const BindingFlags AllInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [Fact]
        public void 布局_SimWorldState_无引用类型字段()
        {
            FieldInfo[] fields = typeof(WorldState).GetFields(AllInstance);
            Assert.True(fields.Length > 0);

            for (int i = 0; i < fields.Length; i++)
            {
                Type ft = fields[i].FieldType;
                Assert.True(ft.IsArray || ft.IsValueType,
                    fields[i].Name + " : " + ft.Name + " 违反布局契约（进快照的字段只允许值类型/数组，#5）");

                if (ft.IsArray)
                {
                    Assert.True(ft.GetElementType().IsValueType,
                        fields[i].Name + " 的数组元素必须是值类型（引用元素会被浅拷共享）");
                }
            }
        }

        [Fact]
        public void 布局_EntitySlot_仅值类型字段()
        {
            FieldInfo[] fields = typeof(EntityState).GetFields(AllInstance);
            Assert.True(fields.Length > 0);

            for (int i = 0; i < fields.Length; i++)
            {
                Assert.True(fields[i].FieldType.IsValueType,
                    fields[i].Name + " : " + fields[i].FieldType.Name + " 必须是值类型（blittable，#3）");
            }
        }

        [Fact]
        public void 开火窗_公共面_全量与公共口径都必变()
        {
            // 开火驻留窗是**改写 Vel 的判定输入**（瞄准 ∨ 开火态 → 限速）——进全量 checksum。
            var world = new WorldState { RngState = 1UL };
            world.Spawn(new EntityState { Hp = 100 }, out int slot);

            uint full0 = SimChecksum.ComputeStateChecksum(world);
            uint public0 = SimChecksum.ComputePublicChecksum(world);

            world.Entities[slot].FireStanceFrames = (byte)CombatConfigPort.FireStanceFrames;

            Assert.True(full0 != SimChecksum.ComputeStateChecksum(world),
                "开火窗进全量口径（判定输入——重放对账必含）");
            Assert.True(public0 != SimChecksum.ComputePublicChecksum(world),
                "开火窗进公共口径（公共化——差分基线/和解锚点/回滚基线必须携带）");

            // 回滚重建面直证（LiteNet 侧 codec 往返留 SnapshotCodecTests——本工程不引用 LiteNet）：
            // 快照摘要捕获侧就在本工程（WorldSnapshot）
            var snap = new WorldSnapshot();
            Assert.True(world.TryResolve(world.Entities[slot].Id, out int slot2));
            snap.CaptureFull(world);
            Assert.Equal((byte)CombatConfigPort.FireStanceFrames, snap.Entities[slot2].FireStanceFrames);

            uint full1 = SimChecksum.ComputeStateChecksum(world);
            uint public1 = SimChecksum.ComputePublicChecksum(world);

            world.Internals[slot].FaceExitTurning = 1;

            Assert.True(full1 != SimChecksum.ComputeStateChecksum(world),
                "离场转向标记进全量口径（改写 Yaw 的过渡状态——重放对账必含）");
            Assert.True(public1 == SimChecksum.ComputePublicChecksum(world),
                "离场转向标记不进公共口径（可由窗+输入重推导——不占协议字段号）");

            // 半自动击发沿（SemiFireArmed）：与离场转向标记同款 Internal 层——进全量口径（重放对账 逐位一致：armed 由输入历史派生、参与 TryConsumeShot 判定），不进公共口径（客户端 重建不了他人扳机态，进比对口径只会制造永假和解）。
            uint full2 = SimChecksum.ComputeStateChecksum(world);
            uint public2 = SimChecksum.ComputePublicChecksum(world);

            world.Internals[slot].SemiFireArmed = 1;

            Assert.True(full2 != SimChecksum.ComputeStateChecksum(world),
                "半自动击发沿进全量口径（TryConsumeShot 判定输入——重放对账必含）");
            Assert.True(public2 == SimChecksum.ComputePublicChecksum(world),
                "半自动击发沿不进公共口径（可由输入历史重推导——不占协议字段号）");

            // 窗长/转向速率不数字钉：窗长是**用户实时调参项**（单源 CombatConfigPort.FireStanceFrames）；
            // 跨端一致性由 buildHash（源码）+ digest（联机身份）守卫——那才是系统级闸门
            Assert.True(CombatConfigPort.FireStanceFrames > 0 && CombatConfig.Default.Geometry.FaceTurnRadPerSec > 0f);
        }

        [Fact]
        public void 布局_P0运行态结构_仅值类型字段()
        {
            // P0 新增运行态必须与 EntityState 同纪律（blittable）：进快照/校验的前提
            AssertValueTypesOnly(typeof(WeaponState));
            AssertValueTypesOnly(typeof(ActionState));
            AssertValueTypesOnly(typeof(StatusState));
            AssertValueTypesOnly(typeof(BagSlotState));
            AssertValueTypesOnly(typeof(MatchState));
        }

        private static void AssertValueTypesOnly(Type t)
        {
            FieldInfo[] fields = t.GetFields(AllInstance);
            Assert.True(fields.Length > 0, t.Name + " 无字段");

            for (int i = 0; i < fields.Length; i++)
            {
                Assert.True(fields[i].FieldType.IsValueType,
                    t.Name + "." + fields[i].Name + " : " + fields[i].FieldType.Name + " 必须是值类型（blittable）");
            }
        }

        [Fact]
        public void 快照_CopyTo逐数组深拷_改一处互不影响()
        {
            var src = new WorldState();
            var dst = new WorldState();

            long id = src.Spawn(new EntityState { Hp = 50, Pos = new SimVector3(3f, 0f, 4f) }, out int slot);
            src.Frame = 123;
            src.Globals[7] = 0xAB;
            src.CustomData[slot * SimConstants.CustomBytesPerEntity + 3] = 0xCD;
            src.Match = new MatchState { Phase = 1, Timer = 10800, Round = 1, Winner = id };
            src.Resources[slot] = 77;
            src.Weapons[slot * SimConstants.WeaponSlotsPerEntity + 1] = new WeaponState
            {
                WeaponDefId = 9002, MagAmmo = 8, ReserveAmmo = 32,
                NextFireFrame = 45, ReloadEndFrame = 0, EquipEndFrame = 12, State = WeaponPhase.Ready, ShotSeq = 3,
            };
            src.Actions[slot * SimConstants.ActionSlotsPerEntity + 0] = new ActionState
            {
                ActionId = 301, StartFrame = 120, Phase = ActionPhase.Windup, CastToken = 9, CooldownEnd = 480, Charges = 1,
            };
            src.Actions[slot * SimConstants.ActionSlotsPerEntity + 2] = new ActionState { ActionId = 305, CooldownEnd = 300, Charges = 2 };
            src.Status[slot * SimConstants.StatusSlotsPerEntity + 0] = new StatusState { EffectId = 51, EndFrame = 900, Param = 60 };
            src.MatchBag[slot * SimConstants.MatchBagSlotsPerEntity + 11] = new BagSlotState { ItemDefId = 701, Count = 3, QuickSlot = 4 };

            src.CopyTo(dst);
            Assert.Equal(123, dst.Frame);
            Assert.Equal((byte)0xAB, dst.Globals[7]);
            Assert.Equal((byte)0xCD, dst.CustomData[slot * SimConstants.CustomBytesPerEntity + 3]);
            Assert.True(dst.TryResolve(id, out int resolved));
            Assert.Equal(50, dst.Entities[resolved].Hp);
            Assert.Equal(1, dst.Match.Phase);
            Assert.Equal(10800, dst.Match.Timer);
            Assert.Equal(id, dst.Match.Winner);
            Assert.Equal(77, dst.Resources[resolved]);
            Assert.Equal(9002, dst.Weapons[resolved * SimConstants.WeaponSlotsPerEntity + 1].WeaponDefId);
            Assert.Equal(8, dst.Weapons[resolved * SimConstants.WeaponSlotsPerEntity + 1].MagAmmo);
            Assert.Equal(WeaponPhase.Ready, dst.Weapons[resolved * SimConstants.WeaponSlotsPerEntity + 1].State);
            Assert.Equal(301, dst.Actions[resolved * SimConstants.ActionSlotsPerEntity + 0].ActionId);
            Assert.Equal(ActionPhase.Windup, dst.Actions[resolved * SimConstants.ActionSlotsPerEntity + 0].Phase);
            Assert.Equal(305, dst.Actions[resolved * SimConstants.ActionSlotsPerEntity + 2].ActionId);
            Assert.Equal(51, dst.Status[resolved * SimConstants.StatusSlotsPerEntity + 0].EffectId);
            Assert.Equal(701, dst.MatchBag[resolved * SimConstants.MatchBagSlotsPerEntity + 11].ItemDefId);
            Assert.Equal(4, dst.MatchBag[resolved * SimConstants.MatchBagSlotsPerEntity + 11].QuickSlot);

            // 深拷独立性：改 dst 一字节，src 必须不受影响（§7 风险 1 对策）
            dst.Globals[7] = 0x11;
            dst.Entities[resolved].Hp = 99;
            dst.Resources[resolved] = 1;
            dst.Match.Phase = 2;
            dst.Weapons[resolved * SimConstants.WeaponSlotsPerEntity + 1].MagAmmo = 0;
            Assert.Equal((byte)0xAB, src.Globals[7]);
            Assert.Equal(50, src.Entities[slot].Hp);
            Assert.Equal(77, src.Resources[slot]);
            Assert.Equal(1, src.Match.Phase);
            Assert.Equal(8, src.Weapons[slot * SimConstants.WeaponSlotsPerEntity + 1].MagAmmo);

            // 瞬态缓冲不随快照走（§3.7/决策⑥）
            src.Cmds.Write(WorldCommandKind.Damage, id, 0L, 10);
            Assert.Equal(1, src.Cmds.Count);
            src.CopyTo(dst);
            Assert.Equal(0, dst.Cmds.Count);
        }

        [Fact]
        public void 槽位_Despawn清零每实体运行态_空槽校验值恒定()
        {
            var a = new WorldState();
            long id = a.Spawn(new EntityState { Hp = 50 }, out int slot);
            a.Entities[slot].Kills = 7;
            a.Resources[slot] = 88;
            a.Weapons[slot * SimConstants.WeaponSlotsPerEntity] = new WeaponState { WeaponDefId = 1, MagAmmo = 30 };
            a.Actions[slot * SimConstants.ActionSlotsPerEntity] = new ActionState { ActionId = 2, CooldownEnd = 99 };
            a.Status[slot * SimConstants.StatusSlotsPerEntity] = new StatusState { EffectId = 3, Param = 60 };
            a.MatchBag[slot * SimConstants.MatchBagSlotsPerEntity] = new BagSlotState { ItemDefId = 4, Count = 5 };

            a.Despawn(id);

            // 上一占用者的残留必须清干净：空槽校验值恒定 = 同种子重放可对账的前提（§3.6）
            Assert.Equal(0, a.Resources[slot]);
            Assert.Equal(0, a.Weapons[slot * SimConstants.WeaponSlotsPerEntity].MagAmmo);
            Assert.Equal(0, a.Weapons[slot * SimConstants.WeaponSlotsPerEntity].WeaponDefId);
            Assert.Equal(0, a.Actions[slot * SimConstants.ActionSlotsPerEntity].ActionId);
            Assert.Equal(0, a.Status[slot * SimConstants.StatusSlotsPerEntity].EffectId);
            Assert.Equal(0, a.MatchBag[slot * SimConstants.MatchBagSlotsPerEntity].ItemDefId);

            var fresh = new WorldState();
            Assert.Equal(SimChecksum.ComputeStateChecksum(fresh), SimChecksum.ComputeStateChecksum(a));
        }

        [Fact]
        public void 校验口径_全量覆盖P0运行态_公共口径只认公共面()
        {
            var s = new WorldState();
            long id = s.Spawn(new EntityState { Hp = 50 }, out int slot);
            uint full0 = SimChecksum.ComputeChecksum(s);
            uint public0 = SimChecksum.ComputePublicChecksum(s);

            // 私有面变化：全量口径必变，公共口径不变（客户端重建不了私有面——和解锚点不得包含）
            s.Weapons[slot * SimConstants.WeaponSlotsPerEntity].MagAmmo = 30;
            s.Actions[slot * SimConstants.ActionSlotsPerEntity + 2].CooldownEnd = 600;
            s.Status[slot * SimConstants.StatusSlotsPerEntity].Param = 60;
            s.MatchBag[slot * SimConstants.MatchBagSlotsPerEntity].ItemDefId = 9;
            s.Resources[slot] = 5;
            s.RngState = 123UL;
            Assert.NotEqual(full0, SimChecksum.ComputeChecksum(s));
            Assert.Equal(public0, SimChecksum.ComputePublicChecksum(s));

            // 公共面变化：两种口径都必变
            s.Entities[slot].Shield = 60;
            s.Entities[slot].Kills = 1;
            s.Entities[slot].SelectedWeapon = 1;
            s.Actions[slot * SimConstants.ActionSlotsPerEntity].ActionId = 301;
            s.Actions[slot * SimConstants.ActionSlotsPerEntity].Phase = ActionPhase.Active;
            s.Match.Timer = 10800;
            Assert.NotEqual(public0, SimChecksum.ComputePublicChecksum(s));
            Assert.NotEqual(full0, SimChecksum.ComputeChecksum(s));

            // 公共口径与全量口径是两个值域（防误替换成同一实现）
            Assert.NotEqual(SimChecksum.ComputeChecksum(s), SimChecksum.ComputePublicChecksum(s));
        }
    }
}
