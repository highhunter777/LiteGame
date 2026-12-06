using System;
using System.Collections.Generic;
using LiteFramework.Adapters.Unity;
using UnityEngine;

namespace LiteFramework.Services.Pool
{
    /// <summary>可选池化生命周期钩子：组件实现本接口即可在借出/归还时自动复位状态（如粒子、拖尾、刚体）。</summary>
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }

    internal static class PoolCallbacks
    {
        private static readonly List<IPoolable> s_buffer = new List<IPoolable>(4);

        public static void NotifySpawn(GameObject go)
        {
            s_buffer.Clear();
            go.GetComponents(s_buffer);
            for (int i = 0; i < s_buffer.Count; i++) s_buffer[i].OnSpawn();
            s_buffer.Clear();
        }

        public static void NotifyDespawn(GameObject go)
        {
            s_buffer.Clear();
            go.GetComponents(s_buffer);
            for (int i = 0; i < s_buffer.Count; i++) s_buffer[i].OnDespawn();
            s_buffer.Clear();
        }
    }

    /// <summary>
    /// 轻量生产级多 Prefab GameObject 对象池：
    /// - 直接按 <c>prefab.GetInstanceID()</c>（int）分桶，无字符串 key、零组件侵入；
    /// - 支持 Prewarm 预热、Spawn 一步设父级/位姿后再激活、可选 <see cref="IPoolable"/> 钩子与防误还校验。
    /// </summary>
    public sealed class GameObjectPool : IDisposable
    {
        public const string RootName = "[GameObjectPool]";

        private readonly Dictionary<int, Stack<GameObject>> _buckets = new Dictionary<int, Stack<GameObject>>(16);
        private readonly Dictionary<GameObject, int> _owned = new Dictionary<GameObject, int>(32);
        private readonly HashSet<GameObject> _inPool = new HashSet<GameObject>();
        private readonly List<GameObject> _deadKeys = new List<GameObject>(8);
        private readonly bool _ownsRoot;
        private Transform _root;

        public GameObjectPool(Transform root = null, int maxIdlePerPrefab = 32)
        {
            MaxIdlePerPrefab = Math.Max(1, maxIdlePerPrefab);
            _ownsRoot = root == null;
            _root = root != null ? root : new GameObject(RootName).transform;
            if (_ownsRoot && Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_root.gameObject);
            _root.gameObject.SetActive(false);
        }

        public int MaxIdlePerPrefab { get; }

        /// <summary>预热指定数量实例到闲置池（不触发激活闪烁）。</summary>
        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;
            int id = prefab.GetInstanceID();
            var bucket = GetOrCreateBucket(id);
            int target = Math.Min(MaxIdlePerPrefab, bucket.Count + count);
            while (bucket.Count < target)
            {
                var go = UnityEngine.Object.Instantiate(prefab, _root, false);
                go.SetActive(false);
                _owned[go] = id;
                _inPool.Add(go);
                bucket.Push(go);
            }
        }

        /// <summary>借出实例：优先复用池中闲置件，否则实例化 prefab；prefab 为 null 时返回 null。</summary>
        public GameObject Spawn(GameObject prefab, Transform parent = null)
            => SpawnCore(prefab, hasPose: false, default, Quaternion.identity, parent, out _);

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
            => SpawnCore(prefab, hasPose: true, position, rotation, parent, out _);

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent, out bool created)
            => SpawnCore(prefab, hasPose: true, position, rotation, parent, out created);

        public GameObject Spawn(GameObject prefab, Transform parent, out bool created)
            => SpawnCore(prefab, hasPose: false, default, Quaternion.identity, parent, out created);

        /// <summary>仅在池中已有闲置件时借出（零实例化）。</summary>
        public bool TryGet(GameObject prefab, out GameObject go, Transform parent = null)
        {
            if (prefab != null && TryPopLive(prefab.GetInstanceID(), out go))
            {
                Activate(go, hasPose: false, default, Quaternion.identity, parent);
                return true;
            }
            go = null;
            return false;
        }

        /// <summary>归还实例到池；外来物或重复归还将抛出异常，超上限则直接销毁。</summary>
        public void Release(GameObject go)
        {
            if (go == null) throw new ArgumentNullException(nameof(go));
            if (!_owned.TryGetValue(go, out int id))
                throw new InvalidOperationException("该 GameObject 不是本池产物");
            if (_inPool.Contains(go))
                throw new InvalidOperationException($"GameObject '{go.name}' 已在池中，禁止重复归还");

            PoolCallbacks.NotifyDespawn(go);

            var bucket = GetOrCreateBucket(id);
            if (bucket.Count >= MaxIdlePerPrefab)
            {
                _owned.Remove(go);
                UnityObjects.Destroy(go);
                return;
            }

            go.SetActive(false);
            if (_root != null) go.transform.SetParent(_root, false);
            _inPool.Add(go);
            bucket.Push(go);
        }

        public int PooledTotal
        {
            get
            {
                int total = 0;
                foreach (var bucket in _buckets.Values) total += bucket.Count;
                return total;
            }
        }

        public int PooledCount(GameObject prefab)
            => prefab != null && _buckets.TryGetValue(prefab.GetInstanceID(), out var bucket) ? bucket.Count : 0;

        /// <summary>销毁全部闲置实例并清理已外部销毁的悬空登记；在用对象不受影响。</summary>
        public void Clear()
        {
            foreach (var bucket in _buckets.Values)
            {
                while (bucket.Count > 0)
                {
                    var go = bucket.Pop();
                    _inPool.Remove(go);
                    if (!ReferenceEquals(go, null))
                    {
                        _owned.Remove(go);
                        if (go != null) UnityObjects.Destroy(go);
                    }
                }
            }

            _deadKeys.Clear();
            foreach (var pair in _owned)
                if (pair.Key == null) _deadKeys.Add(pair.Key);
            for (int i = 0; i < _deadKeys.Count; i++)
                _owned.Remove(_deadKeys[i]);
        }

        /// <summary>排空闲置件并销毁自建池根；外部注入根归调用方。</summary>
        public void Dispose()
        {
            Clear();
            if (_ownsRoot && _root != null)
            {
                var root = _root;
                _root = null;
                UnityObjects.Destroy(root.gameObject);
            }
        }

        private GameObject SpawnCore(GameObject prefab, bool hasPose, Vector3 position, Quaternion rotation, Transform parent, out bool created)
        {
            if (prefab == null)
            {
                created = false;
                return null;
            }

            int id = prefab.GetInstanceID();
            if (TryPopLive(id, out var pooled))
            {
                created = false;
                Activate(pooled, hasPose, position, rotation, parent);
                return pooled;
            }

            created = true;
            var go = hasPose
                ? UnityEngine.Object.Instantiate(prefab, position, rotation, parent)
                : UnityEngine.Object.Instantiate(prefab, parent, false);
            _owned[go] = id;
            if (!go.activeSelf) go.SetActive(true);
            PoolCallbacks.NotifySpawn(go);
            return go;
        }

        private bool TryPopLive(int id, out GameObject go)
        {
            if (_buckets.TryGetValue(id, out var bucket))
            {
                while (bucket.Count > 0)
                {
                    var candidate = bucket.Pop();
                    _inPool.Remove(candidate);
                    if (candidate != null)
                    {
                        go = candidate;
                        return true;
                    }
                    if (!ReferenceEquals(candidate, null)) _owned.Remove(candidate);
                }
            }
            go = null;
            return false;
        }

        private Stack<GameObject> GetOrCreateBucket(int id)
        {
            if (!_buckets.TryGetValue(id, out var bucket))
            {
                bucket = new Stack<GameObject>(4);
                _buckets.Add(id, bucket);
            }
            return bucket;
        }

        private static void Activate(GameObject go, bool hasPose, Vector3 position, Quaternion rotation, Transform parent)
        {
            go.transform.SetParent(parent, false);
            if (hasPose) go.transform.SetPositionAndRotation(position, rotation);
            go.SetActive(true);
            PoolCallbacks.NotifySpawn(go);
        }
    }

    /// <summary>
    /// 泛型单 Prefab 组件池：构造时绑定 <typeparamref name="T"/> Prefab，
    /// 借出直接返回 <typeparamref name="T"/>（无字典查找、无重复 GetComponent），适合飘字、血条、UI 列表行等高频场景。
    /// </summary>
    public sealed class ComponentPool<T> : IDisposable where T : Component
    {
        private readonly T _prefab;
        private readonly Stack<T> _idle = new Stack<T>(8);
        private readonly HashSet<T> _owned = new HashSet<T>();
        private readonly HashSet<T> _inPool = new HashSet<T>();
        private readonly bool _ownsRoot;
        private Transform _root;

        public ComponentPool(T prefab, Transform root = null, int maxIdle = 32)
        {
            _prefab = prefab != null ? prefab : throw new ArgumentNullException(nameof(prefab));
            MaxIdle = Math.Max(1, maxIdle);
            _ownsRoot = root == null;
            _root = root != null ? root : new GameObject($"[Pool<{typeof(T).Name}>]").transform;
            if (_ownsRoot && Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_root.gameObject);
            _root.gameObject.SetActive(false);
        }

        public int MaxIdle { get; }
        public int PooledCount => _idle.Count;

        public void Prewarm(int count)
        {
            int target = Math.Min(MaxIdle, _idle.Count + Math.Max(0, count));
            while (_idle.Count < target)
            {
                var inst = UnityEngine.Object.Instantiate(_prefab, _root, false);
                inst.gameObject.SetActive(false);
                _owned.Add(inst);
                _inPool.Add(inst);
                _idle.Push(inst);
            }
        }

        public T Spawn(Transform parent = null)
            => SpawnCore(hasPose: false, default, Quaternion.identity, parent);

        public T Spawn(Vector3 position, Quaternion rotation, Transform parent = null)
            => SpawnCore(hasPose: true, position, rotation, parent);

        public void Release(T instance)
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            if (!_owned.Contains(instance))
                throw new InvalidOperationException($"该 {typeof(T).Name} 不是本池产物");
            if (_inPool.Contains(instance))
                throw new InvalidOperationException($"{typeof(T).Name} '{instance.name}' 已在池中，禁止重复归还");

            var go = instance.gameObject;
            PoolCallbacks.NotifyDespawn(go);

            if (_idle.Count >= MaxIdle)
            {
                _owned.Remove(instance);
                UnityObjects.Destroy(go);
                return;
            }

            go.SetActive(false);
            if (_root != null) instance.transform.SetParent(_root, false);
            _inPool.Add(instance);
            _idle.Push(instance);
        }

        public void Clear()
        {
            while (_idle.Count > 0)
            {
                var inst = _idle.Pop();
                _inPool.Remove(inst);
                if (!ReferenceEquals(inst, null))
                {
                    _owned.Remove(inst);
                    if (inst != null) UnityObjects.Destroy(inst.gameObject);
                }
            }
            _owned.RemoveWhere(inst => inst == null);
        }

        public void Dispose()
        {
            Clear();
            if (_ownsRoot && _root != null)
            {
                var root = _root;
                _root = null;
                UnityObjects.Destroy(root.gameObject);
            }
        }

        private T SpawnCore(bool hasPose, Vector3 position, Quaternion rotation, Transform parent)
        {
            while (_idle.Count > 0)
            {
                var pooled = _idle.Pop();
                _inPool.Remove(pooled);
                if (pooled != null)
                {
                    pooled.transform.SetParent(parent, false);
                    if (hasPose) pooled.transform.SetPositionAndRotation(position, rotation);
                    pooled.gameObject.SetActive(true);
                    PoolCallbacks.NotifySpawn(pooled.gameObject);
                    return pooled;
                }
                if (!ReferenceEquals(pooled, null)) _owned.Remove(pooled);
            }

            var inst = hasPose
                ? UnityEngine.Object.Instantiate(_prefab, position, rotation, parent)
                : UnityEngine.Object.Instantiate(_prefab, parent, false);
            _owned.Add(inst);
            if (!inst.gameObject.activeSelf) inst.gameObject.SetActive(true);
            PoolCallbacks.NotifySpawn(inst.gameObject);
            return inst;
        }
    }
}
