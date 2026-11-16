using LiteGame.Lobby.Http;
using LiteGame.Lobby.Queries;
using LiteGame.Lobby.RoomFlow;
using LiteGame.Account;
using LiteGame.Account.Http;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using MetaWire;

namespace LiteGame.Lobby
{
    /// <summary>大厅用例入口：房间与战绩投影、进退房请求；账号生命周期由 Account 持有。</summary>
    public sealed class LobbySession : ILobbySession
    {
        /// <summary>战绩查询条数（服务端上限 100 裁剪）。</summary>
        public const int RecordsLimit = 20;

        private const string NotLoggedInCode = "entry.not-logged-in";

        private readonly IAccountDomain _domain;
        private readonly IMetaConfigFacts _facts;
        private readonly ILobbyAccountSession _account;
        private readonly IRoomFlow _rooms;
        private readonly Func<cfg.Tables> _tables;

        public LobbySession(IAccountDomain domain, IMetaConfigFacts facts, ILobbyAccountSession account, IRoomFlow rooms,
            Func<cfg.Tables> tables = null)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _account = account ?? throw new ArgumentNullException(nameof(account));
            _rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
            _tables = tables;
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

        public async UniTask<MetaResult<string>> QuickEnterAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<string>.Fail("entry.not-configured");
            if (RequireAccount() == null) return MetaResult<string>.Fail(NotLoggedInCode);
            MetaCall<JoinTicketInfo> call = await _rooms.EnterRoomAsync("", ct);
            return call.Ok ? MetaResult<string>.Success(call.Value.RoomId) : MetaResult<string>.Fail(MetaFailure.GetReason(call.Failure));
        }

        public async UniTask<MetaResult<string>> CreateRoomAsync(int mapId, int expectedPlayers,
            CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<string>.Fail("entry.not-configured");
            if (RequireAccount() == null) return MetaResult<string>.Fail(NotLoggedInCode);
            MetaCall<JoinTicketInfo> call = await _rooms.CreateRoomAsync(mapId, expectedPlayers, ct);
            return call.Ok ? MetaResult<string>.Success(call.Value.RoomId) : MetaResult<string>.Fail(MetaFailure.GetReason(call.Failure));
        }

        public async UniTask<MetaResult<string>> EnterRoomAsync(string roomId, CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<string>.Fail("entry.not-configured");
            if (RequireAccount() == null) return MetaResult<string>.Fail(NotLoggedInCode);
            MetaCall<JoinTicketInfo> call = await _rooms.EnterRoomAsync(roomId ?? string.Empty, ct);
            return call.Ok ? MetaResult<string>.Success(call.Value.RoomId) : MetaResult<string>.Fail(MetaFailure.GetReason(call.Failure));
        }

        public async UniTask<MetaResult<IReadOnlyList<MetaRecordRow>>> ListRecordsAsync(
            CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<IReadOnlyList<MetaRecordRow>>.Fail("entry.not-configured");
            ILobbyAccountSession account = RequireAccount();
            if (account == null) return MetaResult<IReadOnlyList<MetaRecordRow>>.Fail(NotLoggedInCode);
            MetaCall<IReadOnlyList<MatchRecordInfo>> call = await account.ListRecordsAsync(RecordsLimit, ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok) return MetaResult<IReadOnlyList<MetaRecordRow>>.Fail(MetaFailure.GetReason(call.Failure));

            var rows = new List<MetaRecordRow>();
            if (call.Value != null)
            {
                for (int i = 0; i < call.Value.Count; i++)
                {
                    MatchRecordInfo record = call.Value[i];
                    rows.Add(new MetaRecordRow(record.MatchId, record.Kills, record.Deaths,
                        ((global::LiteSim.Match.MatchEndReason)record.GameplayEndReason).ToString(),
                        FormatTime(record.FinishedAtMs)));
                }
            }
            return MetaResult<IReadOnlyList<MetaRecordRow>>.Success(rows);
        }

        public void LeaveMatch() => _rooms.LeaveMatch();

        private ILobbyAccountSession RequireAccount() => _domain.IsOpen ? _account : null;

        private string MapDisplayName(int mapId)
        {
            if (mapId <= 0 || _tables == null) return string.Empty;
            cfg.map row = _tables().Tbmap?.GetOrDefault(mapId);
            return row?.Name ?? string.Empty;
        }

        private static string FormatTime(long finishedAtMs)
            => finishedAtMs <= 0
                ? string.Empty
                : DateTimeOffset.FromUnixTimeMilliseconds(finishedAtMs).ToLocalTime()
                    .ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);

    }
}
