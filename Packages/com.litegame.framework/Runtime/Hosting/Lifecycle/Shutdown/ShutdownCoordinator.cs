using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Core.Scope;


namespace LiteFramework.Hosting.Lifecycle.Shutdown
{
    /// <summary>关闭协调器：根取消 → 刷新钩子 → 线性组合根 → 根释放；并持有并发关闭信号/失败聚合。</summary>
    internal sealed class ShutdownCoordinator
    {
        private readonly object _gate = new object();
        private readonly Func<ClientScope> _rootScope;
        private readonly Func<IReadOnlyList<(string name, Func<CancellationToken, UniTask> flush)>> _flushHooks;
        private readonly Action<HostState> _setState;
        private readonly Func<IClientCompositionRoot> _linearRoot;
        private readonly List<Exception> _failures = new List<Exception>();
        private bool _requested;
        private bool _rootFailuresReported;
        private bool _linearRootAsyncReleased;
        private bool _linearRootAsyncCompleted;
        private bool _linearRootForceReleased;
        private UniTaskCompletionSource _signal;

        internal ShutdownCoordinator(
            Func<ClientScope> rootScope,
            Func<IReadOnlyList<(string name, Func<CancellationToken, UniTask> flush)>> flushHooks,
            Action<HostState> setState,
            Func<IClientCompositionRoot> linearRoot = null)
        {
            _rootScope = rootScope ?? throw new ArgumentNullException(nameof(rootScope));
            _flushHooks = flushHooks ?? throw new ArgumentNullException(nameof(flushHooks));
            _setState = setState ?? throw new ArgumentNullException(nameof(setState));
            _linearRoot = linearRoot;
        }

        internal bool IsShutdownRequested { get { lock (_gate) return _requested; } }

        internal IReadOnlyList<Exception> Failures { get { lock (_gate) return _failures; } }

        internal async UniTask ShutdownAsync(CancellationToken ct)
        {
            List<(string name, Func<CancellationToken, UniTask> flush)> flushes = null;
            UniTaskCompletionSource waitSignal;
            lock (_gate)
            {
                if (_requested)
                {
                    waitSignal = _signal;
                    if (waitSignal == null) return;
                }
                else
                {
                    _requested = true;
                    _setState(HostState.ShuttingDown);
                    _signal = new UniTaskCompletionSource();
                    flushes = new List<(string, Func<CancellationToken, UniTask>)>(_flushHooks());
                    waitSignal = null;
                }
            }

            if (waitSignal != null)
            {
                await waitSignal.Task;
                return;
            }

            bool linearRootAsyncCompleted = false;
            try
            {
                CancelRoot();
                await RunFlushHooksAsync(flushes, ct);
                await ReleaseLinearRootAsync(ct);
                linearRootAsyncCompleted = true;
            }
            finally
            {
                if (!linearRootAsyncCompleted)
                    ReleaseLinearRootForce();                   // 取消/异常路径：跳过异步关闭，只放同步资源
                DisposeRoot();

                UniTaskCompletionSource signal;
                lock (_gate)
                {
                    _setState(HostState.Closed);
                    signal = _signal;
                }
                signal?.TrySetResult();
            }
        }

        /// <summary>强制同步释放：线性组合根/根 Scope；不调用异步关闭；幂等。</summary>
        internal void ForceRelease()
        {
            lock (_gate)
            {
                if (!_requested) _setState(HostState.ShuttingDown);
                _requested = true;
            }

            CancelRoot();
            ReleaseLinearRootForce();
            DisposeRoot();

            lock (_gate)
            {
                _setState(HostState.Closed);
                _signal?.TrySetResult();
            }
        }

        /// <summary>线性组合根异步关闭（逆序 await 由根自身负责）；只执行一次。</summary>
        private async UniTask ReleaseLinearRootAsync(CancellationToken ct)
        {
            IClientCompositionRoot root = _linearRoot?.Invoke();
            if (root == null) return;
            lock (_gate)
            {
                if (_linearRootAsyncReleased || _linearRootForceReleased) return;
                _linearRootAsyncReleased = true;
            }
            try
            {
                await root.DisposeAsync(ct);
                lock (_gate) _linearRootAsyncCompleted = true;
            }
            catch (Exception ex)
            {
                AddFailure(ex);
                ReleaseLinearRootForce();
            }
        }

        /// <summary>线性组合根强制关闭（跳过异步关闭；幂等不抛）。</summary>
        private void ReleaseLinearRootForce()
        {
            IClientCompositionRoot root = _linearRoot?.Invoke();
            if (root == null) return;
            lock (_gate)
            {
                if (_linearRootForceReleased || _linearRootAsyncCompleted) return;
                _linearRootForceReleased = true;
            }
            try
            {
                root.ForceDispose();
            }
            catch (Exception ex)
            {
                AddFailure(ex);                             // 强制路径不抛：聚合上报
            }
        }

        private void CancelRoot()
        {
            try
            {
                _rootScope()?.Cancel();
            }
            catch (Exception ex)
            {
                AddFailure(ex);
            }
        }

        private void DisposeRoot()
        {
            lock (_gate)
            {
                if (_rootFailuresReported) return;
                _rootFailuresReported = true;
                ClientScope root = _rootScope();
                if (root == null) return;
                root.Dispose();
                _failures.AddRange(root.DisposeFailures);
            }
        }

        private async UniTask RunFlushHooksAsync(
            List<(string name, Func<CancellationToken, UniTask> flush)> flushes, CancellationToken ct)
        {
            for (int i = 0; i < flushes.Count; i++)
            {
                try
                {
                    await flushes[i].flush(ct);
                }
                catch (Exception ex)
                {
                    AddFailure(ex);
                }
            }
        }

        internal void AddFailure(Exception ex)
        {
            lock (_gate) _failures.Add(ex);
        }
    }
}
