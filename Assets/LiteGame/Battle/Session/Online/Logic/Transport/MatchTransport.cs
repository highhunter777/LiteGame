using LiteNet.Transport;
using LiteSim;
using LiteSim.Match;


namespace LiteGame.Battle.Session.Online.Logic.Transport
{
    /// <summary>
    /// 进房传输装配结果（路线图 §4.4）：传输 + 本局规则持有件。
    /// 规则实例属于客户端会话，权威规则由 RoomServer 同步。
    /// </summary>
    public readonly struct MatchTransport
    {
        /// <summary>本局客户端传输。</summary>
        public readonly IClientTransport Transport;

        /// <summary>本局规则持有件（常规房 = null：无测试规则）。</summary>
        public readonly MatchTestRules Rules;

        public MatchTransport(IClientTransport transport, MatchTestRules rules)
        {
            Transport = transport;
            Rules = rules;
        }
    }
}
