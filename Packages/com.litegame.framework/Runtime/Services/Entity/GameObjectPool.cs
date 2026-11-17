using System;
using System.Collections.Generic;
using LiteFramework.Adapters.Unity.Objects;
using LiteFramework.Core.Pool;
using LiteFramework.Hosting.Lifecycle;
using UnityEngine;

namespace LiteFramework.Services.Entity
{
    /// <summary>按资源键分桶的 GameObject 池；闲置对象停放在 inactive 根下。</summary>
    public sealed class GameObjectPool
    {
        public const string RootName = "[GameObjectPool]";
        private readonly Dictionary<string, ObjectPool<GameObject>> _buckets = new Dictionary<string, ObjectPool<GameObject>>(8);
        private readonly Dictionary<GameObject, string> _keys = new Dictionary<GameObject, string>(32);
        private readonly List<GameObject> _deadKeys = new List<GameObject>(8);
        private readonly bool _ownsRoot;
        private Transform _root;

        public GameObjectPool(Transform root = null, int maxIdlePerKey = 32)
        {
            MaxIdlePerKey = Math.Max(1, maxIdlePerKey);
            _ownsRoot = root == null;
            _root = root != null ? root : new GameObject(RootName).transform;
            if (_ownsRoot && Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_root.gameObject);
            _root.gameObject.SetActive(false);
        }

        public int MaxIdlePerKey { get; }

        /// <summary>借出时先设置父级（含 null），再激活；工厂返回 null 原样透传。</summary>
        public GameObject Get(string key, Func<GameObject> create, Transform parent = null)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (create == null) throw new ArgumentNullException(nameof(create));
            return Activate(GetBucket(key, create).Acquire(), parent);
        }

        public bool TryGet(string key, out GameObject go, Transform parent = null)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            go = null;
            if (!_buckets.TryGetValue(key, out var bucket) || bucket.UnusedCount == 0) return false;
            go = Activate(bucket.Acquire(), parent);
            return go != null;
        }

        private static GameObject Activate(GameObject go, Transform parent)
        {
            if (go == null) return null;
            go.transform.SetParent(parent, false);
            go.SetActive(true);
            return go;
        }

        public void Release(GameObject go)
        {
            if (go == null) throw new ArgumentNullException(nameof(go));
            if (!_keys.TryGetValue(go, out var key)) throw new InvalidOperationException("该 GameObject 不是本池产物");
            if (_root != null) go.transform.SetParent(_root, false);
            _buckets[key].Release(go);
        }

        public int PooledTotal
        {
            get
            {
                int total = 0;
                foreach (var bucket in _buckets.Values) total += bucket.UnusedCount;
                return total;
            }
        }

        public int PooledCount(string key) => _buckets.TryGetValue(key, out var bucket) ? bucket.UnusedCount : 0;

        /// <summary>尝试销毁每个闲置实例；在用对象不受影响。</summary>
        public void Clear()
        {
            List<Exception> failures = null;
            foreach (var bucket in new List<ObjectPool<GameObject>>(_buckets.Values))
                try { bucket.Clear(); }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            _deadKeys.Clear();
            foreach (var pair in _keys)
                if (pair.Key == null) _deadKeys.Add(pair.Key);
            foreach (var dead in _deadKeys) _keys.Remove(dead);
            if (failures != null) throw new AggregateException("GameObject 池清理失败", failures).Flatten();
        }

        /// <summary>排空闲置件并销毁自建根；注入根归调用方。池仍可再次借还。</summary>
        public void Dispose()
        {
            List<Exception> failures = null;
            try { Clear(); }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            if (_ownsRoot && _root != null)
            {
                var root = _root;
                try { UnityObjects.Destroy(root.gameObject); _root = null; }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            }
            if (failures != null) throw new AggregateException("GameObject 池释放失败", failures).Flatten();
        }

        private ObjectPool<GameObject> GetBucket(string key, Func<GameObject> create)
        {
            if (_buckets.TryGetValue(key, out var bucket)) return bucket;
            bucket = new ObjectPool<GameObject>(
                create: () =>
                {
                    var go = create != null ? create() : new GameObject(key);
                    if (go != null) _keys[go] = key;
                    return go;
                },
                onRelease: go => go.SetActive(false),
                onDestroy: go =>
                {
                    if (!ReferenceEquals(go, null)) _keys.Remove(go);
                    UnityObjects.Destroy(go);
                },
                maxIdle: MaxIdlePerKey,
                validateOnAcquire: go => go != null,
                statsName: $"GameObjectPool.{key}",
                diagnoseDoubleRelease: DevBuildFacts.IsDevelopment);
            _buckets.Add(key, bucket);
            return bucket;
        }
    }
}
