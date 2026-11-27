using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using LiteGame.Battle.World.View.Presentation.Entities;
using System.Collections;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Content.Loading;
using LiteGame.Battle.Combat.Characters;
using LiteSim.Weapon;
using LiteSim.World;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiteGame.Tests.UI.PlayMode
{
    [Category("ClientSimplification")]
    public sealed class AnimationResourcePlayModeTests
    {
        private PlayModeTestScope _scope;
        private AssetLease<GameObject> _lease;
        private CharacterLocomotionDriver _driver;
        private float _timeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _scope = new PlayModeTestScope(nameof(AnimationResourcePlayModeTests));
            _timeScale = Time.timeScale;
            var init = TestContent.InitAsync();
            yield return Wait(init);
            init.GetAwaiter().GetResult();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = _timeScale;
            _driver?.Dispose();
            _driver = null;
            yield return _scope.DisposeAsync();
            _lease?.Dispose();
            _lease = null;
        }

        private IEnumerator Load()
        {
            var load = TestContent.Content.AcquireAsync<GameObject>(NativeAnimatorContract.ViewPrefabPath);
            while (load.Status == UniTaskStatus.Pending) yield return null;
            _lease = load.GetAwaiter().GetResult();
            Assert.IsNotNull(_lease.Asset);
        }

        [UnityTest]
        public IEnumerator RealContentNativeAnimatorSamplesWhileTimeScaleZeroAndReleasesOwner()
        {
            yield return Load();
            var world = new WorldState();
            long id = world.Spawn(new EntityState { Hp = 100 }, out _);
            var view = new BattleEntityView(world, WeaponCatalogPort.Loaded, null,
                (path, parent) => _scope.Track(Object.Instantiate(_lease.Asset, parent)));
            view.AlignLocal(id);
            view.Tick(0.02f);
            Assert.IsTrue(view.TryGetView(0, out var body));
            var animator = body.GetComponent<Animator>();
            Assert.IsNotNull(animator.runtimeAnimatorController);
            _driver = new CharacterLocomotionDriver(view, 2f, gripCatalog: WeaponGripCatalog.LoadFromFile(WeaponGripCatalog.DefaultAssetPath));
            _driver.Tick(0.02f);
            animator.Play("Base.Locomotion", 0, 0f);
            Time.timeScale = 0f;
            float start = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            for (int i = 0; i < 12; i++) yield return null;
            Assert.Greater(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, start, "UnscaledTime native sampler advances during pause");
            world.Entities[0].FireStanceFrames = 10;
            _driver.Tick(0.02f);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Base.CombatIdle"));
            _driver.Dispose();
            var posture = body.GetComponent<CharacterAnimatorPosture>();
            Assert.IsFalse(posture.enabled);
            Assert.IsFalse(animator.GetBool(NativeAnimatorContract.CombatStance));
            Assert.DoesNotThrow(_driver.Dispose);
            Object.Destroy(body);
            yield return null;
            Assert.IsTrue(body == null);
        }

        [UnityTest]
        public IEnumerator DisableReuseRebindsOnePostureAndNoAccumulatedPitch()
        {
            yield return Load();
            var world = new WorldState();
            long id = world.Spawn(new EntityState { Hp = 100 }, out _);
            var view = new BattleEntityView(world, WeaponCatalogPort.Loaded, null,
                (path, parent) => _scope.Track(Object.Instantiate(_lease.Asset, parent)));
            view.AlignLocal(id);
            view.Tick(0.02f);
            view.TryGetView(0, out var body);
            var animator = body.GetComponent<Animator>();
            _driver = new CharacterLocomotionDriver(view, 2f, () => 0.25f,
                gripCatalog: WeaponGripCatalog.LoadFromFile(WeaponGripCatalog.DefaultAssetPath));
            world.Entities[0].Flags |= EntityFlags.Aiming;
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            for (int i = 0; i < 30; i++) { _driver.Tick(0.02f); yield return null; }
            float maxAngle = 0f;
            for (int i = 0; i < 45; i++)
            {
                _driver.Tick(0.02f);
                yield return new WaitForEndOfFrame();
                maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(chest.localRotation, Quaternion.identity));
            }
            Assert.Less(maxAngle, 100f, "late posture must not add pitch repeatedly across sampled frames");
            body.SetActive(false);
            _driver.Tick(0.02f);
            Assert.AreEqual(0, _driver.AnimatedViews);
            body.SetActive(true);
            world.Entities[0].Flags = 0;
            for (int i = 0; i < 20; i++) { _driver.Tick(0.02f); yield return null; }
            Assert.AreEqual(1, _driver.AnimatedViews);
            Assert.AreEqual(1, body.GetComponents<CharacterAnimatorPosture>().Length);
            Assert.IsTrue(body.GetComponent<CharacterAnimatorPosture>().enabled);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Base.Locomotion"));
        }

        [UnityTest]
        public IEnumerator GreyboxViewIsPresentButHasNoAnimatedSlot()
        {
            var world = new WorldState();
            long id = world.Spawn(new EntityState { Hp = 100 }, out _);
            var view = new BattleEntityView(world, new WeaponCatalog(), null, (path, parent) => _scope.CreateGameObject("Greybox"));
            view.AlignLocal(id);
            view.Tick(0.02f);
            _driver = new CharacterLocomotionDriver(view, 2f);
            Assert.DoesNotThrow(() => _driver.Tick(0.02f));
            Assert.AreEqual(1, view.ViewCount);
            Assert.AreEqual(0, _driver.AnimatedViews);
            yield return null;
        }

        private static IEnumerator Wait(UniTask task)
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status, "content initialization timed out");
        }
    }
}
