using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;

namespace LiteFramework.Services.Boot
{
    /// <summary>
    /// 单一逆序释放栈：每个装配资源只登记一次。
    /// 正常关闭逆序执行异步或同步释放；强制关闭跳过异步步骤，仅执行同步兜底释放。
    /// </summary>
    public sealed class ShutdownStack
    {
        private readonly struct Entry
        {
            public readonly Action Sync;
            public readonly Func<CancellationToken, UniTask> Async;

            public Entry(Action sync, Func<CancellationToken, UniTask> asyncStep)
            {
                Sync = sync;
                Async = asyncStep;
            }
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private bool _invokingStep;
        private bool _releasingSync;
        private bool _forced;

        public bool IsClosing { get; private set; }

        public void Own(IDisposable resource)
        {
            if (resource != null) _entries.Add(new Entry(resource.Dispose, null));
        }

        public void Own(Action dispose)
        {
            if (dispose != null) _entries.Add(new Entry(dispose, null));
        }

        public void OwnAsync(Func<CancellationToken, UniTask> shutdown, Action forceDispose = null)
        {
            if (shutdown != null || forceDispose != null)
                _entries.Add(new Entry(forceDispose, shutdown));
        }

        public async UniTask ShutdownAsync(CancellationToken ct = default)
        {
            if (IsClosing) return;
            IsClosing = true;
            try
            {
                while (_entries.Count > 0 && !_forced)
                {
                    int last = _entries.Count - 1;
                    Entry entry = _entries[last];
                    _entries.RemoveAt(last);

                    if (entry.Async != null)
                    {
                        try
                        {
                            _invokingStep = true;
                            await entry.Async(ct);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            Log.Error(ex, "逆序栈异步关闭失败", LogTag.GameEntry);
                            InvokeSyncSafe(entry.Sync);
                        }
                        finally
                        {
                            _invokingStep = false;
                        }
                    }
                    else
                    {
                        InvokeSyncSafe(entry.Sync);
                    }
                }
            }
            finally
            {
                ReleaseRemainingSync();
            }
        }

        public void ForceDispose()
        {
            IsClosing = true;
            _forced = true;
            ReleaseRemainingSync();
        }

        private void ReleaseRemainingSync()
        {
            if (_invokingStep || _releasingSync) return;
            _releasingSync = true;
            try
            {
                while (_entries.Count > 0)
                {
                    int last = _entries.Count - 1;
                    Action sync = _entries[last].Sync;
                    _entries.RemoveAt(last);
                    InvokeSyncSafe(sync);
                }
            }
            finally
            {
                _releasingSync = false;
            }
        }

        private static void InvokeSyncSafe(Action sync)
        {
            if (sync == null) return;
            try { sync(); }
            catch (Exception ex)
            {
                try { Log.Warning("逆序栈同步释放失败：" + ex.GetType().Name, LogTag.GameEntry); }
                catch (Exception) { /* 强制释放不依赖日志可用性 */ }
            }
        }
    }

    /// <summary>保持统计视图引用稳定，并在作用域取消时清空。</summary>
    public sealed class ModuleStatsRegistry : IDisposable
    {
        private readonly List<IModuleStats> _sources = new List<IModuleStats>();
        private CancellationTokenRegistration _cancellation;

        public ModuleStatsRegistry() => View = _sources.AsReadOnly();

        public IReadOnlyList<IModuleStats> View { get; }

        public void Capture(CancellationToken ct, params IModuleStats[] sources)
        {
            foreach (IModuleStats source in sources)
            {
                if (source == null || _sources.Exists(existing => ReferenceEquals(existing, source))) continue;
                _sources.Add(source);
            }
            _cancellation = ct.Register(_sources.Clear);
        }

        public void Dispose()
        {
            _cancellation.Dispose();
            _sources.Clear();
        }
    }
}
