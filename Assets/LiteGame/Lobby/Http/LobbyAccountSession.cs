using LiteGame.Account;
using LiteGame.Account.Http;
using LiteGame.Lobby.Http;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using MetaWire;
using LiteFramework.Hosting.Identity;


namespace LiteGame.Lobby.Http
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

        public async UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return NotConfigured<IReadOnlyList<LobbyInstanceView>>();
            AccountSession account = _domain.Account;
            if (!_domain.IsOpen || account == null || !account.TryGetAccessToken(out string token)) return NotLoggedIn<IReadOnlyList<LobbyInstanceView>>();
            MetaCall<IReadOnlyList<LobbyInstanceView>> call = await _client.ListRoomsAsync(token, ct);
            ct.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_domain.Account, account) || !account.IsLoggedIn) return NotLoggedIn<IReadOnlyList<LobbyInstanceView>>();
            account.ObserveFailure(call.Failure);
            return call;
        }

        public async UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId,
            CancellationToken ct = default)
        {
            if (!IsConfigured) return NotConfigured<JoinTicketInfo>();
            AccountSession account = _domain.Account;
            if (!_domain.IsOpen || account == null || !account.TryGetAccessToken(out string token)) return NotLoggedIn<JoinTicketInfo>();
            ct.ThrowIfCancellationRequested();
            MetaCall<JoinTicketInfo> call = await _client.RequestJoinTicketAsync(
                token, roomId ?? "", _identity.Handshake.BuildHash, ct);
            ct.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_domain.Account, account) || !account.IsLoggedIn) return NotLoggedIn<JoinTicketInfo>();
            account.ObserveFailure(call.Failure);
            return call;
        }

        public UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default)
            => CreateRoomTicketAsync(mapId, expectedPlayers, NullIfEmpty(_template), NullIfEmpty(_gmKey), ct);

        public async UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId, int expectedPlayers,
            string template, string gmKey, CancellationToken ct = default)
        {
            if (!IsConfigured) return NotConfigured<JoinTicketInfo>();
            AccountSession account = _domain.Account;
            if (!_domain.IsOpen || account == null || !account.TryGetAccessToken(out string token)) return NotLoggedIn<JoinTicketInfo>();
            ct.ThrowIfCancellationRequested();
            MetaCall<JoinTicketInfo> call = await _client.CreateRoomAsync(token, _identity.Handshake.BuildHash,
                mapId, expectedPlayers, template, gmKey, ct);
            ct.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_domain.Account, account) || !account.IsLoggedIn) return NotLoggedIn<JoinTicketInfo>();
            account.ObserveFailure(call.Failure);
            return call;
        }

        public async UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecordsAsync(int limit, CancellationToken ct = default)
        {
            if (!IsConfigured) return NotConfigured<IReadOnlyList<MatchRecordInfo>>();
            AccountSession account = _domain.Account;
            if (!_domain.IsOpen || account == null || !account.TryGetAccessToken(out string token)) return NotLoggedIn<IReadOnlyList<MatchRecordInfo>>();
            MetaCall<IReadOnlyList<MatchRecordInfo>> call = await _client.ListRecentMatchesAsync(token, limit, ct);
            ct.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_domain.Account, account) || !account.IsLoggedIn) return NotLoggedIn<IReadOnlyList<MatchRecordInfo>>();
            account.ObserveFailure(call.Failure);
            return call;
        }

        public void Logout(string reason) => _domain.Revoke(AccountCloseReason.Logout);

        private bool IsConfigured => _client != null;

        private static string NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;

        private static MetaCall<T> NotConfigured<T>()
            => MetaCall<T>.Failed(MetaFailure.Rejected(0, "entry.not-configured", "未配置服务器地址（-meta.url）"));

        private static MetaCall<T> NotLoggedIn<T>()
            => MetaCall<T>.Failed(MetaFailure.Rejected(0, "entry.not-logged-in", "未登录"));

    }
}
