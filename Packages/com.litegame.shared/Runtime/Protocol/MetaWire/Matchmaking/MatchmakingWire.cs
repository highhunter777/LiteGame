using LiteProtocol.MetaWire.Join;
using System.Collections.Generic;

namespace LiteProtocol.MetaWire.Matchmaking
{
    /// <summary>创建匹配小队请求：<c>{ requestId, modeId }</c>。</summary>
    public sealed class CreatePartyRequest
    {
        public string RequestId { get; set; }
        public int ModeId { get; set; }
    }

    /// <summary>按小队码加入请求：<c>{ requestId, partyCode }</c>。</summary>
    public sealed class JoinPartyRequest
    {
        public string RequestId { get; set; }
        public string PartyCode { get; set; }
    }

    /// <summary>离开小队请求：<c>{ requestId }</c>。</summary>
    public sealed class LeavePartyRequest
    {
        public string RequestId { get; set; }
    }

    /// <summary>匹配小队快照。</summary>
    public sealed class PartyInfo
    {
        public string PartyId { get; set; }
        public string PartyCode { get; set; }
        public string LeaderAccountId { get; set; }
        public int ModeId { get; set; }
        public int MaxPartySize { get; set; }
        public List<string> MemberAccountIds { get; set; }
        public bool InQueue { get; set; }
        public string TicketId { get; set; }
    }

    /// <summary>入队匹配请求：<c>{ requestId, modeId, buildHash, partyId }</c>。partyId 空 = 单人/快速匹配。</summary>
    public sealed class MatchEnqueueRequest
    {
        public string RequestId { get; set; }
        public int ModeId { get; set; }
        public string BuildHash { get; set; }
        public string PartyId { get; set; }
    }

    /// <summary>取消匹配请求：<c>{ requestId, ticketId }</c>。</summary>
    public sealed class MatchCancelRequest
    {
        public string RequestId { get; set; }
        public string TicketId { get; set; }
    }

    /// <summary>匹配状态快照（轮询与入队响应共用）。</summary>
    public sealed class MatchTicketStatus
    {
        /// <summary>状态值：<c>none</c> / <c>queued</c> / <c>matched</c> / <c>cancelled</c>。</summary>
        public string Status { get; set; }
        public string TicketId { get; set; }
        public int ModeId { get; set; }
        public int MemberCount { get; set; }
        public int TargetPlayers { get; set; }
        public JoinTicketInfo JoinTicket { get; set; }
    }
}
