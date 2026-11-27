using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.App.Contracts.BattleLifecycle
{
    /// <summary>The assigned room ID after queueing, or a stable failure reason and diagnostic detail.</summary>
    public readonly struct BattleLaunchResult
    {
        public readonly bool Ok;
        public readonly string RoomId;
        public readonly string Reason;
        public readonly string Detail;

        private BattleLaunchResult(bool ok, string roomId, string reason, string detail)
        {
            Ok = ok;
            RoomId = roomId;
            Reason = reason;
            Detail = detail;
        }

        public static BattleLaunchResult Success(string roomId)
            => new BattleLaunchResult(true, roomId, null, null);

        public static BattleLaunchResult Fail(string reason, string detail = null)
            => new BattleLaunchResult(false, null, reason, detail);
    }

    /// <summary>Requests battle entry. Success means the transition was queued.</summary>
    public interface IBattleLauncher
    {
        BattleLaunchResult StartLocal(LocalBattleRequest request);

        /// <summary>An empty room ID requests quick entry.</summary>
        UniTask<BattleLaunchResult> EnterRoomAsync(string roomId, CancellationToken ct = default);

        UniTask<BattleLaunchResult> CreateRoomAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default);

        UniTask<BattleLaunchResult> CreateTestRoomAsync(int mapId, string roomKey,
            CancellationToken ct = default);
    }

    public interface IBattleLookPreferences
    {
        float SensitivityMultiplier { get; }
        float AdsScaleMultiplier { get; }
        bool InvertY { get; }
        bool ToggleAds { get; }
        bool LeftShoulder { get; }
    }

    /// <summary>Requests battle exit, including cancellation of pending entry.</summary>
    public interface IBattleTerminator
    {
        /// <summary>Returns whether there was an entry or battle to leave.</summary>
        bool LeaveMatch();

        /// <summary>
        /// Waits for cleanup. Returns false on cleanup failure or timeout.
        /// Cancellation ends the wait without changing the underlying cleanup.
        /// </summary>
        UniTask<bool> LeaveMatchAsync(CancellationToken ct = default);
    }

    public enum LocalBattleRule
    {
        ShootingRange,
        Standard
    }

    public readonly struct LocalBattleRequest
    {
        public int MapId { get; }
        public LocalBattleRule Rule { get; }
        public ulong Seed { get; }
        public bool NoDeath { get; }
        public bool InfiniteAmmo { get; }
        public bool UseDevLoopback { get; }

        public LocalBattleRequest(int mapId, LocalBattleRule rule, ulong seed,
            bool noDeath = false, bool infiniteAmmo = false, bool useDevLoopback = false)
        {
            MapId = mapId;
            Rule = rule;
            Seed = seed;
            NoDeath = noDeath;
            InfiniteAmmo = infiniteAmmo;
            UseDevLoopback = useDevLoopback;
        }
    }
}
