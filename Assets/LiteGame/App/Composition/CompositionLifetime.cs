using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Logging;

namespace LiteGame.App.Composition
{
    /// <summary>Owns assembled resources on the client thread. Shutdown steps run in reverse order before disposal.</summary>
    internal sealed class CompositionLifetime
    {
        private readonly List<IDisposable> _owned = new List<IDisposable>();
        private readonly List<Func<CancellationToken, UniTask>> _shutdown = new List<Func<CancellationToken, UniTask>>();
        private bool _invokingStep;
        private bool _releasing;
        private bool _forced;

        internal bool IsClosing { get; private set; }

        internal void Own(IDisposable resource)
        {
            foreach (var owned in _owned)
                if (ReferenceEquals(owned, resource)) return;
            _owned.Add(resource);
        }

        internal void OnShutdown(Action action)
            => OnShutdown(_ => { action(); return UniTask.CompletedTask; });

        internal void OnShutdown(Func<CancellationToken, UniTask> step) => _shutdown.Add(step);

        internal async UniTask ShutdownAsync(CancellationToken ct)
        {
            if (IsClosing) return;
            IsClosing = true;
            try
            {
                for (int i = _shutdown.Count - 1; i >= 0 && !_forced; i--)
                {
                    try { await InvokeShutdownStep(_shutdown[i], ct); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        Log.Error(ex, "组合根异步关闭失败", LogTag.GameEntry);
                    }
                }
            }
            finally { Release(); }
        }

        internal void ForceDispose()
        {
            IsClosing = true;
            _forced = true;
            Release();
        }

        private UniTask InvokeShutdownStep(Func<CancellationToken, UniTask> shutdown, CancellationToken ct)
        {
            // UI close callbacks may force shutdown. Finish the synchronous step before releasing its dependencies.
            _invokingStep = true;
            try { return shutdown(ct); }
            finally
            {
                _invokingStep = false;
                if (_forced) Release();
            }
        }

        private void Release()
        {
            if (_invokingStep || _releasing) return;
            _releasing = true;
            try
            {
                for (int i = _owned.Count - 1; i >= 0; i--)
                {
                    try { _owned[i].Dispose(); }
                    catch (Exception ex)
                    {
                        try { Log.Warning("组合根同步资源释放失败：" + ex.GetType().Name, LogTag.GameEntry); }
                        catch (Exception) { /* 强制释放不依赖日志可用性。 */ }
                    }
                }
            }
            finally
            {
                _owned.Clear();
                _shutdown.Clear();
                _releasing = false;
            }
        }
    }
}
