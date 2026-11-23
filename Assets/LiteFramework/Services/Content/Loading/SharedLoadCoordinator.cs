using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;using LiteFramework.Adapters.Unity.Async;

namespace LiteFramework.Services.Content.Loading
{
    /// <summary>同键并发加载共享；等待者各自取消，末位归还卸载。</summary>
    public sealed class SharedLoadCoordinator<TKey, TAsset> : IDisposable
        where TKey : IEquatable<TKey>
        where TAsset : class
    {
        private sealed class Entry
        {
            internal TKey Key;
            internal readonly UniTaskCompletionSource<TAsset> Source = new UniTaskCompletionSource<TAsset>();
            internal readonly CancellationTokenSource Cancellation = new CancellationTokenSource();
            internal TAsset Asset;
            internal bool Orphaned;
            internal int Waiters;
            internal int Holders;
        }

        private readonly object _gate = new object();
        private readonly Dictionary<TKey, Entry> _entries = new Dictionary<TKey, Entry>();
        private readonly Func<TKey, CancellationToken, UniTask<TAsset>> _loader;
        private readonly Action<TKey, TAsset> _unloader;
        private bool _disposed;

        public int LiveEntryCount { get { lock (_gate) return _entries.Count; } }

        public SharedLoadCoordinator(Func<TKey, CancellationToken, UniTask<TAsset>> loader, Action<TKey, TAsset> unloader)
        {
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
            _unloader = unloader ?? throw new ArgumentNullException(nameof(unloader));
        }

        public UniTask<AssetLease<TAsset>> AcquireAsync(TKey key, CancellationToken ct = default)
        {
            Entry entry;
            bool start;
            lock (_gate)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(SharedLoadCoordinator<TKey, TAsset>));
                ct.ThrowIfCancellationRequested();
                start = !_entries.TryGetValue(key, out entry);
                if (start) _entries.Add(key, entry = new Entry { Key = key });
                entry.Waiters++;
            }
            if (start) RunLoaderAsync(entry).ForgetLogged("SharedLoadCoordinator");
            return WaitAsync(entry, ct);
        }

        public void Dispose()
        {
            List<Entry> entries;
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                entries = new List<Entry>(_entries.Values);
                foreach (var entry in entries) entry.Orphaned = true;
                _entries.Clear();
            }
            List<Exception> failures = null;
            for (int i = entries.Count - 1; i >= 0; i--)
                Cleanup(entries[i], ref failures);
            if (failures != null) throw new AggregateException("共享加载关闭清理失败", failures);
        }

        private async UniTask RunLoaderAsync(Entry entry)
        {
            TAsset asset;
            try { asset = await _loader(entry.Key, entry.Cancellation.Token); }
            catch (Exception error) { entry.Source.TrySetException(error); return; }
            finally { entry.Cancellation.Dispose(); }

            bool orphaned;
            lock (_gate)
            {
                orphaned = entry.Orphaned;
                if (!orphaned) entry.Asset = asset;
            }
            entry.Source.TrySetResult(asset);
            if (orphaned && asset != null) _unloader(entry.Key, asset);
        }

        private async UniTask<AssetLease<TAsset>> WaitAsync(Entry entry, CancellationToken ct)
        {
            TAsset asset;
            try { asset = await entry.Source.Task.AttachExternalCancellation(ct); }
            catch (Exception failure)
            {
                bool retired;
                lock (_gate) { entry.Waiters--; retired = RetireIfUnused(entry); }
                if (retired)
                {
                    List<Exception> cleanup = null;
                    Cleanup(entry, ref cleanup);
                    if (cleanup != null)
                    {
                        cleanup.Insert(0, failure);
                        throw new AggregateException("共享加载等待失败且清理失败", cleanup);
                    }
                }
                throw;
            }
            lock (_gate)
            {
                entry.Waiters--;
                if (entry.Orphaned) throw new ObjectDisposedException($"共享加载键 {entry.Key} 已弃置");
                entry.Holders++;
            }
            return new AssetLease<TAsset>(entry.Key.ToString(), asset, _ => Release(entry));
        }

        private void Release(Entry entry)
        {
            TAsset asset;
            lock (_gate)
            {
                entry.Holders--;
                if (!RetireIfUnused(entry)) return;
                asset = entry.Asset;
                entry.Asset = null;
            }
            if (asset != null) _unloader(entry.Key, asset);
        }

        // 调用方持有 _gate；摘出后同键可创建新一代条目。
        private bool RetireIfUnused(Entry entry)
        {
            if (entry.Waiters != 0 || entry.Holders != 0 || entry.Orphaned) return false;
            _entries.Remove(entry.Key);
            entry.Orphaned = true;
            return true;
        }

        private void Cleanup(Entry entry, ref List<Exception> failures)
        {
            TAsset asset;
            lock (_gate) { asset = entry.Asset; entry.Asset = null; }
            try { entry.Cancellation.Cancel(); }
            catch (ObjectDisposedException) { }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            if (asset == null) return;
            try { _unloader(entry.Key, asset); }
            catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
        }
    }
}
