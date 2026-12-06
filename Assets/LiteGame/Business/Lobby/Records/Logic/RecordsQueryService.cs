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
        public static IRecordsQuery CreateQuery(ILobbyAccountSession account)
            => new RecordsQueryService(account);
    }

    internal sealed class RecordsQueryService : IRecordsQuery
    {
        private const int RecordsLimit = 20;

        private readonly ILobbyAccountSession _account;

        public RecordsQueryService(ILobbyAccountSession account)
        {
            _account = account ?? throw new ArgumentNullException(nameof(account));
        }

        public async UniTask<MetaCall<IReadOnlyList<MetaRecordRow>>> ListRecordsAsync(
            CancellationToken ct = default)
        {
            if (!_account.IsConfigured)
                return MetaCall<IReadOnlyList<MetaRecordRow>>.Fail("entry.not-configured");
            if (!_account.IsLoggedIn)
                return MetaCall<IReadOnlyList<MetaRecordRow>>.Fail("entry.not-logged-in");

            MetaCall<IReadOnlyList<MatchRecordInfo>> call = await _account.ListRecordsAsync(RecordsLimit, ct);
            ct.ThrowIfCancellationRequested();
            if (!call.Ok)
                return MetaCall<IReadOnlyList<MetaRecordRow>>.Failed(call.Failure);

            var rows = new MetaRecordRow[call.Value?.Count ?? 0];
            for (int i = 0; i < rows.Length; i++)
            {
                MatchRecordInfo record = call.Value[i];
                rows[i] = new MetaRecordRow(record.MatchId, record.Kills, record.Deaths,
                    ((global::LiteSim.Match.MatchEndReason)record.GameplayEndReason).ToString(),
                    FormatTime(record.FinishedAtMs));
            }
            return MetaCall<IReadOnlyList<MetaRecordRow>>.OkResult(Array.AsReadOnly(rows));
        }

        private static string FormatTime(long finishedAtMs)
            => finishedAtMs <= 0
                ? string.Empty
                : DateTimeOffset.FromUnixTimeMilliseconds(finishedAtMs).ToLocalTime()
                    .ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
