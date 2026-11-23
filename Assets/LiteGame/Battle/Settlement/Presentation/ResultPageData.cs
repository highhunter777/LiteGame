using LiteGame.Battle.Settlement.Logic.Contracts;
using System;
using System.Collections.Generic;
using LiteGame.HotFramework.UI.Runtime;
using LiteProtocol.Proto;

namespace LiteGame.Battle.Settlement.Presentation
{
    /// <summary>
    /// 结算页数据（强类型）：排行行 ＋ 本机摘要。本机行按 localPlayerId 从同一份行表定位，页面不重算。
    /// </summary>
    public sealed class ResultPageData : IUIData
    {
        /// <summary>排行行（名次/玩家/击杀/阵亡；序＝名次序）。</summary>
        public readonly struct Row
        {
            public readonly int PlayerId;
            public readonly int Rank;
            public readonly string Name;
            public readonly int Kills;
            public readonly int Deaths;

            public Row(int playerId, int rank, string name, int kills, int deaths)
            {
                PlayerId = playerId;
                Rank = rank;
                Name = name ?? string.Empty;
                Kills = kills;
                Deaths = deaths;
            }
        }

        /// <summary>本局是否有本机行（无 = 页面隐藏本机摘要）。</summary>
        public readonly bool HasResult;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly int Rank;
        /// <summary>结束原因枚举名（页面按值域拼文案键）。</summary>
        public readonly string Reason;
        public readonly IReadOnlyList<Row> Rows;

        public static ResultPageData FromMatchEnd(ISettlementSummary settlement, MatchEnded result, int localPlayerId)
        {
            IReadOnlyList<MatchSettlementRow> rows = settlement.Build(result.Players);
            var rankRows = new List<Row>(rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                rankRows.Add(new Row(
                    rows[i].PlayerId, rows[i].Rank, rows[i].Name, rows[i].Kills, rows[i].Deaths));
            }
            return new ResultPageData(rankRows, localPlayerId,
                ((global::LiteSim.Match.MatchEndReason)result.GameplayEndReason).ToString());
        }

        public ResultPageData(IReadOnlyList<Row> rows, int localPlayerId, string reason)
        {
            Rows = rows ?? Array.Empty<Row>();
            Reason = reason ?? string.Empty;
            for (int i = 0; i < Rows.Count; i++)
            {
                if (Rows[i].PlayerId != localPlayerId) continue;
                HasResult = true;
                Kills = Rows[i].Kills;
                Deaths = Rows[i].Deaths;
                Rank = Rows[i].Rank;
                break;
            }
        }
    }
}
