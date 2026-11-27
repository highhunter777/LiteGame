using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.App.Contracts.BattleLifecycle
{
    public interface IRoomWaitingSession
    {
        /// <summary>Current waiting-room facts, or null when there is no waiting room.</summary>
        RoomWaitingSnapshot Snapshot { get; }

        /// <summary>Waits for the server decision. Cancellation ends the caller's wait.</summary>
        UniTask<StartMatchResult> StartMatchAsync(CancellationToken ct = default);
    }

    /// <summary>候战状态变更领域事件；由战斗会话投影经事件总线领域队列广播。</summary>
    public sealed class RoomWaitingChangedEvent
    {
        public RoomWaitingSnapshot Snapshot { get; }

        public RoomWaitingChangedEvent(RoomWaitingSnapshot snapshot = null) => Snapshot = snapshot;
    }

    public sealed class RoomWaitingSnapshot
    {
        public bool IsOwner { get; }
        public int ExpectedPlayers { get; }
        public IReadOnlyList<RoomWaitingSeat> Seats { get; }

        public RoomWaitingSnapshot(bool isOwner, int expectedPlayers, IEnumerable<RoomWaitingSeat> seats)
        {
            IsOwner = isOwner;
            ExpectedPlayers = expectedPlayers;
            Seats = new List<RoomWaitingSeat>(seats).AsReadOnly();
        }
    }

    public readonly struct RoomWaitingSeat
    {
        public long PlayerId { get; }
        public string Name { get; }
        public bool Online { get; }

        public RoomWaitingSeat(long playerId, string name, bool online)
        {
            PlayerId = playerId;
            Name = name ?? string.Empty;
            Online = online;
        }
    }

    public enum StartMatchStatus
    {
        Unavailable,
        Started,
        Rejected,
        Busy,
        Unconfirmed,
        SessionEnded
    }

    public readonly struct StartMatchResult
    {
        public StartMatchStatus Status { get; }
        public string Reason { get; }

        public StartMatchResult(StartMatchStatus status, string reason = null)
        {
            Status = status;
            Reason = reason;
        }
    }
}
