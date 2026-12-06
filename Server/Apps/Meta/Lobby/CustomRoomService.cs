using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Lobby;
using LiteSim.Match;
using Server.Features.Contracts.Lobby;
using Server.Features.Contracts.Validation;

namespace Server.Apps.Meta.Lobby
{
    /// <summary>
    /// Meta 权威自定义候战房服务：托管建房、加入、离房、房主转交与席位投影；
    /// 仅在房主点击开局时才经 <see cref="ILobbyRequests"/> 分配战斗服并为全员签发 JoinTicket（商业标准：开战才连战斗服）。
    /// </summary>
    public sealed class CustomRoomService
    {
        public const int MaxRooms = 512;
        public const int MaxPlayersPerRoom = 8;
        public const long StartingRetentionMs = 120_000;
        public const long IdleRoomTtlMs = 30 * 60_000;
        public const string VirtualInstanceId = "meta-custom-rooms";
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public sealed class OpResult<T>
        {
            public bool Ok { get; }
            public T Value { get; }
            public int StatusCode { get; }
            public string ErrorCode { get; }
            public string MessageKey { get; }

            private OpResult(bool ok, T value, int statusCode, string errorCode, string messageKey)
            {
                Ok = ok;
                Value = value;
                StatusCode = statusCode;
                ErrorCode = errorCode;
                MessageKey = messageKey;
            }

            public static OpResult<T> Success(T value) => new OpResult<T>(true, value, 200, null, null);
            public static OpResult<T> Fail(int statusCode, string errorCode, string messageKey)
                => new OpResult<T>(false, default, statusCode, errorCode, messageKey);
        }

        private sealed class RoomState
        {
            public string RoomId;
            public string OwnerAccountId;
            public int MapId;
            public int ExpectedPlayers;
            public int ModeId;
            public string Template;
            public string GmKey;
            public string Status; // "waiting" | "starting"
            public long UpdatedAtMs;
            public long ExpiresAtMs;
            public readonly List<string> Members = new List<string>(8);
            public readonly Dictionary<string, JoinTicketInfo> Tickets = new Dictionary<string, JoinTicketInfo>(StringComparer.Ordinal);
        }

        private readonly ILobbyRequests _lobby;
        private readonly Func<long> _nowMs;
        private readonly object _gate = new object();
        private readonly Dictionary<string, RoomState> _roomsById = new Dictionary<string, RoomState>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _roomByAccount = new Dictionary<string, string>(StringComparer.Ordinal);

        internal CustomRoomService(ILobbyRequests lobby, Func<long> nowMs)
        {
            _lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
            _nowMs = nowMs ?? throw new ArgumentNullException(nameof(nowMs));
        }

        public OpResult<CustomRoomView> Create(string accountId, CreateRoomRequest request)
        {
            if (string.IsNullOrWhiteSpace(accountId) || request == null)
                return OpResult<CustomRoomView>.Fail(400, LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

            if (!GameModeCatalog.TryResolveOnlineOrDefault(request.ModeId, out GameModeDef mode) || !mode.AllowsCustomRoom)
                return OpResult<CustomRoomView>.Fail(400, LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

            int expected = request.ExpectedPlayers > 0
                ? Math.Clamp(request.ExpectedPlayers, 1, MaxPlayersPerRoom)
                : MaxPlayersPerRoom;

            long now = _nowMs();
            lock (_gate)
            {
                SweepLocked(now);
                LeaveInternalLocked(accountId, now);

                if (_roomsById.Count >= MaxRooms)
                    return OpResult<CustomRoomView>.Fail(503, LobbyErrorCodes.NoCapacity, LobbyErrorCodes.MessageKeyUnavailable);

                string roomId = AllocateRoomIdLocked();
                var room = new RoomState
                {
                    RoomId = roomId,
                    OwnerAccountId = accountId,
                    MapId = request.MapId,
                    ExpectedPlayers = expected,
                    ModeId = (int)mode.Id,
                    Template = request.Template ?? string.Empty,
                    GmKey = request.GmKey ?? string.Empty,
                    Status = "waiting",
                    UpdatedAtMs = now,
                };
                room.Members.Add(accountId);
                _roomsById[roomId] = room;
                _roomByAccount[accountId] = roomId;

                return OpResult<CustomRoomView>.Success(ProjectViewLocked(room, accountId));
            }
        }

        public OpResult<CustomRoomView> Join(string accountId, CustomRoomJoinRequest request)
        {
            if (string.IsNullOrWhiteSpace(accountId) || request == null || string.IsNullOrWhiteSpace(request.RoomId))
                return OpResult<CustomRoomView>.Fail(400, LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

            string targetId = request.RoomId.Trim();
            long now = _nowMs();
            lock (_gate)
            {
                SweepLocked(now);
                if (!_roomsById.TryGetValue(targetId, out RoomState room))
                    return OpResult<CustomRoomView>.Fail(404, "room_not_found", LobbyErrorCodes.MessageKeyInvalidRequest);

                if (room.Members.Contains(accountId))
                {
                    room.UpdatedAtMs = now;
                    return OpResult<CustomRoomView>.Success(ProjectViewLocked(room, accountId));
                }

                if (!string.Equals(room.Status, "waiting", StringComparison.Ordinal))
                    return OpResult<CustomRoomView>.Fail(409, "room_started", LobbyErrorCodes.MessageKeyInvalidRequest);

                if (room.Members.Count >= room.ExpectedPlayers)
                    return OpResult<CustomRoomView>.Fail(409, "room_full", LobbyErrorCodes.MessageKeyUnavailable);

                LeaveInternalLocked(accountId, now);
                room.Members.Add(accountId);
                room.UpdatedAtMs = now;
                _roomByAccount[accountId] = room.RoomId;

                return OpResult<CustomRoomView>.Success(ProjectViewLocked(room, accountId));
            }
        }

        public OpResult<CustomRoomView> Leave(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return OpResult<CustomRoomView>.Fail(400, LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

            long now = _nowMs();
            lock (_gate)
            {
                SweepLocked(now);
                LeaveInternalLocked(accountId, now);
                return OpResult<CustomRoomView>.Success(NoneView());
            }
        }

        public OpResult<CustomRoomView> GetCurrent(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return OpResult<CustomRoomView>.Fail(400, LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

            long now = _nowMs();
            lock (_gate)
            {
                SweepLocked(now);
                if (!_roomByAccount.TryGetValue(accountId, out string roomId)
                    || !_roomsById.TryGetValue(roomId, out RoomState room))
                {
                    return OpResult<CustomRoomView>.Success(NoneView());
                }

                return OpResult<CustomRoomView>.Success(ProjectViewLocked(room, accountId));
            }
        }

        public async Task<OpResult<CustomRoomView>> StartAsync(string accountId, CustomRoomStartRequest request,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return OpResult<CustomRoomView>.Fail(400, LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

            string roomId;
            int mapId;
            int modeId;
            string template;
            string gmKey;
            List<string> members;
            long now = _nowMs();

            lock (_gate)
            {
                SweepLocked(now);
                if (!_roomByAccount.TryGetValue(accountId, out roomId)
                    || !_roomsById.TryGetValue(roomId, out RoomState room))
                {
                    return OpResult<CustomRoomView>.Fail(404, "room_not_found", LobbyErrorCodes.MessageKeyInvalidRequest);
                }

                if (!string.Equals(room.OwnerAccountId, accountId, StringComparison.Ordinal))
                    return OpResult<CustomRoomView>.Fail(403, LobbyErrorCodes.Forbidden, LobbyErrorCodes.MessageKeyInvalidRequest);

                if (string.Equals(room.Status, "starting", StringComparison.Ordinal))
                    return OpResult<CustomRoomView>.Success(ProjectViewLocked(room, accountId));

                mapId = room.MapId;
                modeId = room.ModeId;
                template = room.Template;
                gmKey = room.GmKey;
                members = new List<string>(room.Members);
            }

            string reqId = FieldValidation.IsValid(request?.RequestId, JoinTicketIssueUseCase.MaxFieldBytes)
                ? request.RequestId
                : Guid.NewGuid().ToString("N");
            string buildHash = request?.BuildHash ?? string.Empty;

            // 向 GameRoom 分配对局房间：ExpectedPlayers 按当前实到人数锁定，满员连入即自动开战。
            var createCmd = new CreateRoomCommand
            {
                RequestId = reqId,
                BuildHash = buildHash,
                MapId = mapId,
                ModeId = modeId,
                ExpectedPlayers = Math.Max(1, members.Count),
                Template = string.IsNullOrEmpty(template) ? null : template,
                GmKey = string.IsNullOrEmpty(gmKey) ? null : gmKey,
            };

            JoinTicketIssueUseCase.Result ownerRes = await _lobby.CreateAsync(accountId, createCmd, cancellationToken);
            if (ownerRes is JoinTicketIssueUseCase.Result.Rejected rejected)
            {
                int code = rejected.ErrorCode == LobbyErrorCodes.VersionMismatch ? 409
                    : rejected.ErrorCode == LobbyErrorCodes.Forbidden ? 403 : 400;
                return OpResult<CustomRoomView>.Fail(code, rejected.ErrorCode, rejected.MessageKey);
            }
            if (!(ownerRes is JoinTicketIssueUseCase.Result.Accepted ownerAccepted))
                return OpResult<CustomRoomView>.Fail(503, LobbyErrorCodes.NoCapacity, LobbyErrorCodes.MessageKeyUnavailable);

            var issued = new Dictionary<string, JoinTicketInfo>(StringComparer.Ordinal)
            {
                [accountId] = ToTicketInfo(ownerAccepted),
            };

            for (int i = 0; i < members.Count; i++)
            {
                string member = members[i];
                if (issued.ContainsKey(member)) continue;
                var joinCmd = new JoinTicketCommand
                {
                    RequestId = reqId + "-" + i,
                    RoomId = ownerAccepted.RoomId,
                    BuildHash = buildHash,
                    MapId = mapId,
                    ModeId = modeId,
                    EntryKind = (int)EntryKind.CustomRoom,
                    ExpectedPlayers = Math.Max(1, members.Count),
                    Template = string.IsNullOrEmpty(template) ? null : template,
                    GmKey = string.IsNullOrEmpty(gmKey) ? null : gmKey,
                };
                JoinTicketIssueUseCase.Result memberRes = await _lobby.IssueAsync(member, joinCmd, cancellationToken);
                if (memberRes is JoinTicketIssueUseCase.Result.Accepted memberAccepted)
                    issued[member] = ToTicketInfo(memberAccepted);
            }

            long after = _nowMs();
            lock (_gate)
            {
                if (!_roomsById.TryGetValue(roomId, out RoomState room))
                    return OpResult<CustomRoomView>.Fail(404, "room_not_found", LobbyErrorCodes.MessageKeyInvalidRequest);

                room.Status = "starting";
                room.UpdatedAtMs = after;
                room.ExpiresAtMs = after + StartingRetentionMs;
                room.Tickets.Clear();
                foreach (KeyValuePair<string, JoinTicketInfo> kv in issued)
                    room.Tickets[kv.Key] = kv.Value;

                return OpResult<CustomRoomView>.Success(ProjectViewLocked(room, accountId));
            }
        }

        /// <summary>导出当前等待中的自定义候战房列表（供大厅房间列表合并展示）。</summary>
        public List<LobbyRoomEntry> ProjectWaitingRooms()
        {
            long now = _nowMs();
            var list = new List<LobbyRoomEntry>();
            lock (_gate)
            {
                SweepLocked(now);
                foreach (RoomState room in _roomsById.Values)
                {
                    if (!string.Equals(room.Status, "waiting", StringComparison.Ordinal)) continue;
                    list.Add(new LobbyRoomEntry
                    {
                        RoomId = room.RoomId,
                        Phase = 0,
                        Players = room.Members.Count,
                        ExpectedPlayers = room.ExpectedPlayers,
                        MapId = room.MapId,
                        ModeId = room.ModeId,
                        EntryKind = (int)EntryKind.CustomRoom,
                    });
                }
            }
            return list;
        }

        private void LeaveInternalLocked(string accountId, long now)
        {
            if (!_roomByAccount.TryGetValue(accountId, out string oldRoomId)) return;
            _roomByAccount.Remove(accountId);
            if (!_roomsById.TryGetValue(oldRoomId, out RoomState room)) return;

            room.Members.Remove(accountId);
            room.Tickets.Remove(accountId);
            room.UpdatedAtMs = now;

            if (room.Members.Count == 0)
            {
                _roomsById.Remove(oldRoomId);
                return;
            }

            if (string.Equals(room.OwnerAccountId, accountId, StringComparison.Ordinal))
                room.OwnerAccountId = room.Members[0];
        }

        private void SweepLocked(long now)
        {
            List<string> expired = null;
            foreach (RoomState room in _roomsById.Values)
            {
                bool stale = string.Equals(room.Status, "starting", StringComparison.Ordinal)
                    ? now >= room.ExpiresAtMs
                    : (now - room.UpdatedAtMs >= IdleRoomTtlMs);
                if (!stale) continue;
                expired ??= new List<string>();
                expired.Add(room.RoomId);
            }

            if (expired == null) return;
            for (int i = 0; i < expired.Count; i++)
            {
                if (!_roomsById.TryGetValue(expired[i], out RoomState room)) continue;
                for (int j = 0; j < room.Members.Count; j++)
                {
                    if (_roomByAccount.TryGetValue(room.Members[j], out string cur)
                        && string.Equals(cur, room.RoomId, StringComparison.Ordinal))
                    {
                        _roomByAccount.Remove(room.Members[j]);
                    }
                }
                _roomsById.Remove(room.RoomId);
            }
        }

        private string AllocateRoomIdLocked()
        {
            Span<byte> bytes = stackalloc byte[6];
            char[] chars = new char[6];
            for (int attempt = 0; attempt < 16; attempt++)
            {
                RandomNumberGenerator.Fill(bytes);
                for (int i = 0; i < chars.Length; i++)
                    chars[i] = CodeAlphabet[bytes[i] % CodeAlphabet.Length];
                string candidate = "CR-" + new string(chars);
                if (!_roomsById.ContainsKey(candidate)) return candidate;
            }
            return "CR-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
        }

        private static CustomRoomView ProjectViewLocked(RoomState room, string viewerAccountId)
        {
            var seats = new List<CustomRoomSeatInfo>(room.Members.Count);
            for (int i = 0; i < room.Members.Count; i++)
            {
                string id = room.Members[i];
                seats.Add(new CustomRoomSeatInfo
                {
                    AccountId = id,
                    IsOwner = string.Equals(id, room.OwnerAccountId, StringComparison.Ordinal),
                });
            }

            room.Tickets.TryGetValue(viewerAccountId, out JoinTicketInfo ticket);
            return new CustomRoomView
            {
                RoomId = room.RoomId,
                OwnerAccountId = room.OwnerAccountId,
                MapId = room.MapId,
                ExpectedPlayers = room.ExpectedPlayers,
                ModeId = room.ModeId,
                Status = room.Status,
                Seats = seats,
                JoinTicket = string.Equals(room.Status, "starting", StringComparison.Ordinal) ? ticket : null,
            };
        }

        private static CustomRoomView NoneView() => new CustomRoomView
        {
            RoomId = string.Empty,
            OwnerAccountId = string.Empty,
            Status = "none",
            Seats = new List<CustomRoomSeatInfo>(0),
        };

        private static JoinTicketInfo ToTicketInfo(JoinTicketIssueUseCase.Result.Accepted a) => new JoinTicketInfo
        {
            InstanceId = a.InstanceId,
            Address = a.Address,
            RoomId = a.RoomId,
            Ticket = a.Ticket,
            ExpiresAtMs = a.ExpiresAtMs,
        };
    }
}
