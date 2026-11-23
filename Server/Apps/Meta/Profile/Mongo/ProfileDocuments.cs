using System;
using MongoDB.Bson.Serialization.Attributes;

namespace Server.Apps.Meta.Profile.Mongo
{
    /// <summary>结算账目文档。幂等两维度：_id（operationId）＋业务键复合唯一索引。</summary>
    [BsonIgnoreExtraElements]
    public sealed class LedgerDoc
    {
        [BsonId]
        public string OperationId;

        public string PlayerId;
        public string MatchId;
        public string SettlementType;
        public long AppliedRevision;
        public long BalanceAfter;
    }

    /// <summary>玩家修订号/余额文档（revision CAS 的目标；_id = playerId）。</summary>
    [BsonIgnoreExtraElements]
    public sealed class ProfileRevisionDoc
    {
        [BsonId]
        public string PlayerId;

        public long Revision;
        public long Balance;
    }

    /// <summary>
    /// 对局结果归档文档（一局一条；<c>_id</c> = matchId 即幂等裁判）。
    /// <c>FinishedUtc</c> 由存储适配器赋值（服务端时钟），调用方不播种。
    /// </summary>
    [BsonIgnoreExtraElements]
    public sealed class MatchResultDoc
    {
        [BsonId]
        public string MatchId;

        public long Seed;
        public int FinalFrame;
        public int EndReason;
        public int GameplayEndReason;
        public long WinnerEntityId;

        /// <summary>首次落库时刻（UTC——§5.2"时间字段一律 UTC"）。</summary>
        public DateTime FinishedUtc;

        public MatchResultPlayerDoc[] Players;
    }

    /// <summary>归档文档的单玩家条目（账号映射随提交载荷——裁决点①）。</summary>
    [BsonIgnoreExtraElements]
    public sealed class MatchResultPlayerDoc
    {
        public string PlayerId;
        public string AccountId;
        public int Kills;
        public int Deaths;
    }
}
