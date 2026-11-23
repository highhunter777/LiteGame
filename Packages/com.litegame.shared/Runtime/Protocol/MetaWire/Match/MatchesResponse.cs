using System.Collections.Generic;

namespace LiteProtocol.MetaWire.Match
{
    /// <summary>战绩响应：<c>{ matches: [ ... ] }</c>。</summary>
    public sealed class MatchesResponse
    {
        public List<MatchRecordInfo> Matches { get; set; }
    }
}
