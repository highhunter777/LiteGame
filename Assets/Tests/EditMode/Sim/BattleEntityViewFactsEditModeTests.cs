using LiteGame.Battle.World.View.Presentation.Entities;
using LiteGame.Battle.World.View.Presentation.Reconcile;
using LiteSim;
using LiteSim.Weapon;
using LiteGame.Battle.World.View;
using NUnit.Framework;
using LiteSim.Action;
using LiteSim.Pipeline;
using LiteSim.World;
using LiteCodec.Snapshot;


namespace LiteGame.Tests.EditMode.Sim
{
    public sealed class BattleEntityViewFactsEditModeTests
    {
        private WorldState _sim;
        private SnapshotInterpolationBuffer _buffer;
        private BattleEntityViewFacts _facts;
        private long _local;
        private int _identityCalls;
        private int _distanceCalls;

        [SetUp]
        public void SetUp()
        {
            _sim = new WorldState();
            _buffer = new SnapshotInterpolationBuffer { RenderDelayFrames = 0 };
            _local = 0;
            _identityCalls = _distanceCalls = 0;
            _facts = new BattleEntityViewFacts(_sim, _buffer, WeaponCatalogPort.Loaded, () => { _identityCalls++; return _local; },
                () => { _distanceCalls++; return 1f; });
        }

        private void AssertUnavailable(int slot)
        {
            Assert.IsFalse(_facts.IsAiming(slot));
            Assert.IsFalse(_facts.IsFireStance(slot));
            Assert.IsFalse(_facts.IsDead(slot));
            Assert.IsFalse(_facts.IsProtected(slot));
            Assert.IsFalse(_facts.IsReloading(slot));
            Assert.IsFalse(_facts.TryGetLifeStartFrame(slot, out int frame));
            Assert.AreEqual(0, frame);
        }

        [TestCase(-1)]
        [TestCase(SimConstants.MaxEntities)]
        public void InvalidSlotShortCircuitsProvidersAndZeroesOut(int slot)
        {
            AssertUnavailable(slot);
            Assert.AreEqual(0, _identityCalls);
            Assert.AreEqual(0, _distanceCalls);
        }

        [Test]
        public void UnalignedIdentityAndMissingSnapshotAreUnavailable()
        {
            AssertUnavailable(0);
            Assert.AreEqual(6, _identityCalls, "零身份每查询只读一次");
            _local = long.MaxValue;
            AssertUnavailable(0);
            Assert.AreEqual(18, _identityCalls, "非零身份保留两次读口调用");
            Assert.AreEqual(0, _distanceCalls);
        }

        [Test]
        public void ValidOtherSlotAndDespawnedGenerationUseRemoteFactsAcrossBitmapWords()
        {
            _local = _sim.Spawn(new EntityState { Hp = 100 }, out int localSlot);
            const int remoteSlot = 32;
            var snapshot = new WorldSnapshot { Frame = 1 };
            snapshot.AliveBitmap[remoteSlot >> 5] = 1u << (remoteSlot & 31);
            snapshot.Entities[remoteSlot] = new EntitySnapshot { Hp = 0 };
            _buffer.OnSnapshot(snapshot);
            Assert.IsTrue(_facts.IsDead(remoteSlot), "有效本地身份不把另一槽当本地");
            Assert.AreEqual(2, _identityCalls);
            _sim.Despawn(_local);
            for (int i = 1; i < SimConstants.MaxEntities; i++)
                _sim.Spawn(new EntityState { Hp = 100 }, out _);
            long replacement = _sim.Spawn(new EntityState { Hp = 100 }, out int replacementSlot);
            Assert.AreEqual(localSlot, replacementSlot);
            Assert.AreNotEqual(_local, replacement);
            snapshot.AliveBitmap[localSlot >> 5] |= 1u << (localSlot & 31);
            snapshot.Entities[localSlot] = new EntitySnapshot { Hp = 0 };
            Assert.IsTrue(_facts.IsDead(localSlot), "旧 generation 失效，不能误读复用槽的预测态");
            snapshot.AliveBitmap[remoteSlot >> 5] = 0u;
            AssertUnavailable(remoteSlot);
        }

        [Test]
        public void RemotePresenceUsesBitmapAndReadsCurrentRenderSnapshot()
        {
            var first = new WorldSnapshot { Frame = 10 };
            first.Entities[0] = new EntitySnapshot { Hp = 0, Flags = EntityFlags.Aiming, LifeStartFrame = 7 };
            _buffer.OnSnapshot(first);
            AssertUnavailable(0);
            first.AliveBitmap[0] = 1u;
            Assert.IsTrue(_facts.IsDead(0));
            Assert.IsTrue(_facts.IsAiming(0));
            var next = new WorldSnapshot { Frame = 20 };
            next.AliveBitmap[0] = 1u;
            next.Entities[0] = new EntitySnapshot { Hp = 100, LifeStartFrame = 20 };
            _buffer.OnSnapshot(next);
            Assert.IsTrue(_facts.IsDead(0), "最新快照不等于当前渲染帧");
            _buffer.Advance(1f);
            Assert.IsFalse(_facts.IsDead(0));
            Assert.IsFalse(_facts.IsAiming(0));
            Assert.IsTrue(_facts.TryGetLifeStartFrame(0, out int life));
            Assert.AreEqual(20, life);
            next.AliveBitmap[0] = 0u;
            AssertUnavailable(0);
        }

        [Test]
        public void LocalPredictionWinsAllFactsAndIdentityChangesAreNotCached()
        {
            _local = _sim.Spawn(new EntityState { Hp = 0, Flags = EntityFlags.Aiming,
                FireStanceFrames = 2, LifeStartFrame = 12, InvulnerableUntilFrame = 31 }, out int slot);
            _sim.Frame = 30;
            _sim.Weapons[slot * SimConstants.WeaponSlotsPerEntity].State = WeaponPhase.Reloading;
            var snapshot = new WorldSnapshot { Frame = 40 };
            snapshot.AliveBitmap[slot >> 5] |= 1u << (slot & 31);
            snapshot.Entities[slot] = new EntitySnapshot { Hp = 100, LifeStartFrame = 4 };
            _buffer.OnSnapshot(snapshot);
            Assert.IsTrue(_facts.IsAiming(slot));
            Assert.IsTrue(_facts.IsFireStance(slot));
            Assert.IsTrue(_facts.IsDead(slot));
            Assert.IsTrue(_facts.IsProtected(slot));
            Assert.IsTrue(_facts.IsReloading(slot));
            Assert.IsTrue(_facts.TryGetLifeStartFrame(slot, out int life));
            Assert.AreEqual(12, life);
            Assert.AreEqual(12, _identityCalls);
            _local = 0;
            Assert.IsFalse(_facts.IsAiming(slot));
            Assert.IsFalse(_facts.IsFireStance(slot));
            Assert.IsFalse(_facts.IsDead(slot));
            Assert.IsFalse(_facts.IsProtected(slot));
            Assert.IsFalse(_facts.IsReloading(slot));
            Assert.IsTrue(_facts.TryGetLifeStartFrame(slot, out life));
            Assert.AreEqual(4, life);
            Assert.AreEqual(18, _identityCalls);
            Assert.AreEqual(0, _distanceCalls);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        public void ProtectionUsesEachSourceFrameWithExclusiveEndpoint(int offset)
        {
            _local = _sim.Spawn(new EntityState { Hp = 100, InvulnerableUntilFrame = 31 }, out int slot);
            _sim.Frame = 31 + offset;
            Assert.AreEqual(offset < 0, _facts.IsProtected(slot));
            var snapshot = new WorldSnapshot { Frame = 71 + offset };
            snapshot.AliveBitmap[0] = 1u;
            snapshot.Entities[slot] = new EntitySnapshot { InvulnerableUntilFrame = 71 };
            _buffer.OnSnapshot(snapshot);
            _sim.Frame = 0;
            _local = 0;
            Assert.AreEqual(offset < 0, _facts.IsProtected(slot));
        }

        [TestCase(-1)]
        [TestCase(SimConstants.WeaponSlotsPerEntity)]
        public void InvalidLocalSelectedWeaponDoesNotReadRemoteReload(int selected)
        {
            _local = _sim.Spawn(new EntityState { Hp = 100, SelectedWeapon = selected }, out int slot);
            var snapshot = new WorldSnapshot { Frame = 1 };
            snapshot.AliveBitmap[0] = 1u;
            snapshot.Entities[slot] = new EntitySnapshot { ActionId = ActionIds.Reload };
            _buffer.OnSnapshot(snapshot);
            Assert.IsFalse(_facts.IsReloading(slot));
            _local = 0;
            Assert.IsTrue(_facts.IsReloading(slot));
            snapshot.Entities[slot].ActionId = ActionIds.None;
            Assert.IsFalse(_facts.IsReloading(slot));
        }

        private static WeaponCatalog WeaponTableFor(int id, float spread, int magazine = 7)
        {
            var table = new WeaponCatalog();
            Assert.IsTrue(table.SetRow(id, 16, 480, magazine, 21, 21, 12, 100f, spread, 1, 3, true));
            Assert.IsTrue(table.SetSlotDefault(0, id));
            return table;
        }

        private static WorldState EquippedWorld(int id, out int slot)
        {
            var world = new WorldState();
            world.Spawn(new EntityState { Hp = 100, SelectedWeapon = 0 }, out slot);
            world.Weapons[slot * SimConstants.WeaponSlotsPerEntity] = new WeaponState
                { State = WeaponPhase.Ready, WeaponDefId = id };
            return world;
        }

        [Test]
        public void RequiredWeaponTableNullFailsAtBothViewBoundaries()
        {
            var factsError = Assert.Throws<System.ArgumentNullException>(() =>
                new BattleEntityViewFacts(_sim, _buffer, null, () => 0, () => 1f));
            Assert.AreEqual("weapons", factsError.ParamName);
            var viewError = Assert.Throws<System.ArgumentNullException>(() =>
                new BattleEntityView(_sim, null, null, (location, parent) => null));
            Assert.AreEqual("weapons", viewError.ParamName);
        }

        [Test]
        public void ExplicitTableSurvivesGlobalReplacementForFactsAndViewWhileNewViewUsesNewTable()
        {
            WeaponCatalog original = WeaponCatalogPort.Loaded;
            try
            {
                WeaponCatalog a = WeaponTableFor(3, 1.25f);
                WeaponCatalog b = WeaponTableFor(4, 7.5f);
                WorldState oldWorld = EquippedWorld(3, out int oldSlot);
                WeaponCatalogPort.Publish(a);
                var facts = new BattleEntityViewFacts(oldWorld, _buffer, a, () => 0, () => 1f);
                var oldView = new BattleEntityView(oldWorld, a, null, (location, parent) => null);
                WeaponCatalogPort.Publish(b);
                Assert.IsTrue(facts.TryGetSpreadDegrees(oldSlot, out float spread));
                Assert.AreEqual(1.25f, spread);
                Assert.IsTrue(facts.TryGetWeaponDefId(oldSlot, out int id));
                Assert.AreEqual(3, id);
                Assert.IsTrue(oldView.TryGetSpreadDegrees(oldSlot, out spread));
                Assert.AreEqual(1.25f, spread);
                Assert.IsTrue(oldView.TryGetWeaponDefId(oldSlot, out id));
                Assert.AreEqual(3, id);

                WorldState newWorld = EquippedWorld(4, out int newSlot);
                var newView = new BattleEntityView(newWorld, WeaponCatalogPort.Loaded, null, (location, parent) => null);
                Assert.IsTrue(newView.TryGetSpreadDegrees(newSlot, out spread));
                Assert.AreEqual(7.5f, spread);
                Assert.IsTrue(newView.TryGetWeaponDefId(newSlot, out id));
                Assert.AreEqual(4, id);
                Assert.IsTrue(oldView.TryGetWeaponDefId(oldSlot, out id));
                Assert.AreEqual(3, id, "新局构造不替换旧局依赖");

                Assert.IsTrue(a.SetRow(3, 16, 480, 7, 21, 21, 12, 100f, 2.5f, 1, 3, true));
                Assert.IsTrue(facts.TryGetSpreadDegrees(oldSlot, out spread));
                Assert.AreEqual(2.5f, spread, "捕获表引用，不复制仍可写的 WeaponCatalog");
                Assert.IsTrue(oldView.TryGetSpreadDegrees(oldSlot, out spread));
                Assert.AreEqual(2.5f, spread);
            }
            finally { WeaponCatalogPort.Publish(original); }
            Assert.AreSame(original, WeaponCatalogPort.Loaded);
        }

        [Test]
        public void WeaponQueriesInvalidSlotKeepFailureOutputs()
        {
            WeaponCatalog table = WeaponTableFor(3, 1.25f);
            var facts = new BattleEntityViewFacts(_sim, _buffer, table, () => { Assert.Fail("身份提供者不应被调用"); return 0; },
                () => { Assert.Fail("距离提供者不应被调用"); return 1f; });
            var view = new BattleEntityView(_sim, table, null, (location, parent) => null);
            foreach (int slot in new[] { -1, SimConstants.MaxEntities })
                AssertWeaponUnavailable(facts, view, slot);
        }

        [Test]
        public void WeaponQueriesMissingEquipmentOrDefinitionKeepFailureOutputs()
        {
            WeaponCatalog table = WeaponTableFor(3, 1.25f);
            WorldState world = EquippedWorld(3, out int slot);
            var facts = new BattleEntityViewFacts(world, _buffer, table, () => 0, () => 1f);
            var view = new BattleEntityView(world, table, null, (location, parent) => null);
            foreach (int selected in new[] { -1, SimConstants.WeaponSlotsPerEntity })
            {
                world.Entities[slot].SelectedWeapon = selected;
                AssertWeaponUnavailable(facts, view, slot);
            }
            world.Entities[slot].SelectedWeapon = 0;
            world.Weapons[slot * SimConstants.WeaponSlotsPerEntity].State = WeaponPhase.Unequipped;
            AssertWeaponUnavailable(facts, view, slot);
            world.Weapons[slot * SimConstants.WeaponSlotsPerEntity].State = WeaponPhase.Ready;
            world.Weapons[slot * SimConstants.WeaponSlotsPerEntity].WeaponDefId = 4;
            AssertWeaponUnavailable(facts, view, slot);
        }

        private static void AssertWeaponUnavailable(BattleEntityViewFacts facts, BattleEntityView view, int slot)
        {
            Assert.IsFalse(facts.TryGetSpreadDegrees(slot, out float spread));
            Assert.AreEqual(0f, spread);
            Assert.IsFalse(facts.TryGetWeaponDefId(slot, out int id));
            Assert.AreEqual(-1, id);
            Assert.IsFalse(view.TryGetSpreadDegrees(slot, out spread));
            Assert.AreEqual(0f, spread);
            Assert.IsFalse(view.TryGetWeaponDefId(slot, out id));
            Assert.AreEqual(-1, id);
        }

    }
}
