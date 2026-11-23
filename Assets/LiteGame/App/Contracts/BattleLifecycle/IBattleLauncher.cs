using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.App.Contracts.BattleLifecycle
{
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
}
