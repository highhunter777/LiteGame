using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteProtocol.MetaWire.Match;

namespace LiteGame.Business.Lobby.Records.Logic
{
    public static class RecordsModule
    {
        public static IRecordsQuery CreateQuery(IMetaConfigFacts facts, ILobbyAccountSession account)
            => new RecordsQueryService(facts, account);
    }

    internal sealed class RecordsQueryService : IRecordsQuery
    {
        private const int RecordsLimit = 20;

        private readonly IMetaConfigFacts _facts;
        private readonly ILobbyAccountSession _account;

        public RecordsQueryService(IMetaConfigFacts facts, ILobbyAccountSession account)
        {
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _account = account ?? throw new ArgumentNullException(nameof(account));
        }

        public async UniTask<MetaResult<IReadOnlyList<MetaRecordRow>>> ListRecordsAsync(
            CancellationToken ct = default)
        {
            if (!_facts.IsConfigured)
                return MetaResult<IReadOnlyList<MetaRecordRow>>.Fail("entry.not-configured");
            if (!_account.IsLoggedIn)
                return MetaResult<IReadOnlyList<MetaRecordRow>>.Fail("entry.not-logged-in");

            MetaCall<IReadOnlyList<MatchRecordInfo>> call = await _account.ListRecordsAsync(RecordsLimit, ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok)
                return MetaResult<IReadOnlyList<MetaRecordRow>>.Fail(MetaFailure.GetReason(call.Failure));

            var rows = new MetaRecordRow[call.Value?.Count ?? 0];
            for (int i = 0; i < rows.Length; i++)
            {
                MatchRecordInfo record = call.Value[i];
                rows[i] = new MetaRecordRow(record.MatchId, record.Kills, record.Deaths,
                    ((global::LiteSim.Match.MatchEndReason)record.GameplayEndReason).ToString(),
                    FormatTime(record.FinishedAtMs));
            }
            return MetaResult<IReadOnlyList<MetaRecordRow>>.Success(Array.AsReadOnly(rows));
        }

        private static string FormatTime(long finishedAtMs)
            => finishedAtMs <= 0
                ? string.Empty
                : DateTimeOffset.FromUnixTimeMilliseconds(finishedAtMs).ToLocalTime()
                    .ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
