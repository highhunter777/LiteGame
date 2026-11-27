using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Join;

namespace LiteGame.Business.Lobby.Rooms.Logic.Http
{
    /// <summary>票据源适配：检查账号状态并调用大厅授权会话（无账户 = NotLoggedIn；未配置优先）。</summary>
    public sealed class AccountTicketSource : IRoomTicketSource
    {
        private readonly IAccountDomain _domain;
        private readonly ILobbyAccountSession _lobby;
        private readonly IMetaConfigFacts _facts;

        public AccountTicketSource(IAccountDomain domain, ILobbyAccountSession lobby, IMetaConfigFacts facts = null)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _facts = facts;
            _lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
        }

        public bool IsConfigured => _facts != null ? _facts.IsConfigured : _domain.IsConfigured;
        public string AccountId => _domain.AccountId;
        public bool IsLoggedIn => _domain.IsOpen;

        public void Logout(string reason) => _domain.Revoke(AccountCloseReason.Logout);

        public UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId,
            CancellationToken ct = default)
            => WithAccount(session => session.RequestJoinTicketAsync(roomId, ct));

        public UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default)
            => WithAccount(session => session.CreateRoomTicketAsync(mapId, expectedPlayers, ct));

        public UniTask<MetaCall<JoinTicketInfo>> CreateTestRoomTicketAsync(int mapId, string roomKey,
            CancellationToken ct = default)
            => WithAccount(session => session.CreateRoomTicketAsync(mapId, 0,
                RoomTemplates.TestRoomTemplate, roomKey, ct));

        private UniTask<MetaCall<JoinTicketInfo>> WithAccount(
            Func<ILobbyAccountSession, UniTask<MetaCall<JoinTicketInfo>>> request)
        {
            if (!IsConfigured)
                return UniTask.FromResult(MetaCall<JoinTicketInfo>.Failed(
                    MetaFailure.Rejected(0, "entry.not-configured", "未配置服务器地址（-meta.url）")));
            if (!_domain.IsOpen)
                return UniTask.FromResult(MetaCall<JoinTicketInfo>.Failed(
                    MetaFailure.Rejected(0, "entry.not-logged-in", "未登录")));
            return request(_lobby);
        }
    }
}
