using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Lifecycle;
using UnityEngine;

namespace LiteFramework.Services.Entity
{
    public sealed class EntityHandle
    {
        public int Id { get; }
        public string Location { get; }
        public GameObject GameObject { get; internal set; }
        public ClientScope Scope { get; internal set; }
        private SubscriptionBag _subs;
        private bool _released;

        public SubscriptionBag Subscriptions
        {
            get
            {
                if (_released)
                {
                    const string message = "已回收实体的句柄不得再订阅事件";
                    if (DevBuildFacts.IsDevelopment) throw new InvalidOperationException($"Entity[{Id}]: {message}");
                    Log.Error($"Entity[{Id}]: {message}", LogTag.Entity);
                }
                return _subs ??= new SubscriptionBag();
            }
        }

        internal void DisposeSubscriptions()
        {
            _released = true;
            var subscriptions = _subs;
            _subs = null;
            subscriptions?.Dispose();
        }

        internal EntityHandle(int id, string location, GameObject go)
        { Id = id; Location = location; GameObject = go; }
    }

    /// <summary>实体句柄、在途显示与实例池的单一宿主。</summary>
    public sealed class EntityService : IModuleStats
    {
        private readonly GameObjectPool _pool;
        private readonly Dictionary<int, EntityHandle> _active = new Dictionary<int, EntityHandle>(16);
        private readonly Dictionary<int, bool> _inFlight = new Dictionary<int, bool>();
        private readonly Func<string, CancellationToken, UniTask<GameObject>> _loadPrefab;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private int _nextHandle = 1;

        public ClientScope HostScope { get; set; }
        public bool IsShutdown { get; private set; }
        public int DuplicateReturns { get; private set; }
        public int PooledTotal => _pool.PooledTotal;
        public int ActiveCount => _active.Count;
        public int InFlightCount => _inFlight.Count;
        public CancellationToken LifetimeToken { get; }

        public EntityService(Func<string, CancellationToken, UniTask<GameObject>> loadPrefab, Transform poolRoot = null)
        {
            _loadPrefab = loadPrefab ?? throw new ArgumentNullException(nameof(loadPrefab));
            _pool = new GameObjectPool(poolRoot);
            LifetimeToken = _lifetime.Token;
        }

        /// <summary>逐项回收活体、排空实例并释放自建池根；单项失败不阻断后续。</summary>
        public void Shutdown()
        {
            if (IsShutdown) return;
            IsShutdown = true;
            List<Exception> failures = null;
            try { _lifetime.Cancel(); }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            var handles = new List<int>(_active.Keys);
            for (int i = handles.Count - 1; i >= 0; i--)
            {
                try { HideInternal(handles[i]); }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            }
            _inFlight.Clear();
            try { _pool.Dispose(); }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            _lifetime.Dispose();
            if (failures != null) throw new AggregateException("实体服务关闭清理失败", failures).Flatten();
            Log.Info($"实体服务已关闭（回收 {handles.Count} 个活体，池已排空）", LogTag.Entity);
        }

        public int Reserve()
        {
            ThrowIfClosed();
            return _nextHandle++;
        }

        public UniTask<EntityHandle> ShowAsync(string location, Transform parent = null, CancellationToken ct = default)
            => ShowAsync(Reserve(), location, parent, ct);

        /// <summary>池命中零加载；在途 Hide 不实例化，关闭同时取消全部加载。</summary>
        public async UniTask<EntityHandle> ShowAsync(int handleId, string location, Transform parent = null, CancellationToken ct = default)
        {
            ThrowIfClosed();
            ct.ThrowIfCancellationRequested();
            if (_active.ContainsKey(handleId) || _inFlight.ContainsKey(handleId))
                throw new InvalidOperationException($"实体句柄 {handleId} 已在使用");
            if (_pool.TryGet(location, out var pooled, parent)) return Publish(handleId, location, pooled);

            _inFlight.Add(handleId, false);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, LifetimeToken);
            try
            {
                var prefab = await _loadPrefab(location, linked.Token);
                _inFlight.Remove(handleId, out bool hidden);
                if (IsShutdown || hidden) return null;
                ThrowIfClosed();
                linked.Token.ThrowIfCancellationRequested();
                var go = _pool.Get(location, () => UnityEngine.Object.Instantiate(prefab, parent), parent);
                return Publish(handleId, location, go);
            }
            finally { _inFlight.Remove(handleId); }
        }

        private EntityHandle Publish(int id, string location, GameObject go)
        {
            try { ThrowIfClosed(); }
            catch (Exception failure)
            {
                var failures = new List<Exception> { failure };
                try { _pool.Release(go); }
                catch (Exception error) { failures.Add(error); }
                if (IsShutdown)
                    try { _pool.Dispose(); }
                    catch (Exception error) { failures.Add(error); }
                if (failures.Count > 1) throw new AggregateException("实体发布被关闭且回收失败", failures).Flatten();
                throw;
            }
            var handle = new EntityHandle(id, location, go) {
                Scope = HostScope != null ? HostScope.CreateChild($"Entity[{id}]") : new ClientScope($"Entity[{id}]")
            };
            _active.Add(id, handle);
            Log.Info($"实体[{id}] 显示（{location}，池中 {_pool.PooledTotal}）", LogTag.Entity);
            return handle;
        }

        public void Hide(int handleId)
        {
            if (_active.ContainsKey(handleId)) { HideInternal(handleId); return; }
            if (_inFlight.ContainsKey(handleId)) { _inFlight[handleId] = true; return; }
            DuplicateReturns++;
        }

        private void HideInternal(int handleId)
        {
            if (!_active.Remove(handleId, out var handle)) return;
            List<Exception> failures = null;
            try { handle.DisposeSubscriptions(); }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            var scope = handle.Scope;
            handle.Scope = null;
            if (scope != null)
            {
                try { scope.Dispose(); }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
                if (scope.DisposeFailures.Count > 0)
                    (failures ??= new List<Exception>()).AddRange(scope.DisposeFailures);
            }
            try { _pool.Release(handle.GameObject); }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            if (failures != null) throw new AggregateException($"实体[{handleId}] 回收失败", failures).Flatten();
        }

        private void ThrowIfClosed()
        {
            if (IsShutdown) throw new ObjectDisposedException(nameof(EntityService));
            if (HostScope != null && HostScope.IsDisposed) throw new ObjectDisposedException(nameof(HostScope));
        }

        public string StatsName => "Entity";
        public void Snapshot(Dictionary<string, string> into)
        {
            int hidden = 0;
            foreach (bool value in _inFlight.Values) if (value) hidden++;
            into.Clear();
            into["活跃"] = _active.Count.ToString();
            into["加载中"] = _inFlight.Count.ToString();
            into["池中"] = _pool.PooledTotal.ToString();
            into["竞态表"] = hidden.ToString();
        }
    }
}
