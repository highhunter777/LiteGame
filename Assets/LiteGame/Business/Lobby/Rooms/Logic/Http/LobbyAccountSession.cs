using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Identity;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;
using LiteProtocol.MetaWire.Matchmaking;

namespace LiteGame.Business.Lobby.Rooms.Logic.Http
{
    /// <summary>大厅授权请求与票据源：捕获本次账号代次，拒绝跨账号晚到响应；401 交账号域处理。</summary>
    public sealed class LobbyAccountSession : ILobbyAccountSession
    {
        private readonly ILobbyMetaClient _client;
        private readonly ClientIdentity _identity;
        private readonly IAccountService _domain;
        private readonly string _template;
        private readonly string _gmKey;

        public LobbyAccountSession(ILobbyMetaClient client, ClientIdentity identity, IAccountService domain,
            string template = null, string gmKey = null)
        {
            _client = client;
            _identity = identity ?? throw new ArgumentNullException(nameof(identity));
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _template = template ?? string.Empty;
            _gmKey = gmKey ?? string.Empty;
        }

        public bool IsConfigured => _client != null && _domain.IsConfigured;
        public string AccountId => _domain.AccountId;
        public bool IsLoggedIn => _domain.IsOpen;

        public UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.ListRoomsAsync(token, cancellation), ct);

        public UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId,
            CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.RequestJoinTicketAsync(
                token, roomId ?? "", _identity.BuildHash, cancellation), ct);

        public UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default)
            => CreateRoomTicketAsync(mapId, expectedPlayers, NullIfEmpty(_template), NullIfEmpty(_gmKey), ct);

        public UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId, int expectedPlayers,
            string template, string gmKey, CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.CreateRoomAsync(token,
                _identity.BuildHash, mapId, expectedPlayers, template, gmKey, cancellation), ct);

        public UniTask<MetaCall<JoinTicketInfo>> CreateTestRoomTicketAsync(int mapId, string roomKey,
            CancellationToken ct = default)
            => CreateRoomTicketAsync(mapId, 0, RoomTemplates.TestRoomTemplate, roomKey, ct);

        public UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecordsAsync(int limit, CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.ListRecentMatchesAsync(token, limit, cancellation), ct);

        public UniTask<MetaCall<CustomRoomView>> CreateCustomRoomAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.CreateCustomRoomAsync(token,
                _identity.BuildHash, mapId, expectedPlayers, NullIfEmpty(_template), NullIfEmpty(_gmKey), cancellation), ct);

        public UniTask<MetaCall<CustomRoomView>> JoinCustomRoomAsync(string roomId, CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.JoinCustomRoomAsync(
                token, roomId ?? "", _identity.BuildHash, cancellation), ct);

        public UniTask<MetaCall<bool>> LeaveCustomRoomAsync(CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.LeaveCustomRoomAsync(token, cancellation), ct);

        public UniTask<MetaCall<CustomRoomView>> GetCurrentCustomRoomAsync(CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.GetCurrentCustomRoomAsync(token, cancellation), ct);

        public UniTask<MetaCall<CustomRoomView>> StartCustomRoomAsync(CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.StartCustomRoomAsync(
                token, _identity.BuildHash, cancellation), ct);

        public UniTask<MetaCall<PartyInfo>> CreatePartyAsync(int modeId = 0, CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.CreatePartyAsync(token, modeId, cancellation), ct);

        public UniTask<MetaCall<PartyInfo>> JoinPartyAsync(string partyCode, CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.JoinPartyAsync(token, partyCode, cancellation), ct);

        public UniTask<MetaCall<PartyInfo>> LeavePartyAsync(CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.LeavePartyAsync(token, cancellation), ct);

        public UniTask<MetaCall<PartyInfo>> GetPartyAsync(CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.GetPartyAsync(token, cancellation), ct);

        public async UniTask<MetaCall<MatchStatusView>> EnqueueAsync(int modeId = 0, string partyId = null,
            CancellationToken ct = default)
            => ProjectStatus(await ExecuteAuthorizedAsync((token, cancellation) => _client.EnqueueMatchAsync(
                token, modeId, _identity.BuildHash, partyId, cancellation), ct));

        public async UniTask<MetaCall<MatchStatusView>> CancelAsync(string ticketId = null, CancellationToken ct = default)
            => ProjectStatus(await ExecuteAuthorizedAsync((token, cancellation) => _client.CancelMatchAsync(
                token, ticketId, cancellation), ct));

        public async UniTask<MetaCall<MatchStatusView>> PollStatusAsync(CancellationToken ct = default)
            => ProjectStatus(await ExecuteAuthorizedAsync((token, cancellation) => _client.PollMatchStatusAsync(
                token, cancellation), ct));

        private static MetaCall<MatchStatusView> ProjectStatus(MetaCall<MatchTicketStatus> call)
            => call.Ok && call.Value != null
                ? MetaCall<MatchStatusView>.OkResult(new MatchStatusView(
                    call.Value.Status,
                    call.Value.TicketId,
                    call.Value.JoinTicket?.RoomId,
                    call.Value.JoinTicket?.Address,
                    call.Value.JoinTicket?.Ticket))
                : MetaCall<MatchStatusView>.Failed(call.Failure);

        private UniTask<MetaCall<T>> ExecuteAuthorizedAsync<T>(
            Func<string, CancellationToken, UniTask<MetaCall<T>>> request, CancellationToken ct)
            => !IsConfigured
                ? UniTask.FromResult(MetaCall<T>.Failed(
                    MetaFailure.Rejected(0, "entry.not-configured", "未配置服务器地址（-meta.url）")))
                : _domain.ExecuteAuthorizedAsync(request, ct);

        public void Logout(string reason) => _domain.Revoke(AccountCloseReason.Logout);

        private static string NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;
    }
}
