using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteSim.Match;
using System;

namespace LiteGame.Battle.Session.Online.Logic
{
    /// <summary>默认对局运行工厂：Battle 域持有 Match 域工厂与可选规则/诊断观察钩子，流程只拿端口。</summary>
    public sealed class BattleRunFactory : IBattleRunFactory
    {
        private readonly IBattleDomainFactory _matchSessions;
        private readonly Action<MatchTestRules> _onMatchRulesAttached;
        private readonly Action<MatchTestRules> _onMatchRulesDetached;
        private readonly IBattleDevDiagnostics _diagnostics;

        public BattleRunFactory(IBattleDomainFactory matchSessions,
            Action<MatchTestRules> onMatchRulesAttached = null,
            Action<MatchTestRules> onMatchRulesDetached = null,
            IBattleDevDiagnostics diagnostics = null)
        {
            _matchSessions = matchSessions ?? throw new ArgumentNullException(nameof(matchSessions));
            _onMatchRulesAttached = onMatchRulesAttached;
            _onMatchRulesDetached = onMatchRulesDetached;
            _diagnostics = diagnostics;
        }

        public IBattleRun Create(IMatchRuntime account)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            BattleDomain match = null;
            try
            {
                match = _matchSessions.Create(account, account.Rules);
                return new BattleSession(match, _onMatchRulesAttached, _onMatchRulesDetached, _diagnostics);
            }
            catch (Exception failure)
            {
                // 工厂持有构造失败的 Match；释放失败不得覆盖原始失败。
                try { match?.Dispose(); }
                catch (Exception cleanupFailure) { failure.Data[nameof(BattleDomain)] = cleanupFailure; }
                throw;
            }
        }
    }
}
