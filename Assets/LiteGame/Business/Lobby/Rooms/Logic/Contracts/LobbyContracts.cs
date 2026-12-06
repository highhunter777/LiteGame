using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;
using LiteProtocol.MetaWire.Matchmaking;

namespace LiteGame.Business.Lobby.Rooms.Logic.Contracts
{
    /// <summary>Meta 大厅、自定义房、匹配与战绩 HTTP 客户端端口。</summary>
    public interface ILobbyMetaClient
    {
        UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string accessToken, string roomId,
            string buildHash, CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomAsync(string accessToken, string buildHash, int mapId = 0,
            int expectedPlayers = 0, string template = null, string gmKey = null, CancellationToken ct = default);
        UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(string accessToken,
            CancellationToken ct = default);
        UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecentMatchesAsync(string accessToken, int limit,
            CancellationToken ct = default);

        UniTask<MetaCall<CustomRoomView>> CreateCustomRoomAsync(string accessToken, string buildHash, int mapId = 0,
            int expectedPlayers = 0, string template = null, string gmKey = null, CancellationToken ct = default);
        UniTask<MetaCall<CustomRoomView>> JoinCustomRoomAsync(string accessToken, string roomId, string buildHash,
            CancellationToken ct = default);
        UniTask<MetaCall<bool>> LeaveCustomRoomAsync(string accessToken, CancellationToken ct = default);
        UniTask<MetaCall<CustomRoomView>> GetCurrentCustomRoomAsync(string accessToken, CancellationToken ct = default);
        UniTask<MetaCall<CustomRoomView>> StartCustomRoomAsync(string accessToken, string buildHash,
            CancellationToken ct = default);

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

    /// <summary>大厅授权会话端口：统一承接房间、自定义候战房、票据、匹配与战绩；不向调用方暴露令牌。</summary>
    public interface ILobbyAccountSession
    {
        bool IsConfigured { get; }
        string AccountId { get; }
        bool IsLoggedIn { get; }
        void Logout(string reason);

        UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId, CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId, int expectedPlayers,
            string template, string gmKey, CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateTestRoomTicketAsync(int mapId, string roomKey,
            CancellationToken ct = default);
        UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecordsAsync(int limit, CancellationToken ct = default);

        UniTask<MetaCall<CustomRoomView>> CreateCustomRoomAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default);
        UniTask<MetaCall<CustomRoomView>> JoinCustomRoomAsync(string roomId, CancellationToken ct = default);
        UniTask<MetaCall<bool>> LeaveCustomRoomAsync(CancellationToken ct = default);
        UniTask<MetaCall<CustomRoomView>> GetCurrentCustomRoomAsync(CancellationToken ct = default);
        UniTask<MetaCall<CustomRoomView>> StartCustomRoomAsync(CancellationToken ct = default);

        UniTask<MetaCall<PartyInfo>> CreatePartyAsync(int modeId = 0, CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> JoinPartyAsync(string partyCode, CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> LeavePartyAsync(CancellationToken ct = default);
        UniTask<MetaCall<PartyInfo>> GetPartyAsync(CancellationToken ct = default);
        UniTask<MetaCall<MatchStatusView>> EnqueueAsync(int modeId = 0, string partyId = null,
            CancellationToken ct = default);
        UniTask<MetaCall<MatchStatusView>> CancelAsync(string ticketId = null, CancellationToken ct = default);
        UniTask<MetaCall<MatchStatusView>> PollStatusAsync(CancellationToken ct = default);
    }

    /// <summary>大厅与自定义候战房页面用例端口（LobbyPresenter + RoomPresenter 共用）。</summary>
    public interface ILobbySession
    {
        bool IsConfigured { get; }
        string AccountId { get; }
        RoomWaitingSnapshot CurrentRoom { get; }

        UniTask<MetaCall<IReadOnlyList<MetaRoomRow>>> ListRoomsAsync(CancellationToken ct = default);
        UniTask<MetaCall<string>> QuickEnterAsync(CancellationToken ct = default);
        UniTask<MetaCall<string>> CreateRoomAsync(int mapId, int expectedPlayers, CancellationToken ct = default);
        UniTask<MetaCall<string>> EnterRoomAsync(string roomId, CancellationToken ct = default);
        BattleLaunchResult EnterMatchWithTicket(string address, string roomId, string ticket);

        UniTask<MetaCall<RoomWaitingSnapshot>> RefreshRoomAsync(CancellationToken ct = default);
        UniTask<MetaCall<bool>> LeaveRoomAsync(CancellationToken ct = default);
        UniTask<MetaCall<RoomWaitingSnapshot>> StartRoomAsync(CancellationToken ct = default);
        BattleLaunchResult EnterStartedBattle();
    }

    /// <summary>表现层只读匹配状态投影。</summary>
    public readonly struct MatchStatusView
    {
        public string Status { get; }
        public string TicketId { get; }
        public string RoomId { get; }
        public string Address { get; }
        public string Ticket { get; }

        public MatchStatusView(string status, string ticketId, string roomId,
            string address = null, string ticket = null)
        {
            Status = status ?? string.Empty;
            TicketId = ticketId ?? string.Empty;
            RoomId = roomId ?? string.Empty;
            Address = address ?? string.Empty;
            Ticket = ticket ?? string.Empty;
        }

        public bool HasJoinTicket => !string.IsNullOrEmpty(Address)
            && !string.IsNullOrEmpty(RoomId)
            && !string.IsNullOrEmpty(Ticket);
    }

    /// <summary>候战自定义房快照（Meta 视图直投，供 RoomPresenter 与 Page_RoomView 消费）。</summary>
    public sealed class RoomWaitingSnapshot
    {
        public string RoomId { get; }
        public string Status { get; }
        public bool IsOwner { get; }
        public int ExpectedPlayers { get; }
        public IReadOnlyList<RoomWaitingSeat> Seats { get; }
        public bool ReadyToEnterBattle { get; }

        public RoomWaitingSnapshot(bool isOwner, int expectedPlayers, IEnumerable<RoomWaitingSeat> seats,
            string roomId = null, string status = "waiting", bool readyToEnterBattle = false)
        {
            RoomId = roomId ?? string.Empty;
            Status = status ?? string.Empty;
            IsOwner = isOwner;
            ExpectedPlayers = expectedPlayers;
            Seats = seats != null ? new List<RoomWaitingSeat>(seats).AsReadOnly() : Array.Empty<RoomWaitingSeat>();
            ReadyToEnterBattle = readyToEnterBattle;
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

    public readonly struct LobbyMapOption
    {
        public LobbyMapOption(int id, string name)
        {
            Id = id;
            Name = name ?? string.Empty;
        }

        public int Id { get; }
        public string Name { get; }
    }

    /// <summary>大厅房间行（页面列表投影）。</summary>
    public sealed class MetaRoomRow
    {
        public readonly string RoomId;
        public readonly int Players;
        public readonly int ExpectedPlayers;
        public readonly int MapId;
        public readonly string MapName;

        public MetaRoomRow(string roomId, int players, int expectedPlayers, int mapId, string mapName)
        {
            RoomId = roomId ?? string.Empty;
            Players = players;
            ExpectedPlayers = expectedPlayers;
            MapId = mapId;
            MapName = mapName ?? string.Empty;
        }
    }
}
