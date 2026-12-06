using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Battle.Session.Entry.Logic;
using LiteGame.Battle.Session.Entry.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Lobby.Rooms.Logic.Http;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Join;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Fsm;
using LiteGame.App.Flow.Stages;

namespace LiteGame.App.Flow.Battle
{
    /// <summary>
    /// 流程域的房间动作实现：单操作占用、取票/建房、票据校验与 Match 排队；不持 Meta 具体服务。
    /// </summary>
    internal sealed class BattleFlowController : IBattleLauncher, IBattleTerminator, IAccountLoginControl, IDisposable
    {
        private const string BusyCode = "room.flow-busy";
        private const string InvalidCode = "room.flow-invalid";

        private readonly StageMachine<ProcedureId, ProcedureArgs> _machine;
        private readonly ILobbyAccountSession _tickets;
        private readonly RoomFlowLifetime _lifetime;
        private readonly CancellationToken _rootToken;
        private readonly int _leaveTimeoutMs;
        private bool _disposed;

        public BattleFlowController(StageMachine<ProcedureId, ProcedureArgs> machine, ILobbyAccountSession tickets,
            RoomFlowLifetime lifetime, CancellationToken rootToken = default, int leaveTimeoutMs = 10000)
        {
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _tickets = tickets ?? throw new ArgumentNullException(nameof(tickets));
            _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
            _rootToken = rootToken;
            _leaveTimeoutMs = leaveTimeoutMs;
            _lifetime.CleanupChanged += OnCleanupChanged;
            _machine.StageChanged += OnStageChanged;
        }

        public string AccountId => _tickets.AccountId;

        public bool IsLoggedIn => _tickets.IsLoggedIn;

        public BattleLaunchResult StartLocal(LocalBattleRequest request)
        {
            ThrowIfDisposed();
            if (!_machine.Started || _machine.Current != ProcedureId.Main) return Invalid();
            if (_lifetime.IsBusy || _machine.HasPending) return Busy();
            if (request.MapId <= 0
                || (request.Rule != LocalBattleRule.ShootingRange && request.Rule != LocalBattleRule.Standard))
                return BattleLaunchResult.Fail(InvalidCode, "Invalid local battle request.");

            RoomFlowOperation operation = _lifetime.Begin();
            bool queued = false;
            try
            {
                operation.MarkQueuedLocal();
                queued = _machine.Request(ProcedureId.Battle, ProcedureArgs.ForLocalBattle(request, operation));
                return queued ? BattleLaunchResult.Success(null) : Invalid();
            }
            finally
            {
                if (!queued) _lifetime.AbandonQueued(operation);
            }
        }

        public UniTask<BattleLaunchResult> EnterRoomAsync(string roomId, CancellationToken ct = default)
            => EnterCoreAsync(token => _tickets.RequestJoinTicketAsync(roomId, token), ct);

        public UniTask<BattleLaunchResult> CreateRoomAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default)
            => EnterCoreAsync(token => _tickets.CreateRoomTicketAsync(mapId, expectedPlayers, token), ct);

        public UniTask<BattleLaunchResult> CreateTestRoomAsync(int mapId, string roomKey,
            CancellationToken ct = default)
            => EnterCoreAsync(token => _tickets.CreateTestRoomTicketAsync(mapId, roomKey, token), ct);

        public BattleLaunchResult EnterWithTicket(string address, string roomId, string ticket)
        {
            ThrowIfDisposed();
            if (_machine.Current != ProcedureId.Main) return Invalid();
            if (_lifetime.IsBusy || _machine.HasPending) return Busy();
            if (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(ticket))
                return InvalidTicket("票据缺少实例地址/房号/票据号");
            if (!_tickets.IsConfigured || !_tickets.IsLoggedIn || string.IsNullOrEmpty(_tickets.AccountId))
                return Invalid();
            if (!RoomEndpoint.TryParse(address, out RoomEndpoint endpoint, out string reason))
                return InvalidTicket("票据地址不可解析（" + reason + "）——联系部署侧核对 AdvertiseHost");

            RoomFlowOperation operation = _lifetime.Begin();
            bool queued = false;
            try
            {
                var join = new MetaJoin(endpoint.Host, endpoint.Port, roomId, ticket);
                operation.MarkQueuedOnline(join);
                try
                {
                    queued = _machine.Request(ProcedureId.Battle,
                        new ProcedureArgs(metaJoin: join).WithRoomOperation(operation));
                }
                catch (InvalidOperationException)
                {
                    queued = false;
                }
                if (!queued)
                {
                    _lifetime.AbandonQueued(operation);
                    return Invalid();
                }
                return BattleLaunchResult.Success(roomId);
            }
            finally
            {
                if (!operation.Submitted)
                {
                    if (_lifetime.IsCurrent(operation))
                        _lifetime.InvalidateCurrent(releaseRequesting: true);
                    operation.Dispose();
                }
            }
        }

        /// <summary>离房：先使当前操作失效；已在 Main 时不覆盖排队的 Match。</summary>
        public bool LeaveMatch() => RequestLeave(out _);

        internal bool HasLocalBattle => _lifetime.Current?.IsLocal == true;

        private bool RequestLeave(out RoomFlowOperation operation)
        {
            ThrowIfDisposed();
            operation = _lifetime.Current;
            if (operation != null) _lifetime.InvalidateCurrent(releaseRequesting: true);

            if (operation?.IsLocal == true) return true;
            if (!_machine.Started || _machine.Current == ProcedureId.Main) return operation != null;

            _machine.Request(ProcedureId.Main);
            return true;
        }

        public UniTask<bool> LeaveMatchAsync(CancellationToken ct = default)
        {
            RequestLeave(out RoomFlowOperation operation);
            if (!_machine.Started || _rootToken.IsCancellationRequested || ct.IsCancellationRequested
                || operation == null || !_lifetime.IsCurrent(operation))
                return UniTask.FromResult(true);
            if (operation.LeaveResult is bool result) return UniTask.FromResult(result);
            if (_leaveTimeoutMs <= 0) return UniTask.FromResult(false);
            return WaitLeaveTerminalAsync(operation, ct);
        }

        private async UniTask<bool> WaitLeaveTerminalAsync(RoomFlowOperation operation, CancellationToken ct)
        {
            // 取消与超时只结束本次等待，不改写该操作的共享终态。
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(_rootToken, ct);
            wait.CancelAfter(_leaveTimeoutMs);
            try
            {
                bool result = await operation.WaitLeaveAsync(wait.Token);
                return _rootToken.IsCancellationRequested || ct.IsCancellationRequested || result;
            }
            catch (OperationCanceledException)
            {
                await UniTask.SwitchToMainThread();
                return _rootToken.IsCancellationRequested || ct.IsCancellationRequested;
            }
        }

        /// <summary>登出：先同步抑制旧恢复许可，再取消在途操作，最后委托票据源清登录态。</summary>
        public void Logout(string reason)
        {
            ThrowIfDisposed();
            _lifetime.SuppressRecovery();
            _lifetime.InvalidateCurrent(releaseRequesting: true);
            _tickets.Logout(reason);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _machine.StageChanged -= OnStageChanged;
            _lifetime.CleanupChanged -= OnCleanupChanged;
            _lifetime.Dispose();
        }

        private async UniTask<BattleLaunchResult> EnterCoreAsync(
            Func<CancellationToken, UniTask<MetaCall<JoinTicketInfo>>> requestTicket, CancellationToken ct)
        {
            ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            if (_machine.Current != ProcedureId.Main) return Invalid();
            if (_lifetime.IsBusy) return Busy();

            RoomFlowOperation operation = _lifetime.Begin();
            try
            {
                operation.AttachPage(ct);
                MetaCall<JoinTicketInfo> call = await requestTicket(operation.Token);

                ct.ThrowIfCancellationRequested();
                operation.Token.ThrowIfCancellationRequested();
                if (!_lifetime.IsCurrent(operation))
                    throw new OperationCanceledException(operation.Token);
                if (!call.Ok)
                    return BattleLaunchResult.Fail(MetaFailure.GetReason(call.Failure), call.Failure?.Detail);

                JoinTicketInfo ticket = call.Value;
                if (ticket == null
                    || string.IsNullOrEmpty(ticket.Address)
                    || string.IsNullOrEmpty(ticket.RoomId)
                    || string.IsNullOrEmpty(ticket.Ticket))
                    return InvalidTicket("票据缺少实例地址/房号/票据号");

                if (!_tickets.IsConfigured || !_tickets.IsLoggedIn
                    || string.IsNullOrEmpty(_tickets.AccountId))
                    return Invalid();

                if (!RoomEndpoint.TryParse(ticket.Address, out RoomEndpoint endpoint, out string reason))
                    return InvalidTicket("票据地址不可解析（" + reason + "）——联系部署侧核对 AdvertiseHost");

                if (_machine.Current != ProcedureId.Main) return Invalid();

                operation.DetachPage();
                if (!_lifetime.IsCurrent(operation) || operation.Invalidated) return Invalid();
                var join = new MetaJoin(endpoint.Host, endpoint.Port, ticket.RoomId, ticket.Ticket);
                operation.MarkQueuedOnline(join);
                bool queued;
                try
                {
                    queued = _machine.Request(ProcedureId.Battle,
                        new ProcedureArgs(metaJoin: join).WithRoomOperation(operation));
                }
                catch (InvalidOperationException)
                {
                    queued = false;
                }
                if (!queued)
                {
                    _lifetime.AbandonQueued(operation);
                    return Invalid();
                }
                return BattleLaunchResult.Success(ticket.RoomId);
            }
            finally
            {
                if (!operation.Submitted)
                {
                    if (_lifetime.IsCurrent(operation))
                        _lifetime.InvalidateCurrent(releaseRequesting: true);
                    operation.Dispose();
                }
            }
        }

        private void OnStageChanged()
        {
            RoomFlowOperation operation = _lifetime.Current;
            if (ObserveLeaveTerminal(operation))
                RecoverAndReleaseAsync(operation, afterTransition: true).ForgetLogged(nameof(BattleFlowController));
        }

        private void OnCleanupChanged(RoomFlowOperation operation)
        {
            if (ObserveLeaveTerminal(operation))
                RecoverAndReleaseAsync(operation, afterTransition: false).ForgetLogged(nameof(BattleFlowController));
        }

        private bool ObserveLeaveTerminal(RoomFlowOperation operation)
        {
            if (_disposed || _rootToken.IsCancellationRequested || operation == null
                || !operation.Submitted || !_lifetime.IsCurrent(operation)) return false;

            if (!_machine.Started || _machine.Current == ProcedureId.Error)
            {
                operation.BlockRelease();
                if (_machine.Started) operation.CompleteLeave(operation.CleanupDone);
                return false;
            }

            if (operation.CleanupFailed)
            {
                operation.CompleteLeave(false);
                return false;
            }

            if (!CanRecover(operation)) return false;
            operation.CompleteLeave(true);
            return true;
        }

        private bool CanRecover(RoomFlowOperation operation)
            => !_disposed && !_rootToken.IsCancellationRequested && _lifetime.IsCurrent(operation)
                && _machine.Started && _machine.Current == ProcedureId.Main
                && operation.CleanupDone && !operation.ReleaseBlocked;

        private async UniTask RecoverAndReleaseAsync(RoomFlowOperation operation, bool afterTransition)
        {
            // Main 刚入场时让到下一轮 Update；页面恢复不在阶段迁移调用栈内执行。
            if (afterTransition) await UniTask.Yield(PlayerLoopTiming.Update, _rootToken);
            if (!CanRecover(operation)) return;

            if (!operation.RecoveryDone)
            {
                if (!operation.TryBeginRecovery()) return;
                Func<RoomFlowOperation, UniTask> recovery = _lifetime.RecoveryStep;
                if (!operation.RecoverySuppressed && recovery != null) await recovery(operation);
                operation.MarkRecoveryDone();
            }

            if (CanRecover(operation)) _lifetime.Release(operation);
        }

        private static BattleLaunchResult Busy()
            => BattleLaunchResult.Fail(BusyCode, "入场操作进行中（取票/排队/接管/清理）");

        private static BattleLaunchResult Invalid()
            => BattleLaunchResult.Fail(InvalidCode, "入场请求已失效（取消/登录态变化/阶段不允许）");

        private static BattleLaunchResult InvalidTicket(string detail)
        {
            MetaFailure failure = MetaFailure.Invalid(detail);
            return BattleLaunchResult.Fail(failure.Reason, failure.Detail);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleFlowController));
        }
    }
}
