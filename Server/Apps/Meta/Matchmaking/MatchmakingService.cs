using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Matchmaking;
using LiteSim.Match;
using Server.Apps.Meta.Lobby;
using Server.Features.Contracts.Lobby;
using Server.Features.Contracts.Matchmaking;
using Server.Features.Contracts.Validation;

namespace Server.Apps.Meta.Matchmaking
{
    /// <summary>
    /// Meta 匹配小队与匹配队列服务（支持单人快速匹配与好友/小队码整队匹配，成局复用 Lobby 建房与签票链路）。
    /// </summary>
    public sealed class MatchmakingService
    {
        public const int MaxParties = 1024;
        public const int MaxQueuedTickets = 2048;
        public const long MatchedRetentionMs = 120_000;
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
            public static OpResult<T> Fail(int statusCode, string errorCode, string messageKey) =>
                new OpResult<T>(false, default, statusCode, errorCode, messageKey);
        }

        private sealed class PartyState
        {
            public string PartyId;
            public string PartyCode;
            public string LeaderAccountId;
            public GameModeId ModeId;
            public int MaxPartySize;
            public readonly List<string> Members = new List<string>(4);
            public string ActiveTicketId;
        }

        private sealed class QueuedTicket
        {
            public string TicketId;
            public string PartyId;
            public string LeaderAccountId;
            public GameModeId ModeId;
            public string BuildHash;
            public string RequestId;
            public readonly List<string> MemberIds = new List<string>(4);
            public long EnqueuedAtMs;
        }

        private sealed class MatchedRecord
        {
            public string TicketId;
            public GameModeId ModeId;
            public int MemberCount;
            public int TargetPlayers;
            public JoinTicketInfo JoinTicket;
            public long ExpiresAtMs;
        }

        private readonly ILobbyRequests _lobby;
        private readonly Func<long> _nowMs;
        private readonly int _targetPlayersOverride;
        private readonly object _gate = new object();

        private readonly Dictionary<string, PartyState> _partiesById = new Dictionary<string, PartyState>(StringComparer.Ordinal);
        private readonly Dictionary<string, PartyState> _partiesByCode = new Dictionary<string, PartyState>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _partyByAccount = new Dictionary<string, string>(StringComparer.Ordinal);

        private readonly List<QueuedTicket> _queue = new List<QueuedTicket>();
        private readonly Dictionary<string, QueuedTicket> _activeTicketByAccount = new Dictionary<string, QueuedTicket>(StringComparer.Ordinal);
        private readonly Dictionary<string, MatchedRecord> _matchedByAccount = new Dictionary<string, MatchedRecord>(StringComparer.Ordinal);
        private int _mapSelectionCursor;

        internal MatchmakingService(ILobbyRequests lobby, Func<long> nowMs, int targetPlayersOverride = 0)
        {
            _lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
            _nowMs = nowMs ?? throw new ArgumentNullException(nameof(nowMs));
            _targetPlayersOverride = targetPlayersOverride;
        }

        public OpResult<PartyInfo> CreateParty(string accountId, int rawModeId)
        {
            if (!FieldValidation.IsValid(accountId, FieldLimits.ShortIdBytes))
                return Invalid<PartyInfo>();
            if (!GameModeCatalog.TryResolveOnlineOrDefault(rawModeId, out GameModeDef mode) || !mode.AllowsMatchmaking)
                return Invalid<PartyInfo>();

            lock (_gate)
            {
                SweepMatchedLocked(_nowMs());
                if (_activeTicketByAccount.ContainsKey(accountId))
                    return OpResult<PartyInfo>.Fail(409, MatchmakingErrorCodes.AlreadyInQueue, MatchmakingErrorCodes.MessageKeyAlreadyInQueue);

                LeavePartyLocked(accountId);
                if (_partiesById.Count >= MaxParties)
                    return OpResult<PartyInfo>.Fail(503, MatchmakingErrorCodes.QueueFull, MatchmakingErrorCodes.MessageKeyUnavailable);

                string partyId = "P-" + RandomCode(8);
                string code = NewUniquePartyCodeLocked();
                var party = new PartyState
                {
                    PartyId = partyId,
                    PartyCode = code,
                    LeaderAccountId = accountId,
                    ModeId = mode.Id,
                    MaxPartySize = mode.MaxPartySize,
                };
                party.Members.Add(accountId);

                _partiesById[partyId] = party;
                _partiesByCode[code] = party;
                _partyByAccount[accountId] = partyId;
                return OpResult<PartyInfo>.Success(ToPartyInfo(party));
            }
        }

        public OpResult<PartyInfo> JoinParty(string accountId, string partyCode)
        {
            if (!FieldValidation.IsValid(accountId, FieldLimits.ShortIdBytes) || string.IsNullOrWhiteSpace(partyCode))
                return Invalid<PartyInfo>();

            string normalized = partyCode.Trim().ToUpperInvariant();
            lock (_gate)
            {
                SweepMatchedLocked(_nowMs());
                if (_activeTicketByAccount.ContainsKey(accountId))
                    return OpResult<PartyInfo>.Fail(409, MatchmakingErrorCodes.AlreadyInQueue, MatchmakingErrorCodes.MessageKeyAlreadyInQueue);

                if (!_partiesByCode.TryGetValue(normalized, out PartyState party))
                    return OpResult<PartyInfo>.Fail(404, MatchmakingErrorCodes.NotFound, MatchmakingErrorCodes.MessageKeyNotFound);

                if (party.Members.Contains(accountId))
                    return OpResult<PartyInfo>.Success(ToPartyInfo(party));

                if (!string.IsNullOrEmpty(party.ActiveTicketId))
                    return OpResult<PartyInfo>.Fail(409, MatchmakingErrorCodes.AlreadyInQueue, MatchmakingErrorCodes.MessageKeyAlreadyInQueue);

                if (party.Members.Count >= party.MaxPartySize)
                    return OpResult<PartyInfo>.Fail(409, MatchmakingErrorCodes.PartyFull, MatchmakingErrorCodes.MessageKeyPartyFull);

                LeavePartyLocked(accountId);
                party.Members.Add(accountId);
                _partyByAccount[accountId] = party.PartyId;
                return OpResult<PartyInfo>.Success(ToPartyInfo(party));
            }
        }

        public OpResult<PartyInfo> LeaveParty(string accountId)
        {
            if (!FieldValidation.IsValid(accountId, FieldLimits.ShortIdBytes))
                return Invalid<PartyInfo>();

            lock (_gate)
            {
                LeavePartyLocked(accountId);
                return OpResult<PartyInfo>.Success(null);
            }
        }

        public OpResult<PartyInfo> GetParty(string accountId)
        {
            if (!FieldValidation.IsValid(accountId, FieldLimits.ShortIdBytes))
                return Invalid<PartyInfo>();

            lock (_gate)
            {
                if (!_partyByAccount.TryGetValue(accountId, out string partyId)
                    || !_partiesById.TryGetValue(partyId, out PartyState party))
                    return OpResult<PartyInfo>.Success(null);
                return OpResult<PartyInfo>.Success(ToPartyInfo(party));
            }
        }

        public async Task<OpResult<MatchTicketStatus>> EnqueueAsync(string accountId, MatchEnqueueRequest req, CancellationToken ct)
        {
            if (!FieldValidation.IsValid(accountId, FieldLimits.ShortIdBytes)
                || req == null
                || !FieldValidation.IsValid(req.RequestId, FieldLimits.ShortIdBytes))
                return Invalid<MatchTicketStatus>();

            if (!string.IsNullOrEmpty(req.BuildHash) && !FieldValidation.IsValid(req.BuildHash, FieldLimits.BusinessKeyBytes))
                return Invalid<MatchTicketStatus>();

            if (!GameModeCatalog.TryResolveOnlineOrDefault(req.ModeId, out GameModeDef mode) || !mode.AllowsMatchmaking)
                return Invalid<MatchTicketStatus>();

            int targetPlayers = ResolveTargetPlayers(mode);
            QueuedTicket created;
            lock (_gate)
            {
                long now = _nowMs();
                SweepMatchedLocked(now);

                if (_queue.Count >= MaxQueuedTickets)
                    return OpResult<MatchTicketStatus>.Fail(503, MatchmakingErrorCodes.QueueFull, MatchmakingErrorCodes.MessageKeyUnavailable);

                var members = new List<string>(mode.MaxPartySize);
                PartyState party = null;
                if (!string.IsNullOrWhiteSpace(req.PartyId))
                {
                    if (!_partiesById.TryGetValue(req.PartyId, out party))
                        return OpResult<MatchTicketStatus>.Fail(404, MatchmakingErrorCodes.NotFound, MatchmakingErrorCodes.MessageKeyNotFound);
                    if (!string.Equals(party.LeaderAccountId, accountId, StringComparison.Ordinal))
                        return OpResult<MatchTicketStatus>.Fail(403, MatchmakingErrorCodes.NotLeader, MatchmakingErrorCodes.MessageKeyNotLeader);
                    if (party.Members.Count > mode.MaxPartySize)
                        return OpResult<MatchTicketStatus>.Fail(409, MatchmakingErrorCodes.PartyFull, MatchmakingErrorCodes.MessageKeyPartyFull);
                    members.AddRange(party.Members);
                }
                else
                {
                    members.Add(accountId);
                }

                for (int i = 0; i < members.Count; i++)
                {
                    if (_activeTicketByAccount.ContainsKey(members[i]))
                        return OpResult<MatchTicketStatus>.Fail(409, MatchmakingErrorCodes.AlreadyInQueue, MatchmakingErrorCodes.MessageKeyAlreadyInQueue);
                }

                created = new QueuedTicket
                {
                    TicketId = "MT-" + RandomCode(8),
                    PartyId = party?.PartyId,
                    LeaderAccountId = accountId,
                    ModeId = mode.Id,
                    BuildHash = req.BuildHash ?? string.Empty,
                    RequestId = req.RequestId,
                    EnqueuedAtMs = now,
                };
                created.MemberIds.AddRange(members);
                _queue.Add(created);
                for (int i = 0; i < members.Count; i++)
                {
                    _activeTicketByAccount[members[i]] = created;
                    _matchedByAccount.Remove(members[i]);
                }
                if (party != null) party.ActiveTicketId = created.TicketId;
            }

            await TryMatchModeAsync(mode, targetPlayers, ct);
            return OpResult<MatchTicketStatus>.Success(PollStatusInternal(accountId, mode, targetPlayers));
        }

        public OpResult<MatchTicketStatus> Cancel(string accountId, string ticketId)
        {
            if (!FieldValidation.IsValid(accountId, FieldLimits.ShortIdBytes))
                return Invalid<MatchTicketStatus>();

            lock (_gate)
            {
                if (!_activeTicketByAccount.TryGetValue(accountId, out QueuedTicket ticket))
                    return OpResult<MatchTicketStatus>.Success(new MatchTicketStatus { Status = "none" });

                if (!string.IsNullOrEmpty(ticketId) && !string.Equals(ticket.TicketId, ticketId, StringComparison.Ordinal))
                    return OpResult<MatchTicketStatus>.Fail(404, MatchmakingErrorCodes.NotFound, MatchmakingErrorCodes.MessageKeyNotFound);

                if (!string.Equals(ticket.LeaderAccountId, accountId, StringComparison.Ordinal))
                    return OpResult<MatchTicketStatus>.Fail(403, MatchmakingErrorCodes.NotLeader, MatchmakingErrorCodes.MessageKeyNotLeader);

                RemoveQueuedTicketLocked(ticket);
                return OpResult<MatchTicketStatus>.Success(new MatchTicketStatus
                {
                    TicketId = ticket.TicketId,
                    Status = "cancelled",
                    ModeId = (int)ticket.ModeId,
                    MemberCount = ticket.MemberIds.Count,
                });
            }
        }

        public OpResult<MatchTicketStatus> PollStatus(string accountId)
        {
            if (!FieldValidation.IsValid(accountId, FieldLimits.ShortIdBytes))
                return Invalid<MatchTicketStatus>();
            return OpResult<MatchTicketStatus>.Success(PollStatusInternal(accountId, null, 0));
        }

        private MatchTicketStatus PollStatusInternal(string accountId, GameModeDef fallbackMode, int fallbackTarget)
        {
            lock (_gate)
            {
                SweepMatchedLocked(_nowMs());
                if (_matchedByAccount.TryGetValue(accountId, out MatchedRecord matched))
                {
                    return new MatchTicketStatus
                    {
                        TicketId = matched.TicketId,
                        Status = "matched",
                        ModeId = (int)matched.ModeId,
                        MemberCount = matched.MemberCount,
                        TargetPlayers = matched.TargetPlayers,
                        JoinTicket = matched.JoinTicket,
                    };
                }

                if (_activeTicketByAccount.TryGetValue(accountId, out QueuedTicket active))
                {
                    int target = fallbackTarget > 0
                        ? fallbackTarget
                        : (GameModeCatalog.TryGet(active.ModeId, out var def) ? ResolveTargetPlayers(def) : 4);
                    return new MatchTicketStatus
                    {
                        TicketId = active.TicketId,
                        Status = "queued",
                        ModeId = (int)active.ModeId,
                        MemberCount = active.MemberIds.Count,
                        TargetPlayers = target,
                    };
                }

                return new MatchTicketStatus
                {
                    Status = "none",
                    ModeId = fallbackMode != null ? (int)fallbackMode.Id : 0,
                    TargetPlayers = fallbackTarget,
                };
            }
        }

        private async Task TryMatchModeAsync(GameModeDef mode, int targetPlayers, CancellationToken ct)
        {
            List<QueuedTicket> batch = null;
            int selectedMapId;
            lock (_gate)
            {
                var candidates = new List<QueuedTicket>();
                int total = 0;
                for (int i = 0; i < _queue.Count; i++)
                {
                    QueuedTicket t = _queue[i];
                    if (t.ModeId != mode.Id) continue;
                    if (total + t.MemberIds.Count > targetPlayers) continue;
                    candidates.Add(t);
                    total += t.MemberIds.Count;
                    if (total == targetPlayers) break;
                }

                if (total < targetPlayers) return;

                batch = candidates;
                for (int i = 0; i < batch.Count; i++)
                    _queue.Remove(batch[i]);

                selectedMapId = mode.AllowedMapIds[_mapSelectionCursor++ % mode.AllowedMapIds.Count];
            }

            // 锁外复用 Lobby 建房 + 同房签票链路，失败时完整回滚回队列
            var issuedTickets = new Dictionary<string, JoinTicketInfo>(StringComparer.Ordinal);
            bool succeeded = false;
            try
            {
                string firstAccount = batch[0].MemberIds[0];
                string buildHash = batch[0].BuildHash;
                var createCmd = new CreateRoomCommand
                {
                    RequestId = batch[0].RequestId,
                    BuildHash = buildHash,
                    MapId = selectedMapId,
                    ModeId = (int)mode.Id,
                    EntryKind = (int)EntryKind.Matchmaking,
                    ExpectedPlayers = targetPlayers,
                };
                JoinTicketIssueUseCase.Result firstRes = await _lobby.CreateAsync(firstAccount, createCmd, ct);
                if (firstRes is JoinTicketIssueUseCase.Result.Accepted firstAccepted)
                {
                    string roomId = firstAccepted.RoomId;
                    issuedTickets[firstAccount] = ToJoinTicketInfo(firstAccepted);

                    bool allOk = true;
                    for (int b = 0; b < batch.Count && allOk; b++)
                    {
                        QueuedTicket t = batch[b];
                        for (int m = 0; m < t.MemberIds.Count; m++)
                        {
                            string acc = t.MemberIds[m];
                            if (issuedTickets.ContainsKey(acc)) continue;

                            var joinCmd = new JoinTicketCommand
                            {
                                RequestId = t.RequestId + "-" + m,
                                RoomId = roomId,
                                BuildHash = t.BuildHash,
                                MapId = selectedMapId,
                                ModeId = (int)mode.Id,
                                EntryKind = (int)EntryKind.Matchmaking,
                                ExpectedPlayers = targetPlayers,
                            };
                            JoinTicketIssueUseCase.Result joinRes = await _lobby.IssueAsync(acc, joinCmd, ct);
                            if (joinRes is JoinTicketIssueUseCase.Result.Accepted accRes)
                            {
                                issuedTickets[acc] = ToJoinTicketInfo(accRes);
                            }
                            else
                            {
                                allOk = false;
                                break;
                            }
                        }
                    }

                    succeeded = allOk;
                }
            }
            catch
            {
                succeeded = false;
            }

            lock (_gate)
            {
                if (!succeeded)
                {
                    // 回滚：按原顺序插回队首，不丢票
                    for (int i = batch.Count - 1; i >= 0; i--)
                        _queue.Insert(0, batch[i]);
                    return;
                }

                long expiresAt = _nowMs() + MatchedRetentionMs;
                for (int b = 0; b < batch.Count; b++)
                {
                    QueuedTicket t = batch[b];
                    if (!string.IsNullOrEmpty(t.PartyId) && _partiesById.TryGetValue(t.PartyId, out PartyState party)
                        && string.Equals(party.ActiveTicketId, t.TicketId, StringComparison.Ordinal))
                    {
                        party.ActiveTicketId = null;
                    }

                    for (int m = 0; m < t.MemberIds.Count; m++)
                    {
                        string acc = t.MemberIds[m];
                        _activeTicketByAccount.Remove(acc);
                        _matchedByAccount[acc] = new MatchedRecord
                        {
                            TicketId = t.TicketId,
                            ModeId = t.ModeId,
                            MemberCount = t.MemberIds.Count,
                            TargetPlayers = targetPlayers,
                            JoinTicket = issuedTickets[acc],
                            ExpiresAtMs = expiresAt,
                        };
                    }
                }
            }
        }

        private void LeavePartyLocked(string accountId)
        {
            if (!_partyByAccount.TryGetValue(accountId, out string partyId)) return;
            _partyByAccount.Remove(accountId);
            if (!_partiesById.TryGetValue(partyId, out PartyState party)) return;

            if (!string.IsNullOrEmpty(party.ActiveTicketId))
            {
                for (int i = 0; i < _queue.Count; i++)
                {
                    if (string.Equals(_queue[i].TicketId, party.ActiveTicketId, StringComparison.Ordinal))
                    {
                        RemoveQueuedTicketLocked(_queue[i]);
                        break;
                    }
                }
            }

            party.Members.Remove(accountId);
            if (party.Members.Count == 0)
            {
                _partiesById.Remove(party.PartyId);
                _partiesByCode.Remove(party.PartyCode);
            }
            else if (string.Equals(party.LeaderAccountId, accountId, StringComparison.Ordinal))
            {
                party.LeaderAccountId = party.Members[0];
            }
        }

        private void RemoveQueuedTicketLocked(QueuedTicket ticket)
        {
            _queue.Remove(ticket);
            for (int i = 0; i < ticket.MemberIds.Count; i++)
                _activeTicketByAccount.Remove(ticket.MemberIds[i]);
            if (!string.IsNullOrEmpty(ticket.PartyId) && _partiesById.TryGetValue(ticket.PartyId, out PartyState party)
                && string.Equals(party.ActiveTicketId, ticket.TicketId, StringComparison.Ordinal))
            {
                party.ActiveTicketId = null;
            }
        }

        private void SweepMatchedLocked(long nowMs)
        {
            if (_matchedByAccount.Count == 0) return;
            List<string> expired = null;
            foreach (var kv in _matchedByAccount)
            {
                if (kv.Value.ExpiresAtMs <= nowMs)
                {
                    expired ??= new List<string>();
                    expired.Add(kv.Key);
                }
            }
            if (expired == null) return;
            for (int i = 0; i < expired.Count; i++) _matchedByAccount.Remove(expired[i]);
        }

        private int ResolveTargetPlayers(GameModeDef mode)
            => _targetPlayersOverride > 0 ? _targetPlayersOverride : mode.DefaultExpectedPlayers;

        private string NewUniquePartyCodeLocked()
        {
            for (int i = 0; i < 16; i++)
            {
                string code = RandomCode(6);
                if (!_partiesByCode.ContainsKey(code)) return code;
            }
            return RandomCode(8);
        }

        private static string RandomCode(int len)
        {
            byte[] bytes = RandomNumberGenerator.GetBytes(len);
            char[] chars = new char[len];
            for (int i = 0; i < len; i++)
                chars[i] = CodeAlphabet[bytes[i] % CodeAlphabet.Length];
            return new string(chars);
        }

        private static PartyInfo ToPartyInfo(PartyState p) => new PartyInfo
        {
            PartyId = p.PartyId,
            PartyCode = p.PartyCode,
            LeaderAccountId = p.LeaderAccountId,
            ModeId = (int)p.ModeId,
            MaxPartySize = p.MaxPartySize,
            MemberAccountIds = new List<string>(p.Members),
            InQueue = !string.IsNullOrEmpty(p.ActiveTicketId),
            TicketId = p.ActiveTicketId,
        };

        private static JoinTicketInfo ToJoinTicketInfo(JoinTicketIssueUseCase.Result.Accepted a) => new JoinTicketInfo
        {
            InstanceId = a.InstanceId,
            Address = a.Address,
            RoomId = a.RoomId,
            Ticket = a.Ticket,
            ExpiresAtMs = a.ExpiresAtMs,
        };

        private static OpResult<T> Invalid<T>() =>
            OpResult<T>.Fail(400, MatchmakingErrorCodes.InvalidRequest, MatchmakingErrorCodes.MessageKeyInvalidRequest);
    }
}
