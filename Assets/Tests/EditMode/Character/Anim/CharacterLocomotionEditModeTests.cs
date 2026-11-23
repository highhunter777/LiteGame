using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using System.Linq;
using LiteSim.Combat.Config;
using LiteSim.Determinism;
using LiteSim.Input;
using LiteSim.Simulation;
using LiteSim.Weapons;
using LiteSim.World;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiteGame.Tests.EditMode
{
    [Category("ClientSimplification")]
    public sealed class CharacterLocomotionEditModeTests : UnityTestBase
    {
        private const float Step = 1f / 60f;
        private CharacterLocomotionDriver _driver;
        private SimWorldState _world;
        private long _entityId;
        private BattleEntityView _view;
        private GameObject _body;
        private Animator _animator;

        private void Build(float aimSpeed = 2f, WeaponTable weapons = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NativeAnimatorContract.ViewPrefabPath);
            Assert.IsNotNull(prefab);
            _world = new SimWorldState();
            long id = _world.Spawn(new EntitySlot { Hp = 100, Pos = default, Yaw = 0f }, out _);
            _entityId = id;
            _view = new BattleEntityView(_world, weapons ?? WeaponConfig.Loaded, null, (path, parent) => Scope.Track(Object.Instantiate(prefab, parent)));
            _view.AlignLocal(id);
            _view.Tick(Step);
            Assert.IsTrue(_view.TryGetView(0, out _body));
            _animator = _body.GetComponent<Animator>();
            _driver = new CharacterLocomotionDriver(_view, aimSpeed);
            _driver.Tick(Step);
        }

        [TearDown]
        public void ReleaseDriver() => _driver?.Dispose();

        private void Advance(Vector3 velocity, int frames = 90)
        {
            for (int i = 0; i < frames; i++)
            {
                _body.transform.position += velocity * Step;
                _driver.Tick(Step);
                _animator.Update(Step);
            }
        }

        private void State(string name, int layer = 0)
            => Assert.IsTrue(_animator.GetCurrentAnimatorStateInfo(layer).IsName((layer == 0 ? "Base." : "ReloadUpper.") + name), name);

        [TestCase(0f, NativeAnimatorContract.IdleClip)]
        [TestCase(2.5f, NativeAnimatorContract.WalkClip)]
        [TestCase(5f, NativeAnimatorContract.RunClip)]
        public void DriverMeasuresSpeedAndNativeTreeSelectsActualClip(float speed, string clip)
        {
            Build();
            Advance(Vector3.forward * speed);
            State(NativeAnimatorContract.LocomotionState);
            Assert.AreEqual(speed, _animator.GetFloat(NativeAnimatorContract.Speed), 0.002f);
            var clips = _animator.GetCurrentAnimatorClipInfo(0);
            Assert.AreEqual(1f, clips.Where(c => c.clip.name == clip).Sum(c => c.weight), 0.002f);
            if (speed > 0f)
            {
                var foot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Vector3 before = foot.localPosition;
                Quaternion rotation = foot.localRotation;
                Advance(Vector3.forward * speed, 8);
                Assert.Greater(Vector3.Distance(before, foot.localPosition) + Quaternion.Angle(rotation, foot.localRotation), 0.001f, "selected clip actually samples bones");
            }
            Advance(Vector3.zero);
            Assert.AreEqual(0f, _animator.GetFloat(NativeAnimatorContract.Speed), 0.002f);
        }

        [TestCase(0f, 0f, 1f, NativeAnimatorContract.AimForwardClip)]
        [TestCase(90f, 1f, 0f, NativeAnimatorContract.AimRightClip)]
        [TestCase(-90f, -1f, 0f, NativeAnimatorContract.AimLeftClip)]
        [TestCase(180f, 0f, -1f, NativeAnimatorContract.AimBackClip)]
        public void AdsUsesActualFourDirectionalClip(float angle, float x, float z, string clip)
        {
            Build();
            _world.Entities[0].Flags |= EntityFlags.Aiming;
            Advance(_body.transform.TransformDirection(new Vector3(x, 0f, z)) * 2f);
            State(NativeAnimatorContract.CombatMoveState);
            Assert.AreEqual(0f, Mathf.DeltaAngle(angle, _animator.GetFloat(NativeAnimatorContract.MoveAngle)), 0.01f);
            Assert.AreEqual(1f, _animator.GetCurrentAnimatorClipInfo(0).Where(c => c.clip.name == clip).Sum(c => c.weight), 0.002f);
        }

        [Test]
        public void HipFireUsesAuthoritativeWindowAcrossMovingStoppingAndRelease()
        {
            Build();
            _world.Entities[0].FireStanceFrames = 20;
            Advance(Vector3.zero);
            State(NativeAnimatorContract.CombatIdleState);
            Advance(Vector3.forward * 3f);
            State(NativeAnimatorContract.CombatMoveState);
            Assert.IsFalse(_animator.GetBool(NativeAnimatorContract.IsReloading));
            Advance(Vector3.zero);
            State(NativeAnimatorContract.CombatIdleState);
            _world.Entities[0].Flags |= EntityFlags.Aiming;
            _world.Entities[0].FireStanceFrames = 0;
            Advance(Vector3.zero);
            State(NativeAnimatorContract.CombatIdleState);
            _world.Entities[0].Flags &= ~EntityFlags.Aiming;
            Advance(Vector3.zero);
            State(NativeAnimatorContract.LocomotionState);
        }

        [Test]
        public void ReloadIsIndependentUpperLayerAndDeathThenRevivalResetFacts()
        {
            Build();
            int selected = _world.Entities[0].SelectedWeapon;
            _world.Weapons[selected].State = WeaponSlotState.Reloading;
            Advance(Vector3.forward * 2.5f);
            State(NativeAnimatorContract.LocomotionState);
            State(NativeAnimatorContract.ReloadState, 1);
            Assert.IsTrue(_animator.GetBool(NativeAnimatorContract.IsReloading));
            _world.Entities[0].Flags |= EntityFlags.Aiming;
            Advance(Vector3.zero);
            State(NativeAnimatorContract.CombatIdleState);
            State(NativeAnimatorContract.ReloadState, 1);
            _world.Entities[0].Hp = 0;
            Advance(Vector3.zero);
            State(NativeAnimatorContract.DeathState);
            State(NativeAnimatorContract.EmptyState, 1);
            Assert.IsFalse(_animator.GetBool(NativeAnimatorContract.CombatStance));
            Assert.IsFalse(_animator.GetBool(NativeAnimatorContract.IsReloading));
            _world.Entities[0].Hp = 100;
            _world.Entities[0].Flags = 0;
            _world.Weapons[selected].State = WeaponSlotState.Ready;
            Advance(Vector3.zero);
            State(NativeAnimatorContract.LocomotionState);
        }

        [TestCase(1f, 2f)]
        [TestCase(4f, 1f)]
        public void AimRateUsesInstanceSpeed(float aimSpeed, float expected)
        {
            Build(aimSpeed);
            _world.Entities[0].Flags |= EntityFlags.Aiming;
            Advance(Vector3.forward * 2f);
            Assert.AreEqual(expected, _animator.GetFloat(NativeAnimatorContract.AimRate), 0.002f);
        }

        [Test]
        public void DisposeAndDisabledViewResetParametersAndAllowCleanRebind()
        {
            Build();
            _world.Entities[0].Flags |= EntityFlags.Aiming;
            Advance(Vector3.forward * 2f);
            var posture = _body.GetComponent<CharacterAnimatorPosture>();
            Assert.IsNotNull(posture);
            _body.SetActive(false);
            _driver.Tick(Step);
            Assert.AreEqual(0, _driver.AnimatedViews);
            Assert.IsFalse(posture.enabled);
            Assert.IsFalse(_animator.GetBool(NativeAnimatorContract.CombatStance));
            _world.Entities[0].Flags = 0;
            _body.SetActive(true);
            Advance(Vector3.zero);
            Assert.AreEqual(1, _driver.AnimatedViews);
            Assert.IsTrue(posture.enabled);
            Assert.AreEqual(1, _body.GetComponents<CharacterAnimatorPosture>().Length);
            State(NativeAnimatorContract.LocomotionState);
            _driver.Dispose();
            Assert.IsFalse(posture.enabled);
            Assert.Throws<ObjectDisposedException>(() => _driver.Tick(Step));
        }

        [TestCase(2.5f)]
        [TestCase(3.5f)]
        [TestCase(5f)]
        public void NativeSamplingPhaseMatchesGroundSpeed(float speed)
        {
            Build();
            Advance(Vector3.forward * speed);
            float start = _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Advance(Vector3.forward * speed, 30);
            float actualPhaseRate = (_animator.GetCurrentAnimatorStateInfo(0).normalizedTime - start) / (30f * Step);
            var clips = _animator.runtimeAnimatorController.animationClips;
            float walk = clips.Single(c => c.name == NativeAnimatorContract.WalkClip).length;
            float run = clips.Single(c => c.name == NativeAnimatorContract.RunClip).length;
            float weightRun = Mathf.Clamp01((speed - 2.5f) / 2f);
            float groundPerCycle = (1f - weightRun) * walk * 2.5f + weightRun * run * 5f;
            Assert.AreEqual(speed, actualPhaseRate * groundPerCycle, 0.03f, "native evaluated cycles, not only configured timeScale, conserve ground distance");
        }

        [TestCase(false, 0.59f, false)]
        [TestCase(false, 0.6f, true)]
        [TestCase(true, 0.31f, true)]
        [TestCase(true, 0.3f, false)]
        public void MovementLatchRetainsHysteresis(bool previous, float speed, bool expected)
            => Assert.AreEqual(expected, LocomotionBlendMath.UpdateLatch(previous, speed));
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(240)]
        public void ReloadRateAndActualSamplingUseInstanceWeaponDuration(int reloadFrames)
        {
            var table = WeaponTable.Default;
            var d = WeaponConfig.DefaultRifle;
            table.SetRow(d.Id, d.Damage, d.Rpm, d.MagazineSize, d.ReserveAmmo, d.MaxReserveAmmo,
                reloadFrames, d.Range, d.Spread, d.Pellets, d.SwitchFrames, d.Automatic);
            Build(weapons: table);
            WeaponSystem.Run(_world, Array.Empty<SimInputFrame>(), table);
            _world.Weapons[0].State = WeaponSlotState.Reloading;
            Advance(Vector3.forward * 2.5f);
            State(NativeAnimatorContract.ReloadState, 1);
            float seconds = _animator.runtimeAnimatorController.animationClips.Single(c => c.name == NativeAnimatorContract.ReloadClip).length;
            float expected = Mathf.Clamp(seconds / (reloadFrames / (float)SimConfig.TickRate), NativeAnimatorContract.ReloadRateMin, NativeAnimatorContract.ReloadRateMax);
            Assert.AreEqual(expected, _animator.GetFloat(NativeAnimatorContract.ReloadRate), 0.001f);
            float phase = _animator.GetCurrentAnimatorStateInfo(1).normalizedTime;
            Advance(Vector3.forward * 2.5f, 30);
            float actual = (_animator.GetCurrentAnimatorStateInfo(1).normalizedTime - phase) / (30f * Step);
            Assert.AreEqual(expected / seconds, actual, 0.002f, "actual upper-layer sampling follows instance reload duration and clamp");
            State(NativeAnimatorContract.LocomotionState);
        }

        [Test]
        public void EmptyMagazineAuthoritativeTriggerHasNoFireEventButStillEntersNativeCombatStance()
        {
            var table = WeaponTable.Default;
            Build(weapons: table);
            WeaponSystem.Run(_world, Array.Empty<SimInputFrame>(), table);
            _world.Weapons[0].MagAmmo = 0;
            _world.Weapons[0].ReserveAmmo = 0;
            var input = new[] { new SimInputFrame { EntityId = _entityId, AimPointX = 100f, AimPointY = 1f, Buttons = SimInputFrame.ButtonFire } };
            LiteSim.Input.InputSystem.Run(_world, input, CombatValues.Default);
            WeaponSystem.Run(_world, input, table);
            LiteSim.Combat.Shooting.ShootingSystem.Run(_world, new LiteSim.Map.SimMapData(), input, CombatValues.Default, table);
            Assert.Greater(_world.Entities[0].FireStanceFrames, 0);
            Assert.IsFalse(Enumerable.Range(0, _world.Events.Count).Any(i => _world.Events.Items[i].Kind == LiteSim.Combat.Events.FrameEventKind.Fire));
            Advance(Vector3.zero);
            Assert.IsTrue(_animator.GetBool(NativeAnimatorContract.CombatStance));
            State(NativeAnimatorContract.CombatIdleState);
            Assert.IsFalse(_animator.GetBool(NativeAnimatorContract.IsReloading));
        }

    }
}
