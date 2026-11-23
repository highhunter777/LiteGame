using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;

using LiteFramework.Hosting.Identity;


namespace LiteGame.Business.Lobby.Rooms.Logic.Http
{
    /// <summary>大厅授权请求：捕获本次账号代次，拒绝跨账号晚到响应；401 交账号域处理。</summary>
    public sealed class LobbyAccountSession : ILobbyAccountSession
    {
        private readonly ILobbyMetaClient _client;
        private readonly IdentityContext _identity;
        private readonly IAccountDomain _domain;
        private readonly string _template;
        private readonly string _gmKey;

        public LobbyAccountSession(ILobbyMetaClient client, IdentityContext identity, IAccountDomain domain,
            string template = null, string gmKey = null)
        {
            _client = client;
            _identity = identity ?? throw new ArgumentNullException(nameof(identity));
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _template = template ?? string.Empty;
            _gmKey = gmKey ?? string.Empty;
        }

        public string AccountId => _domain.AccountId;
        public bool IsLoggedIn => _domain.IsOpen;

        public UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.ListRoomsAsync(token, cancellation), ct);

        public UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId,
            CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.RequestJoinTicketAsync(
                token, roomId ?? "", _identity.Handshake.BuildHash, cancellation), ct);

        public UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default)
            => CreateRoomTicketAsync(mapId, expectedPlayers, NullIfEmpty(_template), NullIfEmpty(_gmKey), ct);

        public UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId, int expectedPlayers,
            string template, string gmKey, CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.CreateRoomAsync(token,
                _identity.Handshake.BuildHash, mapId, expectedPlayers, template, gmKey, cancellation), ct);

        public UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecordsAsync(int limit, CancellationToken ct = default)
            => ExecuteAuthorizedAsync((token, cancellation) => _client.ListRecentMatchesAsync(token, limit, cancellation), ct);

        private UniTask<MetaCall<T>> ExecuteAuthorizedAsync<T>(
            Func<string, CancellationToken, UniTask<MetaCall<T>>> request, CancellationToken ct)
            => _client == null
                ? UniTask.FromResult(MetaCall<T>.Failed(
                    MetaFailure.Rejected(0, "entry.not-configured", "未配置服务器地址（-meta.url）")))
                : _domain.ExecuteAuthorizedAsync(request, ct);

        public void Logout(string reason) => _domain.Revoke(AccountCloseReason.Logout);

        private static string NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;
    }
}
