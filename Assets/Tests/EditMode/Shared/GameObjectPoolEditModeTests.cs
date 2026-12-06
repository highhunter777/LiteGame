using System;
using LiteFramework.Services.Pool;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;

namespace LiteGame.Tests.EditMode
{
    /// <summary>生产级 GameObjectPool（按 Prefab 分桶）与 ComponentPool&lt;T&gt; 契约测试。</summary>
    [Category("ClientSimplification")]
    public sealed class GameObjectPoolEditModeTests : UnityTestBase
    {
        private GameObjectPool _pool;
        private GameObject _prefab;

        [SetUp]
        public void NewPool()
        {
            _pool = new GameObjectPool(Scope.CreateGameObject("[TestPoolRoot]").transform);
            _prefab = Scope.CreateGameObject("PoolPrefab");
        }

        [TearDown]
        public void DisposePool() => _pool.Dispose();

        [Test]
        public void 取用产物_不往实例补组件()
        {
            var go = _pool.Spawn(_prefab);

            Assert.AreEqual(1, go.GetComponents<Component>().Length, "池产物只有 Transform——运行期不挂组件");
            Assert.AreEqual(0, _pool.PooledCount(_prefab), "借出未归还：桶空");
        }

        [Test]
        public void 归还后同Prefab复用_同一实例()
        {
            var first = _pool.Spawn(_prefab);
            _pool.Release(first);

            Assert.AreEqual(1, _pool.PooledCount(_prefab), "归还入桶");
            Assert.IsTrue(_pool.TryGet(_prefab, out var again), "桶命中");
            Assert.AreSame(first, again, "复用同一实例，不重建");
        }

        [Test]
        public void 预热_入池数量正确且零新建复用()
        {
            _pool.Prewarm(_prefab, 3);
            Assert.AreEqual(3, _pool.PooledCount(_prefab));

            var go = _pool.Spawn(_prefab, null, out bool created);
            Assert.IsNotNull(go);
            Assert.IsFalse(created, "预热命中不应新建");
            Assert.AreEqual(2, _pool.PooledCount(_prefab));
        }

        [Test]
        public void 外来物与重复归还_抛且不入池()
        {
            var stranger = Scope.CreateGameObject("stranger");
            Assert.Throws<InvalidOperationException>(() => _pool.Release(stranger));
            Assert.AreEqual(0, _pool.PooledTotal, "外来物不得进任何桶");

            var owned = _pool.Spawn(_prefab);
            _pool.Release(owned);
            Assert.Throws<InvalidOperationException>(() => _pool.Release(owned), "重复归还必须抛");
        }

        [Test]
        public void 缺失Prefab返回null()
        {
            Assert.IsNull(_pool.Spawn(null));
            Assert.AreEqual(0, _pool.PooledCount(null));
        }

        [Test]
        public void 外部销毁后_释放面不抛()
        {
            var go = _pool.Spawn(_prefab);
            UnityEngine.Object.DestroyImmediate(go);

            Assert.DoesNotThrow(() => _pool.Clear(), "悬空桶键不阻断释放面");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepeatedBorrowSetsParentAndPoseBeforeOnEnableAndInvokesPoolable(bool explicitParent)
        {
            Transform expected = explicitParent ? Scope.CreateGameObject("BorrowParent").transform : null;
            var go = _pool.Spawn(_prefab, expected);
            var probe = go.AddComponent<PoolEnableProbe>();
            for (int i = 0; i < 3; i++)
            {
                _pool.Release(go);
                Assert.IsFalse(go.activeInHierarchy);
                Assert.AreEqual(i + 1, probe.DespawnCalls);

                probe.ExpectedParent = expected;
                probe.Calls = 0;
                var targetPos = new Vector3(1f + i, 2f, 3f);
                var borrowed = _pool.Spawn(_prefab, targetPos, Quaternion.identity, expected, out bool created);
                Assert.IsFalse(created);
                Assert.AreSame(go, borrowed);
                Assert.IsTrue(go.activeInHierarchy);
                Assert.AreEqual(expected, go.transform.parent);
                Assert.AreEqual(targetPos, go.transform.position);
                Assert.AreEqual(1, probe.Calls);
                Assert.IsTrue(probe.CorrectParentAtEnable);
                Assert.AreEqual(i + 1, probe.SpawnCalls);
            }
        }

        [Test]
        public void 泛型组件池_预热复用位姿与防误还()
        {
            var template = Scope.CreateGameObject("CompPrefab").AddComponent<PoolEnableProbe>();
            var parent = Scope.CreateGameObject("CompParent").transform;
            using var compPool = new ComponentPool<PoolEnableProbe>(template, Scope.CreateGameObject("[CompPoolRoot]").transform, maxIdle: 4);

            compPool.Prewarm(2);
            Assert.AreEqual(2, compPool.PooledCount);

            var pos = new Vector3(3f, 4f, 5f);
            var first = compPool.Spawn(pos, Quaternion.identity, parent);
            Assert.AreEqual(1, compPool.PooledCount);
            Assert.AreEqual(parent, first.transform.parent);
            Assert.AreEqual(pos, first.transform.position);
            Assert.AreEqual(1, first.SpawnCalls);

            compPool.Release(first);
            Assert.AreEqual(1, first.DespawnCalls);
            Assert.AreEqual(2, compPool.PooledCount);
            Assert.Throws<InvalidOperationException>(() => compPool.Release(first), "重复归还必须抛");

            var reused = compPool.Spawn(parent);
            Assert.AreSame(first, reused, "应直接复用同一组件实例");
            Assert.AreEqual(2, reused.SpawnCalls);

            var stranger = Scope.CreateGameObject("StrangerComp").AddComponent<PoolEnableProbe>();
            Assert.Throws<InvalidOperationException>(() => compPool.Release(stranger));
        }
    }

    [ExecuteAlways]
    public sealed class PoolEnableProbe : MonoBehaviour, IPoolable
    {
        internal Action Enabled;
        internal Transform ExpectedParent;
        internal int Calls;
        internal int SpawnCalls;
        internal int DespawnCalls;
        internal bool CorrectParentAtEnable;

        private void OnEnable()
        {
            Calls++;
            CorrectParentAtEnable = transform.parent == ExpectedParent && gameObject.activeInHierarchy;
            Enabled?.Invoke();
        }

        public void OnSpawn() => SpawnCalls++;
        public void OnDespawn() => DespawnCalls++;
    }
}
