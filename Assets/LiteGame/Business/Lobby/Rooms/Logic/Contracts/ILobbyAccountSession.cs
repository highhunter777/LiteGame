using LiteGame.Business.Account.Login.Logic.Contracts;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;

namespace LiteGame.Business.Lobby.Rooms.Logic.Contracts
{
    /// <summary>大厅授权端点能力：房间、取票、建房与战绩；不向调用方暴露令牌。</summary>
    public interface ILobbyAccountSession
    {
        string AccountId { get; }
        bool IsLoggedIn { get; }

        UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId, CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId, int expectedPlayers,
            string template, string gmKey, CancellationToken ct = default);
        UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecordsAsync(int limit, CancellationToken ct = default);
        void Logout(string reason);
    }
}
