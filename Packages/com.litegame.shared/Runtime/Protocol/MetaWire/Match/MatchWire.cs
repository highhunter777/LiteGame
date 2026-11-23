using System.Collections.Generic;

namespace LiteProtocol.MetaWire.Match
{
    /// <summary>单局战绩行（结束原因值域与服务端枚举同源编号）。</summary>
    public sealed class MatchRecordInfo
    {
        public string MatchId { get; set; }
        public int Kills { get; set; }
        public int Deaths { get; set; }
        public int EndReason { get; set; }
        public int GameplayEndReason { get; set; }
        public long FinishedAtMs { get; set; }
    }

    /// <summary>战绩响应：<c>{ matches: [ ... ] }</c>。</summary>
    public sealed class MatchesResponse
    {
        public List<MatchRecordInfo> Matches { get; set; }
    }

    /// <summary>单玩家的结算增量项 + 结果事实（非 sealed 理由同上）。</summary>
    public class PlayerResultEntry
    {
        public string PlayerId { get; set; }
        public string AccountId { get; set; }
        public int Kills { get; set; }
        public int Deaths { get; set; }

        /// <summary>奖励增量（-1,000,000..1,000,000；首版允许负值承载惩罚语义）。</summary>
        public long Delta { get; set; }

        /// <summary>修订号模式（缺省 -1 = 追加模式；≥0 = CAS 期望，不符即 conflict）。</summary>
        public long ExpectedRevision { get; set; } = -1L;

        /// <summary>幂等键（可空 = 服务端按 <c>match:{matchId}:{playerId}</c> 确定性派生）。</summary>
        public string OperationId { get; set; }
    }

    /// <summary>
    /// 对局结算提交（RoomServer → Meta）：一条提交同时承载 逐玩家受验证的奖励增量（账本面）与对局结果事实（归档面）。
    /// </summary>
    public class MatchResultSubmission
    {
        public string RequestId { get; set; }
        public string MatchId { get; set; }
        public long Seed { get; set; }
        public int FinalFrame { get; set; }
        public int EndReason { get; set; }
        public int GameplayEndReason { get; set; }
        public long WinnerEntityId { get; set; }

        /// <summary>逐玩家结算项（1..64 条；同一 playerId 在同一提交内只允许出现一次）。</summary>
        public List<PlayerResultEntry> Players { get; set; }
    }
}
