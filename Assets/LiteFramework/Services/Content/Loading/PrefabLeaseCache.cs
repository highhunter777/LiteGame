using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LiteFramework.Services.Content.Loading
{
    /// <summary>同位置持有一份 prefab 租约；依赖实例释放后由宿主统一归还。</summary>
    public sealed class PrefabLeaseCache
    {
        private readonly object _gate = new object();
        private readonly IContentService _content;
        private readonly Dictionary<string, AssetLease<GameObject>> _leases = new Dictionary<string, AssetLease<GameObject>>(8);
        private bool _released;

        public PrefabLeaseCache(IContentService content)
            => _content = content ?? throw new ArgumentNullException(nameof(content));

        public int HeldLocations { get { lock (_gate) return _leases.Count; } }

        public async UniTask<GameObject> GetAsync(string location, CancellationToken ct = default)
        {
            lock (_gate)
            {
                ThrowIfReleased();
                ct.ThrowIfCancellationRequested();
                if (_leases.TryGetValue(location, out var cached)) return cached.Asset;
            }
            var lease = await _content.AcquireAsync<GameObject>(location, ct: ct);
            GameObject asset = null;
            bool retained = false;
            Exception rejection;
            lock (_gate)
            {
                rejection = _released ? new ObjectDisposedException(nameof(PrefabLeaseCache))
                    : ct.IsCancellationRequested ? new OperationCanceledException(ct) : null;
                if (rejection == null)
                {
                    if (!_leases.TryGetValue(location, out var cached))
                    {
                        _leases.Add(location, cached = lease);
                        retained = true;
                    }
                    asset = cached.Asset;
                }
            }
            if (retained) return asset;
            try { lease.Dispose(); }
            catch (Exception failure) when (rejection != null)
            { throw new AggregateException("Prefab 获取被拒且归还失败", rejection, failure); }
            if (rejection != null) throw rejection;
            lock (_gate) ThrowIfReleased();
            ct.ThrowIfCancellationRequested();
            return asset;
        }

        public void ReleaseAll()
        {
            List<AssetLease<GameObject>> leases;
            lock (_gate)
            {
                if (_released) return;
                _released = true;
                leases = new List<AssetLease<GameObject>>(_leases.Values);
                _leases.Clear();
            }
            List<Exception> failures = null;
            for (int i = leases.Count - 1; i >= 0; i--)
                try { leases[i].Dispose(); }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            if (failures != null) throw new AggregateException("Prefab 租约批量释放失败", failures);
        }

        private void ThrowIfReleased()
        {
            if (_released) throw new ObjectDisposedException(nameof(PrefabLeaseCache));
        }
    }
}
