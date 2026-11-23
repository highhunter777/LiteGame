
using LiteGame.Business.Account.Login.Logic.Contracts;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.Business.Lobby.Rooms.Logic.Contracts
{
    /// <summary>
    /// 大厅页面消费能力：房间列表与联机入场。
    /// 异步结果与取消由 UniTask 和 CancellationToken 承接。
    /// </summary>
    public interface ILobbySession
    {
        bool IsConfigured { get; }
        string AccountId { get; }

        UniTask<MetaResult<IReadOnlyList<MetaRoomRow>>> ListRoomsAsync(CancellationToken ct = default);
        UniTask<MetaResult<string>> QuickEnterAsync(CancellationToken ct = default);
        UniTask<MetaResult<string>> CreateRoomAsync(int mapId, int expectedPlayers, CancellationToken ct = default);
        UniTask<MetaResult<string>> EnterRoomAsync(string roomId, CancellationToken ct = default);
    }
}
