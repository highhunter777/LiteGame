using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteProtocol.MetaWire.Matchmaking;

namespace LiteGame.Business.Lobby.Rooms.Logic.Contracts
{
    /// <summary>Meta 匹配小队与匹配队列 HTTP 端口。</summary>
    public interface IMatchmakingMetaClient
    {
        UniTask<MetaCall<PartyInfo>> CreatePartyAsync(string accessToken, int modeId, CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> JoinPartyAsync(string accessToken, string partyCode, CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> LeavePartyAsync(string accessToken, CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> GetPartyAsync(string accessToken, CancellationToken ct = default);
        UniTask<MetaCall<MatchTicketStatus>> EnqueueMatchAsync(string accessToken, int modeId, string buildHash,
            string partyId = null, CancellationToken ct = default);
        UniTask<MetaCall<MatchTicketStatus>> CancelMatchAsync(string accessToken, string ticketId = null,
            CancellationToken ct = default);
        UniTask<MetaCall<MatchTicketStatus>> PollMatchStatusAsync(string accessToken, CancellationToken ct = default);
    }

    /// <summary>表现层只读匹配状态投影（隔离 Presentation 对 LiteProtocol 的直接引用）。</summary>
    public readonly struct MatchStatusView
    {
        public string Status { get; }
        public string TicketId { get; }
        public string RoomId { get; }

        public MatchStatusView(string status, string ticketId, string roomId)
        {
            Status = status ?? string.Empty;
            TicketId = ticketId ?? string.Empty;
            RoomId = roomId ?? string.Empty;
        }
    }

    /// <summary>授权后的匹配与小队用例端口（不向表现层暴露令牌与协议 DTO）。</summary>
    public interface IMatchmakingSession
    {
        UniTask<MetaCall<PartyInfo>> CreatePartyAsync(int modeId = 0, CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> JoinPartyAsync(string partyCode, CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> LeavePartyAsync(CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> GetPartyAsync(CancellationToken ct = default);
        UniTask<MetaCall<MatchStatusView>> EnqueueAsync(int modeId = 0, string partyId = null,
            CancellationToken ct = default);
        UniTask<MetaCall<MatchStatusView>> CancelAsync(string ticketId = null, CancellationToken ct = default);
        UniTask<MetaCall<MatchStatusView>> PollStatusAsync(CancellationToken ct = default);
    }
}
