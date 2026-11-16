using LiteSim;
using LiteSim.Weapons;
using LiteGame.Modules.Battle.SubModules.ArenaSubModule.Reconcile;
using LiteGame.Modules.Battle.SubModules.ArenaSubModule.View;
using NUnit.Framework;

namespace LiteGame.Tests.EditMode.Sim
{
    public sealed class SimViewFactsEditModeTests
    {
        private SimWorldState _sim;
        private SnapshotInterpolationBuffer _buffer;
        private SimViewFacts _facts;
        private long _local;
        private int _identityCalls;
        private int _distanceCalls;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimWorldState();
            _buffer = new SnapshotInterpolationBuffer { RenderDelayFrames = 0 };
            _local = 0;
            _identityCalls = _distanceCalls = 0;
            _facts = new SimViewFacts(_sim, _buffer, () => { _identityCalls++; return _local; },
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
        [TestCase(SimConfig.MaxEntities)]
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
            _local = _sim.Spawn(new EntitySlot { Hp = 100 }, out int localSlot);
            const int remoteSlot = 32;
            var snapshot = new SimWorldStateSnapshot { Frame = 1 };
            snapshot.AliveBitmap[remoteSlot >> 5] = 1u << (remoteSlot & 31);
            snapshot.Entities[remoteSlot] = new EntitySnapshotEntry { Hp = 0 };
            _buffer.OnSnapshot(snapshot);
            Assert.IsTrue(_facts.IsDead(remoteSlot), "有效本地身份不把另一槽当本地");
            Assert.AreEqual(2, _identityCalls);
            _sim.Despawn(_local);
            for (int i = 1; i < SimConfig.MaxEntities; i++)
                _sim.Spawn(new EntitySlot { Hp = 100 }, out _);
            long replacement = _sim.Spawn(new EntitySlot { Hp = 100 }, out int replacementSlot);
            Assert.AreEqual(localSlot, replacementSlot);
            Assert.AreNotEqual(_local, replacement);
            snapshot.AliveBitmap[localSlot >> 5] |= 1u << (localSlot & 31);
            snapshot.Entities[localSlot] = new EntitySnapshotEntry { Hp = 0 };
            Assert.IsTrue(_facts.IsDead(localSlot), "旧 generation 失效，不能误读复用槽的预测态");
            snapshot.AliveBitmap[remoteSlot >> 5] = 0u;
            AssertUnavailable(remoteSlot);
        }

        [Test]
        public void RemotePresenceUsesBitmapAndReadsCurrentRenderSnapshot()
        {
            var first = new SimWorldStateSnapshot { Frame = 10 };
            first.Entities[0] = new EntitySnapshotEntry { Hp = 0, Flags = EntityFlags.Aiming, LifeStartFrame = 7 };
            _buffer.OnSnapshot(first);
            AssertUnavailable(0);
            first.AliveBitmap[0] = 1u;
            Assert.IsTrue(_facts.IsDead(0));
            Assert.IsTrue(_facts.IsAiming(0));
            var next = new SimWorldStateSnapshot { Frame = 20 };
            next.AliveBitmap[0] = 1u;
            next.Entities[0] = new EntitySnapshotEntry { Hp = 100, LifeStartFrame = 20 };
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
            _local = _sim.Spawn(new EntitySlot { Hp = 0, Flags = EntityFlags.Aiming,
                FireStanceFrames = 2, LifeStartFrame = 12, InvulnerableUntilFrame = 31 }, out int slot);
            _sim.Frame = 30;
            _sim.Weapons[slot * SimConfig.WeaponSlotsPerEntity].State = WeaponSlotState.Reloading;
            var snapshot = new SimWorldStateSnapshot { Frame = 40 };
            snapshot.AliveBitmap[slot >> 5] |= 1u << (slot & 31);
            snapshot.Entities[slot] = new EntitySnapshotEntry { Hp = 100, LifeStartFrame = 4 };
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
            _local = _sim.Spawn(new EntitySlot { Hp = 100, InvulnerableUntilFrame = 31 }, out int slot);
            _sim.Frame = 31 + offset;
            Assert.AreEqual(offset < 0, _facts.IsProtected(slot));
            var snapshot = new SimWorldStateSnapshot { Frame = 71 + offset };
            snapshot.AliveBitmap[0] = 1u;
            snapshot.Entities[slot] = new EntitySnapshotEntry { InvulnerableUntilFrame = 71 };
            _buffer.OnSnapshot(snapshot);
            _sim.Frame = 0;
            _local = 0;
            Assert.AreEqual(offset < 0, _facts.IsProtected(slot));
        }

        [TestCase(-1)]
        [TestCase(SimConfig.WeaponSlotsPerEntity)]
        public void InvalidLocalSelectedWeaponDoesNotReadRemoteReload(int selected)
        {
            _local = _sim.Spawn(new EntitySlot { Hp = 100, SelectedWeapon = selected }, out int slot);
            var snapshot = new SimWorldStateSnapshot { Frame = 1 };
            snapshot.AliveBitmap[0] = 1u;
            snapshot.Entities[slot] = new EntitySnapshotEntry { ActionId = ActionIds.Reload };
            _buffer.OnSnapshot(snapshot);
            Assert.IsFalse(_facts.IsReloading(slot));
            _local = 0;
            Assert.IsTrue(_facts.IsReloading(slot));
            snapshot.Entities[slot].ActionId = ActionIds.None;
            Assert.IsFalse(_facts.IsReloading(slot));
        }
    }
}
