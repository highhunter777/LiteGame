using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Lobby;

namespace LiteGame.Business.Lobby.Rooms.Logic
{
    /// <summary>大厅与自定义候战房用例入口：房间投影、Meta 自定义房托管、开战持票入局。</summary>
    public sealed class LobbySession : ILobbySession
    {
        private const string NotLoggedInCode = "entry.not-logged-in";

        private readonly IAccountService _domain;
        private readonly ILobbyAccountSession _account;
        private readonly IBattleLauncher _battleLauncher;
        private readonly Func<int, string> _mapDisplayName;

        private RoomWaitingSnapshot _currentRoom;
        private JoinTicketInfo _pendingTicket;

        public LobbySession(IAccountService domain, ILobbyAccountSession account,
            IBattleLauncher battleLauncher, Func<int, string> mapDisplayName = null)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _account = account ?? throw new ArgumentNullException(nameof(account));
            _battleLauncher = battleLauncher ?? throw new ArgumentNullException(nameof(battleLauncher));
            _mapDisplayName = mapDisplayName;
        }

        public bool IsConfigured => _domain.IsConfigured;
        public string AccountId => _domain.AccountId ?? string.Empty;
        public RoomWaitingSnapshot CurrentRoom => _currentRoom;

        public async UniTask<MetaCall<IReadOnlyList<MetaRoomRow>>> ListRoomsAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaCall<IReadOnlyList<MetaRoomRow>>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaCall<IReadOnlyList<MetaRoomRow>>.Fail(NotLoggedInCode);
            MetaCall<IReadOnlyList<LobbyInstanceView>> call = await account.ListRoomsAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok) return MetaCall<IReadOnlyList<MetaRoomRow>>.Failed(call.Failure);

            var rows = new List<MetaRoomRow>();
            if (call.Value != null)
            {
                for (int i = 0; i < call.Value.Count; i++)
                {
                    LobbyInstanceView instance = call.Value[i];
                    if (instance.Rooms == null) continue;
                    for (int j = 0; j < instance.Rooms.Count; j++)
                    {
                        LobbyRoomEntry room = instance.Rooms[j];
                        rows.Add(new MetaRoomRow(room.RoomId, room.Players, room.ExpectedPlayers,
                            room.MapId, MapDisplayName(room.MapId)));
                    }
                }
            }
            return MetaCall<IReadOnlyList<MetaRoomRow>>.OkResult(rows);
        }

        public UniTask<MetaCall<string>> QuickEnterAsync(CancellationToken ct = default)
            => EnterRoomAsync(string.Empty, ct);

        public async UniTask<MetaCall<string>> CreateRoomAsync(int mapId, int expectedPlayers,
            CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaCall<string>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaCall<string>.Fail(NotLoggedInCode);
            MetaCall<CustomRoomView> call = await account.CreateCustomRoomAsync(mapId, expectedPlayers, ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok || call.Value == null)
                return call.Failure != null ? MetaCall<string>.Failed(call.Failure) : MetaCall<string>.Fail("Internal");
            ApplyView(call.Value);
            return MetaCall<string>.OkResult(call.Value.RoomId);
        }

        public async UniTask<MetaCall<string>> EnterRoomAsync(string roomId, CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaCall<string>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaCall<string>.Fail(NotLoggedInCode);
            if (string.IsNullOrEmpty(roomId))
                return ToLobbyCall(await _battleLauncher.EnterRoomAsync(string.Empty, ct));

            MetaCall<CustomRoomView> call = await account.JoinCustomRoomAsync(roomId, ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok || call.Value == null)
                return call.Failure != null ? MetaCall<string>.Failed(call.Failure) : MetaCall<string>.Fail("Internal");
            ApplyView(call.Value);
            return MetaCall<string>.OkResult(call.Value.RoomId);
        }

        public BattleLaunchResult EnterMatchWithTicket(string address, string roomId, string ticket)
            => _battleLauncher.EnterWithTicket(address, roomId, ticket);

        public async UniTask<MetaCall<RoomWaitingSnapshot>> RefreshRoomAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaCall<RoomWaitingSnapshot>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaCall<RoomWaitingSnapshot>.Fail(NotLoggedInCode);
            MetaCall<CustomRoomView> call = await account.GetCurrentCustomRoomAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok || call.Value == null)
                return call.Failure != null
                    ? MetaCall<RoomWaitingSnapshot>.Failed(call.Failure)
                    : MetaCall<RoomWaitingSnapshot>.Fail("Internal");
            return MetaCall<RoomWaitingSnapshot>.OkResult(ApplyView(call.Value));
        }

        public async UniTask<MetaCall<bool>> LeaveRoomAsync(CancellationToken ct = default)
        {
            _currentRoom = null;
            _pendingTicket = null;
            if (!IsConfigured) return MetaCall<bool>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaCall<bool>.Fail(NotLoggedInCode);
            MetaCall<bool> call = await account.LeaveCustomRoomAsync(ct);
            ct.ThrowIfCancellationRequested();
            return call;
        }

        public async UniTask<MetaCall<RoomWaitingSnapshot>> StartRoomAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaCall<RoomWaitingSnapshot>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaCall<RoomWaitingSnapshot>.Fail(NotLoggedInCode);
            MetaCall<CustomRoomView> call = await account.StartCustomRoomAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok || call.Value == null)
                return call.Failure != null
                    ? MetaCall<RoomWaitingSnapshot>.Failed(call.Failure)
                    : MetaCall<RoomWaitingSnapshot>.Fail("Internal");
            return MetaCall<RoomWaitingSnapshot>.OkResult(ApplyView(call.Value));
        }

        public BattleLaunchResult EnterStartedBattle()
        {
            JoinTicketInfo ticket = _pendingTicket;
            if (ticket == null)
                return BattleLaunchResult.Fail("room.no-ticket", "尚无开局票据");
            _pendingTicket = null;
            return _battleLauncher.EnterWithTicket(ticket.Address, ticket.RoomId, ticket.Ticket);
        }

        private RoomWaitingSnapshot ApplyView(CustomRoomView view)
        {
            if (view == null || string.Equals(view.Status, "none", StringComparison.Ordinal))
            {
                _currentRoom = null;
                _pendingTicket = null;
                return new RoomWaitingSnapshot(false, 0, null, string.Empty, "none", false);
            }

            bool isOwner = string.Equals(view.OwnerAccountId, AccountId, StringComparison.Ordinal);
            var seats = new List<RoomWaitingSeat>(view.Seats != null ? view.Seats.Count : 0);
            if (view.Seats != null)
            {
                for (int i = 0; i < view.Seats.Count; i++)
                {
                    CustomRoomSeatInfo s = view.Seats[i];
                    string name = string.IsNullOrEmpty(s.AccountId) ? $"Player {i + 1}" : s.AccountId;
                    seats.Add(new RoomWaitingSeat(i, name, online: true));
                }
            }

            bool ready = string.Equals(view.Status, "starting", StringComparison.Ordinal) && view.JoinTicket != null;
            _pendingTicket = ready ? view.JoinTicket : null;
            _currentRoom = new RoomWaitingSnapshot(isOwner, view.ExpectedPlayers, seats, view.RoomId, view.Status, ready);
            return _currentRoom;
        }

        private static MetaCall<string> ToLobbyCall(BattleLaunchResult result)
            => result.Ok ? MetaCall<string>.OkResult(result.RoomId) : MetaCall<string>.Fail(result.Reason);

        private ILobbyAccountSession RequireAccount() => _domain.IsOpen ? _account : null;

        private string MapDisplayName(int mapId)
            => mapId > 0 ? _mapDisplayName?.Invoke(mapId) ?? string.Empty : string.Empty;
    }
}
