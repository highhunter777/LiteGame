using LiteGame.Battle.Session.Online.Logic.Network.Session;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteProtocol.Proto;

namespace LiteGame.Battle.Session.Online.Logic.Room
{
    /// <summary>在客户端主循环投影候战状态，并关联当前会话的开局裁决。</summary>
    public sealed class RoomBridge : IRoomSessionBridge, IRoomWaitingSession
    {
        private readonly TimeSpan _startMatchTimeout;
        private Binding _binding;
        private uint _snapshotVersion;

        public RoomBridge(TimeSpan? startMatchTimeout = null)
        {
            _startMatchTimeout = startMatchTimeout ?? TimeSpan.FromSeconds(5);
            if (_startMatchTimeout < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(startMatchTimeout));
        }

        public RoomWaitingSnapshot Snapshot { get; private set; }
        public event Action<RoomWaitingChangedEvent> Changed;

        public void BindSession(IRoomSessionFace session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            Binding previous = _binding;
            if (ReferenceEquals(previous?.Session, session)) return;

            var binding = new Binding(this, session);
            _binding = binding;
            previous?.Unsubscribe();
            binding.Subscribe();
            try
            {
                if (session.HasStarted)
                    Close(binding, StartMatchStatus.Started);
                else if (session.HasEnded || session.Phase == ClientSessionPhase.Failed)
                    Close(binding, StartMatchStatus.SessionEnded);
                else
                    Publish(binding, session.Seats);
            }
            finally
            {
                previous?.Complete(new StartMatchResult(StartMatchStatus.SessionEnded));
            }
        }

        public void UnbindSession()
        {
            if (_binding != null) Close(_binding, StartMatchStatus.SessionEnded);
        }

        public async UniTask<StartMatchResult> StartMatchAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            Binding binding = _binding;
            if (binding == null || Snapshot == null || binding.Session.Phase != ClientSessionPhase.Connected)
                return new StartMatchResult(StartMatchStatus.Unavailable);
            if (binding.Pending != null)
                return new StartMatchResult(StartMatchStatus.Busy);

            // 响应可以在发送时同步到达，先占用当前绑定的在途槽。
            var pending = new UniTaskCompletionSource<StartMatchResult>();
            binding.Pending = pending;
            if (!binding.Session.TrySendStartMatchRequest())
            {
                if (!ReferenceEquals(binding.Pending, pending)) return await pending.Task;
                binding.Pending = null;
                return new StartMatchResult(StartMatchStatus.Unavailable);
            }

            // 取消和超时只结束调用方的等待，协议裁决仍归这笔请求。
            ct.ThrowIfCancellationRequested();
            UniTask<StartMatchResult> decision = pending.Task;
            if (decision.Status != UniTaskStatus.Pending) return await decision;
            if (_startMatchTimeout == TimeSpan.Zero)
                return new StartMatchResult(StartMatchStatus.Unconfirmed);

            using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
            using var timer = wait.CancelAfterSlim(_startMatchTimeout, DelayType.Realtime);
            try
            {
                return await decision.AttachExternalCancellation(wait.Token);
            }
            catch (OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                return new StartMatchResult(StartMatchStatus.Unconfirmed);
            }
        }

        private void Close(Binding binding, StartMatchStatus status)
        {
            if (!ReferenceEquals(_binding, binding)) return;
            _binding = null;
            binding.Unsubscribe();
            SetSnapshot(null);
            binding.Complete(new StartMatchResult(status));
        }

        private void Publish(Binding binding, RoomSeats seats)
        {
            if (!ReferenceEquals(_binding, binding)) return;
            int count = seats?.Seats.Count ?? 0;
            var list = new List<RoomWaitingSeat>(count);
            for (int i = 0; i < count; i++)
            {
                SeatInfo seat = seats.Seats[i];
                list.Add(new RoomWaitingSeat(seat.PlayerId, seat.DisplayName, seat.Connected));
            }
            SetSnapshot(new RoomWaitingSnapshot(binding.Session.IsOwner, binding.Session.ExpectedPlayers, list));
        }

        private void SetSnapshot(RoomWaitingSnapshot snapshot)
        {
            if (ReferenceEquals(Snapshot, snapshot)) return;
            Snapshot = snapshot;
            uint version = ++_snapshotVersion;
            Action<RoomWaitingChangedEvent> changed = Changed;
            if (changed == null) return;
            foreach (Action<RoomWaitingChangedEvent> handler in changed.GetInvocationList())
            {
                // 前一个订阅者可能已在回调中换房或摘除会话。
                if (version != _snapshotVersion) break;
                try { handler(default); }
                catch (Exception ex) { Log.Error("RoomBridge 订阅者异常:" + ex.Message, LogTag.UI); }
            }
        }

        private sealed class Binding
        {
            private readonly RoomBridge _bridge;

            internal Binding(RoomBridge bridge, IRoomSessionFace session)
            {
                _bridge = bridge;
                Session = session;
            }

            internal IRoomSessionFace Session { get; }
            internal UniTaskCompletionSource<StartMatchResult> Pending { get; set; }

            internal void Subscribe()
            {
                Session.OwnerChanged += OnOwnerChanged;
                Session.RoomSeatsChanged += OnRoomSeatsChanged;
                Session.StartMatchDenied += OnDenied;
                Session.StartGameReceived += OnStarted;
                Session.MatchEndedReceived += OnEnded;
                Session.PhaseChanged += OnPhaseChanged;
            }

            internal void Unsubscribe()
            {
                Session.OwnerChanged -= OnOwnerChanged;
                Session.RoomSeatsChanged -= OnRoomSeatsChanged;
                Session.StartMatchDenied -= OnDenied;
                Session.StartGameReceived -= OnStarted;
                Session.MatchEndedReceived -= OnEnded;
                Session.PhaseChanged -= OnPhaseChanged;
            }

            internal void Complete(StartMatchResult result)
            {
                UniTaskCompletionSource<StartMatchResult> pending = Pending;
                Pending = null;
                pending?.TrySetResult(result);
            }

            private void OnOwnerChanged(OwnerChanged _)
            {
                if (ReferenceEquals(_bridge._binding, this)) _bridge.Publish(this, Session.Seats);
            }

            private void OnRoomSeatsChanged(RoomSeats seats) => _bridge.Publish(this, seats);

            private void OnDenied(StartMatchResponse response)
            {
                if (!ReferenceEquals(_bridge._binding, this) || response == null || response.Ok) return;
                string reason = string.IsNullOrEmpty(response.Reason) ? "denied" : response.Reason;
                Complete(new StartMatchResult(StartMatchStatus.Rejected, reason));
            }

            private void OnStarted(StartGame _) => _bridge.Close(this, StartMatchStatus.Started);

            private void OnEnded(MatchEnded _) => _bridge.Close(this, StartMatchStatus.SessionEnded);

            private void OnPhaseChanged(ClientSessionPhase _, ClientSessionPhase current)
            {
                if (current == ClientSessionPhase.Failed) _bridge.Close(this, StartMatchStatus.SessionEnded);
            }
        }
    }
}
