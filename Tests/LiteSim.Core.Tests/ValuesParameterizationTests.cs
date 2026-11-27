using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Input;
using LiteSim.Pipeline;
using LiteSim.Movement;
using LiteSim.Determinism;
using LiteSim.Map;
using LiteSim;
using Xunit;
using LiteSim.World;


namespace LiteSim.Tests
{
    /// <summary>
    /// 技术债 #1 根治证明（《待办总览》§7.2 #1）：玩法数值按**实例**参数化—— 自定义值经参数直达机制（SimStep/系统），全程不触碰任何全局读口； 无串行集。
    /// </summary>
    public sealed class ValuesParameterizationTests
    {
        [Fact]
        public void Combat_值与几何字段声明及互操作布局不变()
        {
            AssertCombatLayout<CombatConfig>(new[] { "MoveSpeed", "Gravity", "HitscanRange", "BaseDamage", "DamageSpread", "EntityHp", "NoDeath", "InfiniteAmmo", "AimMoveSpeed", "FireStanceFrames", "Geometry", "Movement" }, new[] { typeof(float), typeof(float), typeof(float), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool), typeof(float), typeof(int), typeof(CombatGeometry), typeof(MovementConfig) }, 184);
            AssertCombatLayout<CombatGeometry>(new[] { "BodyRadius", "HitscanHeight", "HitscanRadius", "HeadRatio", "HeadRadius", "MuzzleForward", "MuzzleRight", "MuzzleHeight", "HeadshotDamageShift", "HipSpreadFactor", "CorpseFrames", "HardMaxSpeed", "FaceTurnRadPerSec" }, new[] { typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(int), typeof(float), typeof(int), typeof(float), typeof(float) }, 52);
            foreach (var field in typeof(CombatGeometry).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                Assert.True(field.IsInitOnly, field.Name);
        }

        [Fact]
        public void Combat_默认值逐位与副本隔离()
        {
            int[] valueBits = { unchecked((int)0x40a00000), unchecked((int)0xc1a00000), unchecked((int)0x42c80000), unchecked((int)0x00000019), unchecked((int)0x00000001), unchecked((int)0x00000064), unchecked((int)0x00000000), unchecked((int)0x00000000), unchecked((int)0x40200000), unchecked((int)0x0000003c) };
            int[] geometryBits = { unchecked((int)0x3ea3d70a), unchecked((int)0x3fe66666), unchecked((int)0x3ee66666), unchecked((int)0x3f4e147b), unchecked((int)0x3e19999a), unchecked((int)0x3f4623f1), unchecked((int)0x3da9d22f), unchecked((int)0x3fa5bce7), unchecked((int)0x00000001), unchecked((int)0x40800000), unchecked((int)0x000000b4), unchecked((int)0x41c80000), unchecked((int)0x41400000) };
            var first = CombatConfig.Default;
            var retained = first;
            AssertCombatBits(first, valueBits);
            AssertCombatBits(first.Geometry, geometryBits);
            first.MoveSpeed = -101.25f;
            first.NoDeath = true;
            first.InfiniteAmmo = true;
            first.Geometry = default;
            var fresh = CombatConfig.Default;
            AssertCombatBits(fresh, valueBits);
            AssertCombatBits(fresh.Geometry, geometryBits);
            AssertCombatBits(retained, valueBits);
            AssertCombatBits(retained.Geometry, geometryBits);
            Assert.NotEqual(first.MoveSpeed, fresh.MoveSpeed);
            Assert.False(fresh.NoDeath);
            Assert.False(fresh.InfiniteAmmo);
        }

        private static void AssertCombatLayout<T>(string[] names, System.Type[] types, int size) where T : struct
        {
            var fields = typeof(T).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            System.Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            Assert.Equal(names.Length, fields.Length);
            Assert.True(typeof(T).IsLayoutSequential);
            Assert.Equal(size, System.Runtime.InteropServices.Marshal.SizeOf<T>());
            for (int i = 0; i < names.Length; i++)
            {
                Assert.Equal(names[i], fields[i].Name);
                Assert.Equal(types[i], fields[i].FieldType);
                if (i == 0 || types[i - 1] != typeof(CombatGeometry))
                    Assert.Equal(i * 4, System.Runtime.InteropServices.Marshal.OffsetOf<T>(names[i]).ToInt32());
            }
        }

        private static void AssertCombatBits<T>(T values, int[] bits) where T : struct
        {
            var fields = typeof(T).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            System.Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            int index = 0;
            foreach (var field in fields)
            {
                if (field.FieldType == typeof(CombatGeometry) || field.FieldType == typeof(MovementConfig)) continue;
                object value = field.GetValue(values);
                int actual = value is float f ? System.BitConverter.SingleToInt32Bits(f) : value is bool flag ? (flag ? 1 : 0) : (int)value;
                Assert.Equal(bits[index++], actual);
            }
            Assert.Equal(bits.Length, index);
        }

        [Fact]
        public void Movement_字段类型顺序及原始布局不变()
        {
            string[] names = { "WalkSpeed", "RunSpeed", "SprintSpeed", "Acceleration", "SprintDuration", "SlideSpeed", "SlideFriction", "SlideTurnPenalty", "AirControl", "Gravity", "JumpSpeed", "DoubleJumpCount", "DoubleJumpSpeed", "GrappleDistance", "GrappleSpeed", "GrappleCooldown", "BlinkDistance", "BlinkCooldown", "StepUpHeight", "ClimbMinHeight", "ClimbMaxHeight", "ClimbProbeDist", "ClimbDurationSec" };
            System.Type[] types = { typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(int), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float) };
            var fields = typeof(MovementConfig).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            System.Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            Assert.Equal(names.Length, fields.Length);
            Assert.Equal(92, System.Runtime.InteropServices.Marshal.SizeOf<MovementConfig>());
            Assert.True(typeof(MovementConfig).IsLayoutSequential);
            for (int i = 0; i < names.Length; i++)
            {
                Assert.Equal(names[i], fields[i].Name);
                Assert.Equal(types[i], fields[i].FieldType);
                Assert.Equal(i * 4, System.Runtime.InteropServices.Marshal.OffsetOf<MovementConfig>(names[i]).ToInt32());
            }
            var constructors = typeof(MovementConfig).GetConstructors();
            var constructor = Assert.Single(constructors);
            var parameters = constructor.GetParameters();
            Assert.Equal(types.Length, parameters.Length);
            for (int i = 0; i < types.Length; i++) Assert.Equal(types[i], parameters[i].ParameterType);
        }

        [Fact]
        public void Movement_十八默认值逐位及副本隔离()
        {
            int[] bits = { unchecked((int)0x40200000), unchecked((int)0x40a00000), unchecked((int)0x40f00000), unchecked((int)0x41c80000), unchecked((int)0x40000000), unchecked((int)0x41100000), unchecked((int)0x41000000), unchecked((int)0x3f000000), unchecked((int)0x3eb33333), unchecked((int)0xc1a00000), unchecked((int)0x40e00000), unchecked((int)0x00000000), unchecked((int)0x40e00000), unchecked((int)0x41f00000), unchecked((int)0x41a00000), unchecked((int)0x41000000), unchecked((int)0x41200000), unchecked((int)0x41200000), unchecked((int)0x3e99999a), unchecked((int)0x3f0ccccd), unchecked((int)0x40100000), unchecked((int)0x3f266666), unchecked((int)0x3f0ccccd) };
            var first = MovementConfig.Default;
            var retained = first;
            object changed = first;
            var fields = typeof(MovementConfig).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            System.Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            Assert.Equal(bits.Length, fields.Length);
            for (int i = 0; i < fields.Length; i++)
            {
                object original = fields[i].GetValue(first);
                Assert.Equal(bits[i], original is float f ? System.BitConverter.SingleToInt32Bits(f) : (int)original);
                fields[i].SetValue(changed, fields[i].FieldType == typeof(float) ? (object)(-101.25f - i) : -112);
            }
            first = (MovementConfig)changed;
            var fresh = MovementConfig.Default;
            for (int i = 0; i < fields.Length; i++)
            {
                object actual = fields[i].GetValue(fresh);
                Assert.Equal(bits[i], actual is float f ? System.BitConverter.SingleToInt32Bits(f) : (int)actual);
                Assert.Equal(fields[i].GetValue(retained), actual);
                Assert.NotEqual(fields[i].GetValue(first), actual);
            }
        }

        [Fact]
        public void Movement_区别字段实参逐位赋到对应字段()
        {
            var values = new MovementConfig(101.25f, 102.25f, 103.25f, 104.25f, 105.25f,
                106.25f, 107.25f, 108.25f, 109.25f, 110.25f, 111.25f, 112,
                113.25f, 114.25f, 115.25f, 116.25f, 117.25f, 118.25f);
            string[] names = { "WalkSpeed", "RunSpeed", "SprintSpeed", "Acceleration", "SprintDuration", "SlideSpeed", "SlideFriction", "SlideTurnPenalty", "AirControl", "Gravity", "JumpSpeed", "DoubleJumpCount", "DoubleJumpSpeed", "GrappleDistance", "GrappleSpeed", "GrappleCooldown", "BlinkDistance", "BlinkCooldown" };
            for (int i = 0; i < names.Length; i++)
            {
                object actual = typeof(MovementConfig).GetField(names[i]).GetValue(values);
                if (i == 11) Assert.Equal(112, (int)actual);
                else Assert.Equal(System.BitConverter.SingleToInt32Bits(101.25f + i), System.BitConverter.SingleToInt32Bits((float)actual));
            }
        }

        private static WorldState WorldWithSpawn(long hp, out long id)
        {
            var world = new WorldState();
            id = world.Spawn(new EntityState { Hp = (int)hp, Pos = new SimVector3(0f, 0f, 0f) }, out int _);
            return world;
        }

        [Fact]
        public void 实例移速_直达SimStep()
        {
            var world = WorldWithSpawn(100, out long id);
            var values = new CombatConfig(7.5f, -20f, 100f, 25, 1, 100, 2.5f, 60, CombatGeometry.Default);
            var inputs = new[] { new SimInputFrame { EntityId = id, MoveX = 1f } };

            Assert.True(world.TryResolve(id, out int slot));
            SimStep.Step(world, SimChecksumBaselineSpec.BuildMap(), inputs, values, WeaponCatalog.Default);

            Assert.Equal(7.5f, world.Entities[slot].Vel.X, 4);           // 实例值写进权威态（非默认 5）
        }

        [Fact]
        public void 实例瞄准限速_直达SimStep()
        {
            var world = WorldWithSpawn(100, out long id);
            // 限速档**独立于** MoveSpeed：moveSpeed 给 7.5（默认 5），aim_move_speed 给 2.5。
            var values = new CombatConfig(7.5f, -20f, 100f, 25, 1, 100, 2.5f, 60, CombatGeometry.Default);
            var inputs = new[] { new SimInputFrame { EntityId = id, MoveX = 1f, Buttons = SimInputFrame.ButtonAim } };

            Assert.True(world.TryResolve(id, out int slot));
            SimStep.Step(world, SimChecksumBaselineSpec.BuildMap(), inputs, values, WeaponCatalog.Default);

            Assert.Equal(2.5f, world.Entities[slot].Vel.X, 4);      // = aim_move_speed 表值，**非** 7.5 × 0.5
        }

        [Fact]
        public void 实例重力_直达MovementSystem()
        {
            var world = new WorldState();
            long id = world.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(0f, 10f, 0f) }, out int _);
            var values = new CombatConfig(5f, -9.8f, 100f, 25, 1, 100, 2.5f, 60, CombatGeometry.Default);

            Assert.True(world.TryResolve(id, out int slot));
            MovementSystem.Run(world.Entities, world.AliveBitmap, SimChecksumBaselineSpec.BuildMap(), values);

            Assert.Equal(-9.8f * SimConstants.Dt, world.Entities[slot].Vel.Y, 4);   // 实例重力积分（非默认 -20）
        }

        [Fact]
        public void 摘要终值_随本局规则初值区分_与基摘要绑定()
        {
            // 批 E 起身份输入 = 判定面表字节（基摘要）+ 本局规则初值（终值）——不再按值投影字段；
            // 本用例钉"规则初值经实例进身份"（测试房与常规房可区分）：值侧入口只剩 NoDeath/InfiniteAmmo。
            var plain = CombatConfig.Default;
            var noDeath = CombatConfig.Default;
            noDeath.NoDeath = true;

            uint a = CombatConfigDigest.WithTestRules(0x1234u, plain.NoDeath, plain.InfiniteAmmo);
            uint b = CombatConfigDigest.WithTestRules(0x1234u, noDeath.NoDeath, noDeath.InfiniteAmmo);

            Assert.Equal(a, CombatConfigDigest.WithTestRules(0x1234u, false, false));   // 确定性
            Assert.NotEqual(a, b);                                                      // 规则初值改变房间身份
        }

        [Fact]
        public void 实例武器表_直达SimStep()
        {
            // 同一射手/目标几何，两套自定义武器表 → 命中与否沿表值分岔（无任何全局装载/还原）
            var values = new CombatConfig(5f, -20f, 100f, 25, 0, 100, 2.5f, 60, CombatGeometry.Default);   // spread=0：伤害确定 = 武器表值
            var map = new MapData { GroundY = 0f, HalfWidth = 50f, HalfDepth = 50f };

            // 表A：射程 5 < 目标距离 20 → 打不中（Hp 不变）
            var shortRange = new WeaponCatalog();
            shortRange.SetRow(WeaponCatalogPort.DefaultRifleId, damage: 40, rpm: 600, magazineSize: 30, reserveAmmo: 90,
                maxReserveAmmo: 90, reloadFrames: 132, range: 5f, spread: 0f, pellets: 1, switchFrames: 30, automatic: true);
            var worldA = new WorldState { RngState = 1UL };
            long shooterA = worldA.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(0f, 0f, 0f) }, out _);
            long targetA = worldA.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(20f, 0f, 0f) }, out _);
            SimStep.Step(worldA, map, new[] { new SimInputFrame { EntityId = shooterA, AimPointX = 20f, AimPointY = 1f, AimPointZ = 0f, Buttons = SimInputFrame.ButtonFire } }, values, shortRange);
            Assert.True(worldA.TryResolve(targetA, out int slotA));
            Assert.Equal(100, worldA.Entities[slotA].Hp);                // 射程外：未命中

            // 表B：射程 100 → 命中且伤害 = 表值 40（HP 100→60）
            var longRange = new WeaponCatalog();
            longRange.SetRow(WeaponCatalogPort.DefaultRifleId, damage: 40, rpm: 600, magazineSize: 30, reserveAmmo: 90,
                maxReserveAmmo: 90, reloadFrames: 132, range: 100f, spread: 0f, pellets: 1, switchFrames: 30, automatic: true);
            var worldB = new WorldState { RngState = 1UL };
            long shooterB = worldB.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(0f, 0f, 0f) }, out _);
            long targetB = worldB.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(20f, 0f, 0f) }, out _);
            SimStep.Step(worldB, map, new[] { new SimInputFrame { EntityId = shooterB, AimPointX = 20f, AimPointY = 1f, AimPointZ = 0f, Buttons = SimInputFrame.ButtonFire } }, values, longRange);
            Assert.True(worldB.TryResolve(targetB, out int slotB));
            Assert.Equal(60, worldB.Entities[slotB].Hp);                 // 40 伤害 = 表值（散 0，无浮动）
        }
    }
}
