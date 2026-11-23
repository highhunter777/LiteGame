using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteProtocol.MetaWire.Lobby;

namespace LiteGame.Business.Lobby.Rooms.Logic
{
    /// <summary>大厅用例入口：房间投影与联机入场请求。</summary>
    public sealed class LobbySession : ILobbySession
    {
        private const string NotLoggedInCode = "entry.not-logged-in";

        private readonly IAccountDomain _domain;
        private readonly IMetaConfigFacts _facts;
        private readonly ILobbyAccountSession _account;
        private readonly IBattleLauncher _battleLauncher;
        private readonly Func<int, string> _mapDisplayName;

        public LobbySession(IAccountDomain domain, IMetaConfigFacts facts, ILobbyAccountSession account,
            IBattleLauncher battleLauncher,
            Func<int, string> mapDisplayName = null)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _account = account ?? throw new ArgumentNullException(nameof(account));
            _battleLauncher = battleLauncher ?? throw new ArgumentNullException(nameof(battleLauncher));
            _mapDisplayName = mapDisplayName;
        }

        public bool IsConfigured => _facts.IsConfigured;
        public string AccountId => _domain.AccountId ?? string.Empty;

        public async UniTask<MetaResult<IReadOnlyList<MetaRoomRow>>> ListRoomsAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<IReadOnlyList<MetaRoomRow>>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaResult<IReadOnlyList<MetaRoomRow>>.Fail(NotLoggedInCode);
            MetaCall<IReadOnlyList<LobbyInstanceView>> call = await account.ListRoomsAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok) return MetaResult<IReadOnlyList<MetaRoomRow>>.Fail(MetaFailure.GetReason(call.Failure));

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
            return MetaResult<IReadOnlyList<MetaRoomRow>>.Success(rows);
        }

        public UniTask<MetaResult<string>> QuickEnterAsync(CancellationToken ct = default)
            => EnterRoomAsync(string.Empty, ct);

        public async UniTask<MetaResult<string>> CreateRoomAsync(int mapId, int expectedPlayers,
            CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<string>.Fail("entry.not-configured");
            if (RequireAccount() == null) return MetaResult<string>.Fail(NotLoggedInCode);
            BattleLaunchResult result = await _battleLauncher.CreateRoomAsync(mapId, expectedPlayers, ct);
            return ToLobbyResult(result);
        }

        public async UniTask<MetaResult<string>> EnterRoomAsync(string roomId, CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<string>.Fail("entry.not-configured");
            if (RequireAccount() == null) return MetaResult<string>.Fail(NotLoggedInCode);
            BattleLaunchResult result = await _battleLauncher.EnterRoomAsync(roomId ?? string.Empty, ct);
            return ToLobbyResult(result);
        }

        private static MetaResult<string> ToLobbyResult(BattleLaunchResult result)
            => result.Ok ? MetaResult<string>.Success(result.RoomId) : MetaResult<string>.Fail(result.Reason);

        private ILobbyAccountSession RequireAccount() => _domain.IsOpen ? _account : null;

        private string MapDisplayName(int mapId)
        {
            return mapId > 0 ? _mapDisplayName?.Invoke(mapId) ?? string.Empty : string.Empty;
        }

    }
}
