using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using System;


namespace LiteGame.Battle.Session.Online.Logic
{
    /// <summary>默认对局运行工厂：Battle 域持有 Match 域工厂与开发会话端口，流程只拿端口。</summary>
    public sealed class BattleRunFactory : IBattleRunFactory
    {
        private readonly IBattleDomainFactory _matchSessions;
        private readonly IDevSession _dev;
        private readonly IBattleDevDiagnostics _diagnostics;

        public BattleRunFactory(IBattleDomainFactory matchSessions, IDevSession dev = null,
            IBattleDevDiagnostics diagnostics = null)
        {
            _matchSessions = matchSessions ?? throw new ArgumentNullException(nameof(matchSessions));
            _dev = dev;
            _diagnostics = diagnostics;
        }

        public IBattleRun Create(IMatchRuntime account)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            BattleDomain match = null;
            try
            {
                match = _matchSessions.Create(account, account.Rules);
                return new BattleSession(match, _dev, _diagnostics);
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
