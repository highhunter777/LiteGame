using LiteGame.Battle.Session.Entry.Logic.Contracts;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.App.GameFlow.Battle
{
    /// <summary>
    /// 每实例共享的房间操作寿命：唯一当前操作、排队/接管、清理通知与恢复抑制；不做页面导航。
    /// </summary>
    internal sealed class RoomFlowLifetime : IDisposable
    {
        private readonly CancellationToken _rootToken;
        private readonly CancellationTokenRegistration _rootRegistration;
        private RoomFlowOperation _current;
        private bool _disposed;

        /// <summary>清理完成且回 Main 后执行页面恢复。</summary>
        internal Func<RoomFlowOperation, UniTask> RecoveryStep { get; set; }

        internal event Action<RoomFlowOperation> CleanupChanged;

        internal RoomFlowLifetime(CancellationToken rootToken = default)
        {
            _rootToken = rootToken;
            if (rootToken.CanBeCanceled)
                _rootRegistration = rootToken.Register(
                    static state => ((RoomFlowLifetime)state).SuppressAndCancel(), this);
        }

        internal RoomFlowOperation Current => _current;
        internal bool IsBusy => _current != null;
        internal bool IsDisposed => _disposed;

        /// <summary>占用本实例并返回新操作句柄（调用方保证当前空闲）。</summary>
        internal RoomFlowOperation Begin()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RoomFlowLifetime));
            if (_rootToken.IsCancellationRequested) throw new OperationCanceledException(_rootToken);
            var operation = new RoomFlowOperation(_rootToken, OnPageCanceled);
            _current = operation;
            return operation;
        }

        internal bool IsCurrent(RoomFlowOperation operation)
            => !_disposed && ReferenceEquals(_current, operation);

        /// <summary>同步抑制旧恢复（登出/宿主关闭），后续 Leave 不清除该许可。</summary>
        internal void SuppressRecovery() => _current?.SuppressRecovery();

        /// <summary>使当前操作失效；Requesting 无已接受副作用可立即释放占用。</summary>
        internal RoomFlowOperation InvalidateCurrent(bool releaseRequesting)
        {
            RoomFlowOperation operation = _current;
            if (operation == null) return null;

            if (releaseRequesting && operation.Phase == RoomFlowPhase.Requesting)
            {
                _current = null;
                operation.DetachPage();
                operation.Invalidate();
                operation.MarkCleaned();
                operation.Dispose();
                return operation;
            }

            operation.Invalidate();
            if (operation.Phase == RoomFlowPhase.QueuedBattle)
            {
                try { operation.TakePendingSession()?.Dispose(); }
                finally { NotifyCleaned(operation); }
            }
            return operation;
        }

        /// <summary>Match 实际入场：原子验活并一次接管排队参数；无效排队在这里被消费。</summary>
        internal bool TryConsumeMatch(RoomFlowOperation operation, out MetaJoin join)
        {
            join = default;
            if (!ReferenceEquals(_current, operation)) return false;
            if (operation.Phase != RoomFlowPhase.QueuedMatch) return false;

            if (operation.Invalidated)
            {
                NotifyCleaned(operation);
                return false;
            }

            join = operation.Join;
            operation.MarkJoining();
            return true;
        }

        /// <summary>JoinAck 后把会话托管给操作句柄，等待 Battle 实际接管；失败时调用方仍持有会话。</summary>
        internal bool TryQueueBattle(RoomFlowOperation operation, IMatchSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (!ReferenceEquals(_current, operation)
                || operation.Invalidated
                || operation.Phase != RoomFlowPhase.Joining)
                return false;

            operation.MarkQueuedBattle(session);
            return true;
        }

        /// <summary>Battle 实际接管：取得会话并进入 Running；无效排队不交出会话。</summary>
        internal bool TryTakeSession(RoomFlowOperation operation, out IMatchSession session)
        {
            session = null;
            if (!ReferenceEquals(_current, operation)
                || operation.Invalidated
                || operation.Phase != RoomFlowPhase.QueuedBattle)
                return false;

            session = operation.TakePendingSession();
            if (session == null) return false;
            operation.MarkRunning();
            return true;
        }

        internal bool TryConsumeLocal(RoomFlowOperation operation)
        {
            if (operation == null || !ReferenceEquals(_current, operation)
                || operation.Phase != RoomFlowPhase.QueuedLocal) return false;
            if (operation.Invalidated)
            {
                NotifyCleaned(operation);
                return false;
            }
            operation.MarkRunning();
            return true;
        }

        internal void BeginCleanup(RoomFlowOperation operation)
        {
            if (ReferenceEquals(_current, operation)) operation.MarkCleaning();
        }

        /// <summary>阶段清理完成（会话/视图/卸载收口后由执行体调用）。</summary>
        internal void NotifyCleaned(RoomFlowOperation operation)
        {
            if (operation == null || !IsCurrent(operation) || operation.CleanupDone || operation.CleanupFailed) return;
            operation.MarkCleaned();
            CleanupChanged?.Invoke(operation);
        }

        internal void NotifyCleanupFailed(RoomFlowOperation operation)
        {
            if (operation == null || !IsCurrent(operation) || operation.CleanupDone || operation.CleanupFailed) return;
            operation.MarkCleanupFailed();
            CleanupChanged?.Invoke(operation);
        }

        /// <summary>释放占用：只接受当前句柄且清理已完成；调用方须先确认 Main 条件。</summary>
        internal bool Release(RoomFlowOperation operation)
        {
            if (!ReferenceEquals(_current, operation)) return false;
            if (!operation.CleanupDone || operation.ReleaseBlocked) return false;
            _current = null;
            operation.Dispose();
            return true;
        }

        internal void AbandonQueued(RoomFlowOperation operation)
        {
            if (!ReferenceEquals(_current, operation)) return;
            _current = null;
            operation.MarkCleaned();
            operation.Dispose();
        }

        private void OnPageCanceled(RoomFlowOperation operation)
        {
            if (!ReferenceEquals(_current, operation)) return;
            if (operation.Phase != RoomFlowPhase.Requesting) return;
            _current = null;
            operation.Invalidate();
            operation.MarkCleaned();
            operation.Dispose();
        }

        private void SuppressAndCancel()
        {
            _current?.SuppressRecovery();
            InvalidateCurrent(releaseRequesting: true);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _rootRegistration.Dispose();
            RoomFlowOperation operation = _current;
            _current = null;
            if (operation == null) return;
            operation.SuppressRecovery();
            operation.Invalidate();
            operation.MarkCleaned();
            operation.Dispose();
        }
    }

    /// <summary>一次入场操作的寿命阶段（由流程/阶段按顺序推进，不引入独立状态机）。</summary>
    internal enum RoomFlowPhase
    {
        Requesting,
        QueuedMatch,
        Joining,
        QueuedBattle,
        QueuedLocal,
        Running,
        Cleaning,
        Cleaned,
    }

    /// <summary>一次入场操作的句柄：阶段、独立取消、页面注册、待接管会话与清理完成信号。</summary>
    internal sealed class RoomFlowOperation : IDisposable
    {
        private readonly CancellationTokenSource _cancellation;
        private readonly CancellationToken _token;
        private readonly Action<RoomFlowOperation> _pageCanceled;
        private readonly UniTaskCompletionSource _cleanup = new();
        private readonly object _leaveGate = new();
        private bool? _leaveResult;
        private Action<bool> _leaveFinished;
        private CancellationTokenRegistration _pageRegistration;
        private IMatchSession _pendingSession;
        private bool _pageRegistered;
        private bool _recoveryStarted;
        private bool _disposed;

        internal RoomFlowOperation(CancellationToken rootToken, Action<RoomFlowOperation> pageCanceled)
        {
            _cancellation = rootToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(rootToken)
                : new CancellationTokenSource();
            _token = _cancellation.Token;
            _pageCanceled = pageCanceled ?? throw new ArgumentNullException(nameof(pageCanceled));
        }

        internal RoomFlowPhase Phase { get; private set; }
        internal bool Invalidated { get; private set; }
        internal bool Submitted { get; private set; }
        internal bool IsLocal { get; private set; }
        internal bool RecoverySuppressed { get; private set; }
        internal bool RecoveryDone { get; private set; }
        internal bool CleanupDone { get; private set; }
        internal bool CleanupFailed { get; private set; }
        internal bool ReleaseBlocked { get; private set; }
        internal bool? LeaveResult
        {
            get { lock (_leaveGate) return _leaveResult; }
        }
        internal MetaJoin Join { get; private set; }

        /// <summary>恢复代次：入口（PageFlow）在操作开始时签发；旧代次不得覆盖新入口（登录页）。</summary>
        internal long RecoveryGeneration { get; private set; } = long.MinValue;
        internal bool RecoveryCompleted { get; private set; }
        internal LiteProtocol.Proto.MatchEnded RecoveryResult { get; private set; }
        internal int RecoveryPlayerId { get; private set; } = -1;
        internal bool RecoveryFailed { get; private set; }
        internal string RecoveryErrorTitle { get; private set; }
        internal string RecoveryErrorMessage { get; private set; }

        /// <summary>不可变令牌副本：句柄释放后晚到任务仍可安全读取取消态。</summary>
        internal CancellationToken Token => _token;
        internal UniTask CleanupTask => _cleanup.Task;

        /// <summary>登记页面取消：只在 Requesting 阶段生效，入队前必须解除。</summary>
        internal void AttachPage(CancellationToken pageToken)
        {
            if (!pageToken.CanBeCanceled || _pageRegistered) return;
            _pageRegistered = true;
            _pageRegistration = pageToken.Register(
                static state => ((RoomFlowOperation)state).OnPageCanceled(), this);
        }

        /// <summary>解除页面取消注册（已接受的操作不再随页面隐藏取消）。</summary>
        internal void DetachPage()
        {
            if (!_pageRegistered) return;
            _pageRegistered = false;
            _pageRegistration.Dispose();
            _pageRegistration = default;
        }

        internal void MarkQueuedMatch(MetaJoin join)
        {
            Join = join;
            Submitted = true;
            Phase = RoomFlowPhase.QueuedMatch;
        }

        internal void MarkQueuedLocal()
        {
            IsLocal = true;
            Submitted = true;
            Phase = RoomFlowPhase.QueuedLocal;
        }

        /// <summary>进入 Joining（本地直入由阶段调用；排队路径已有 Submitted）。</summary>
        internal void MarkJoining()
        {
            Submitted = true;
            Phase = RoomFlowPhase.Joining;
        }

        internal void MarkQueuedBattle(IMatchSession session)
        {
            _pendingSession = session;
            Phase = RoomFlowPhase.QueuedBattle;
        }

        internal IMatchSession TakePendingSession()
        {
            IMatchSession session = _pendingSession;
            _pendingSession = null;
            return session;
        }

        internal void MarkRunning() => Phase = RoomFlowPhase.Running;

        internal void MarkCleaning() => Phase = RoomFlowPhase.Cleaning;

        internal void MarkCleaned()
        {
            if (CleanupDone || CleanupFailed) return;
            Phase = RoomFlowPhase.Cleaned;
            CleanupDone = true;
            _cleanup.TrySetResult();
        }

        internal void MarkCleanupFailed()
        {
            CleanupFailed = true;
            SuppressRecovery();
        }

        internal void BlockRelease()
        {
            ReleaseBlocked = true;
            SuppressRecovery();
        }

        internal void CompleteLeave(bool result)
        {
            Action<bool> finished;
            lock (_leaveGate)
            {
                if (_leaveResult.HasValue) return;
                _leaveResult = result;
                finished = _leaveFinished;
                _leaveFinished = null;
            }
            finished?.Invoke(result);
        }

        // Each wait owns its cancellation; terminal publication and thread-pool unsubscription share a gate.
        internal async UniTask<bool> WaitLeaveAsync(CancellationToken ct)
        {
            UniTaskCompletionSource<bool> ready;
            void Signal(bool result) => ready.TrySetResult(result);
            lock (_leaveGate)
            {
                if (_leaveResult is bool result) return result;
                ready = new UniTaskCompletionSource<bool>();
                _leaveFinished += Signal;
            }
            try
            {
                return await ready.Task.AttachExternalCancellation(ct);
            }
            finally
            {
                lock (_leaveGate) _leaveFinished -= Signal;
            }
        }

        internal void Invalidate()
        {
            if (Invalidated) return;
            Invalidated = true;
            try { _cancellation.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        internal void SuppressRecovery() => RecoverySuppressed = true;

        internal bool TryBeginRecovery()
        {
            if (_recoveryStarted) return false;
            _recoveryStarted = true;
            return true;
        }

        internal void MarkRecoveryDone() => RecoveryDone = true;

        /// <summary>记录操作开始时的入口代次；恢复时与 PageFlow 当前代次比对。</summary>
        internal void MarkRecoveryGeneration(long generation) => RecoveryGeneration = generation;

        /// <summary>记录对局终态事实（正常结束→结算页；否则→大厅）。</summary>
        internal void MarkBattleOutcome(bool completed, LiteProtocol.Proto.MatchEnded result, int playerId)
        {
            RecoveryCompleted = completed;
            RecoveryResult = result;
            RecoveryPlayerId = playerId;
        }

        /// <summary>记录房间侧失败；RecoveryStep 先显示错误反馈再回大厅。</summary>
        internal void MarkRoomFailure(string title, string message)
        {
            RecoveryFailed = true;
            RecoveryErrorTitle = string.IsNullOrEmpty(title) ? "进入房间失败" : title;
            RecoveryErrorMessage = string.IsNullOrEmpty(message) ? "房间连接已中断，请重试" : message;
        }

        private void OnPageCanceled() => _pageCanceled(this);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            DetachPage();
            _cancellation.Dispose();
            TakePendingSession()?.Dispose();
        }
    }
}
