using LiteSim.Combat.Config;
using LiteSim.Combat.Events;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Input;
using LiteSim.Pipeline;
using LiteSim.Determinism;
using LiteSim.Map;
using LiteSim;
using Xunit;
using LiteSim.World;


namespace LiteSim.Tests
{
    /// <summary>
    /// 散布与多弹丸的**射击系统集成**用例（《游戏业务系统总设计》§5 散布/弹丸）： 经 <see cref="SimStep"/> 全链（InputSystem 置瞄准态 → 武器装备 → 弹丸环）验证—— 随机消费口径。
    /// </summary>
    public sealed class SpreadShootingTests
    {
        /// <summary>空障碍大图（50m 半宽——MovementSystem 会把实体钳进地图界，小图会把目标钳到原点）。</summary>
        private static readonly MapData NoObstacles = new MapData { GroundY = 0f, HalfWidth = 50f, HalfDepth = 50f };

        /// <summary>霰弹档（与 tb_weapon id=1 同形：8 弹丸/半自动/散布 3°——装载面钉子）。
        /// 槽 0 注册（懒装备直达）——切枪语义由 <see cref="WeaponSwitchTests"/> 钉，本组只验弹道。</summary>
        private static WeaponCatalog ShotgunSpread(float spread = 3f, bool automatic = false)
            => TestWeapons.WithRow(1, damage: 8, rpm: 75, magazineSize: 8, reserveAmmo: 24,
                maxReserveAmmo: 24, reloadFrames: 168, range: 30f, spread: spread, pellets: 8, switchFrames: 40,
                automatic: automatic, slot: 0);

        private static (WorldState world, long shooter, long target, int targetSlot)
            SpawnPair(float distance, ulong seed = 99UL, int targetHp = 1000)
        {
            var world = new WorldState { RngState = seed };
            long shooter = world.Spawn(new EntityState { Hp = 100, Pos = new SimVector3(0f, 0f, 0f) }, out _);
            long target = world.Spawn(new EntityState { Hp = targetHp, Pos = new SimVector3(distance, 0f, 0f) }, out int ts);
            return (world, shooter, target, ts);
        }

        private static SimInputFrame[] FireAt(long id, float aimX, bool aiming)
            => new[] { new SimInputFrame
            {
                EntityId = id, AimPointX = aimX, AimPointY = 1f, AimPointZ = 0f,
                Buttons = SimInputFrame.ButtonFire | (aiming ? SimInputFrame.ButtonAim : 0u),
            } };

        private static int CountKind(WorldState s, FrameEventKind k0, FrameEventKind k1)
        {
            int n = 0;
            for (int i = 0; i < s.Events.Count; i++)
            {
                FrameEventKind k = s.Events.Items[i].Kind;
                if (k == k0 || k == k1) n++;
            }
            return n;
        }

        private static int HitValueSum(WorldState s)
        {
            int sum = 0;
            for (int i = 0; i < s.Events.Count; i++)
            {
                FrameEventKind k = s.Events.Items[i].Kind;
                if (k == FrameEventKind.Hit || k == FrameEventKind.Crit) sum += s.Events.Items[i].Value;
            }
            return sum;
        }

        /// <summary>推进本地 RngState 期望值（同式复刻射击系统消费序：散布 n×2 笔 + 命中每笔 ±1）。</summary>
        private static ulong Advance(ulong state, int pelletRolls, int damageRolls)
        {
            var rng = new SimRng(state);
            for (int i = 0; i < pelletRolls; i++) { rng.NextFloat01(); rng.NextFloat01(); }
            for (int i = 0; i < damageRolls; i++) rng.NextRange(-1, 2);
            return rng.State;
        }

        [Fact]
        public void 散布0_直射命中_随机仅伤害浮动一笔()
        {
            var (world, shooter, _, _) = SpawnPair(20f);
            ulong rng0 = world.RngState;
            WeaponCatalog table = TestWeapons.NoSpread();

            SimStep.Step(world, NoObstacles, FireAt(shooter, 20f, aiming: false), CombatConfig.Default, table);

            Assert.Equal(1, CountKind(world, FrameEventKind.Fire, FrameEventKind.Fire));
            Assert.Equal(1, CountKind(world, FrameEventKind.Hit, FrameEventKind.Crit));
            Assert.Equal(Advance(rng0, 0, 1), world.RngState);       // spread=0 ⇒ 无散布笔，仅命中 ±1 一笔
        }

        [Fact]
        public void 散布0_脱靶_随机零消耗()
        {
            var (world, shooter, target, targetSlot) = SpawnPair(20f);
            ulong rng0 = world.RngState;
            var fire = new[] { new SimInputFrame
            {
                EntityId = shooter, AimPointX = 0f, AimPointY = 1f, AimPointZ = 50f,   // 90° 侧向——必脱靶
                Buttons = SimInputFrame.ButtonFire,
            } };

            SimStep.Step(world, NoObstacles, fire, CombatConfig.Default, TestWeapons.NoSpread());

            Assert.Equal(1, CountKind(world, FrameEventKind.Fire, FrameEventKind.Fire));
            Assert.Equal(0, CountKind(world, FrameEventKind.Hit, FrameEventKind.Crit));
            Assert.Equal(rng0, world.RngState);                      // 脱靶零消耗（散布 0 + 无命中）
            Assert.Equal(1000, world.Entities[targetSlot].Hp);
            _ = target;
        }

        [Fact]
        public void 霰弹8弹丸_近距全命中_一次Fire八Hit_伤害合计等于HP扣减()
        {
            var (world, shooter, target, targetSlot) = SpawnPair(1.5f);
            ulong rng0 = world.RngState;
            WeaponCatalog sg = ShotgunSpread();

            // 半自动：按住（连续位）本帧只此一发——击发沿语义见 SemiAutoTests
            SimStep.Step(world, NoObstacles, FireAt(shooter, 1.5f, aiming: true), CombatConfig.Default, sg);

            Assert.Equal(1, CountKind(world, FrameEventKind.Fire, FrameEventKind.Fire));       // 扣一次扳机 = 一个 Fire
            Assert.Equal(8, CountKind(world, FrameEventKind.Hit, FrameEventKind.Crit));        // 8 弹丸各自命中

            int sum = HitValueSum(world);
            Assert.InRange(sum, 8 * (8 - 1), 8 * (8 + 1));                                      // 每弹丸 8±1
            Assert.Equal(1000 - sum, world.Entities[targetSlot].Hp);                            // 伤害合计 = HP 扣减

            // 弹药/序号：一次扣扳机只消费一发（8 弹丸共享该发）
            ref WeaponState w = ref world.Weapons[0 * SimConstants.WeaponSlotsPerEntity + world.Entities[0].SelectedWeapon];
            Assert.Equal(7, w.MagAmmo);
            Assert.Equal(1, w.ShotSeq);

            // 随机消费：8 弹丸 × 2 笔 + 8 命中 × 1 笔
            Assert.Equal(Advance(rng0, 8, 8), world.RngState);
            _ = target;
        }

        [Fact]
        public void 霰弹8弹丸_障碍更近逐弹丸截停_全零穿透()
        {
            var (world, shooter, target, targetSlot) = SpawnPair(5f);
            var map = new MapData { GroundY = 0f, HalfWidth = 50f, HalfDepth = 50f };
            map.Obstacles[0] = new MapObstacle
            {
                Kind = MapObstacleKind.Circle,
                Center = new SimVector3(3f, 0f, 0f),
                Radius = 1.5f,
                Height = 5f,
            };
            map.ObstacleCount = 1;
            ulong rng0 = world.RngState;

            SimStep.Step(world, map, FireAt(shooter, 5f, aiming: true), CombatConfig.Default, ShotgunSpread());

            Assert.Equal(1, CountKind(world, FrameEventKind.Fire, FrameEventKind.Fire));
            Assert.Equal(0, CountKind(world, FrameEventKind.Hit, FrameEventKind.Crit));        // 全部被墙截停
            Assert.Equal(1000, world.Entities[targetSlot].Hp);
            Assert.Equal(Advance(rng0, 8, 0), world.RngState);                                 // 散布笔照消费、无命中笔
            _ = target;
        }

        [Fact]
        public void 无效开火_无点帧_零随机消耗_仅Fire事件()
        {
            var (world, shooter, _, _) = SpawnPair(20f);
            ulong rng0 = world.RngState;
            var fire = new[] { new SimInputFrame { EntityId = shooter, Buttons = SimInputFrame.ButtonFire } };

            SimStep.Step(world, NoObstacles, fire, CombatConfig.Default, WeaponCatalog.Default);

            Assert.Equal(1, CountKind(world, FrameEventKind.Fire, FrameEventKind.Fire));
            Assert.Equal(0, CountKind(world, FrameEventKind.Hit, FrameEventKind.Crit));
            Assert.Equal(rng0, world.RngState);                     // 无点 = 无效开火：零随机消费
        }
    }
}
