using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.Business.Account.Login.Logic.Contracts;

namespace LiteGame.Business.Lobby.Records.Logic.Contracts
{
    public interface IRecordsQuery
    {
        UniTask<MetaResult<IReadOnlyList<MetaRecordRow>>> ListRecordsAsync(CancellationToken ct = default);
    }

    /// <summary>战绩行（最近 N 局；时间已按本地时区格式化）。</summary>
    public sealed class MetaRecordRow
    {
        public readonly string MatchId;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly string Reason;
        public readonly string TimeText;

        public MetaRecordRow(string matchId, int kills, int deaths, string reason, string timeText)
        {
            MatchId = matchId ?? string.Empty;
            Kills = kills;
            Deaths = deaths;
            Reason = reason ?? string.Empty;
            TimeText = timeText ?? string.Empty;
        }
    }
}
