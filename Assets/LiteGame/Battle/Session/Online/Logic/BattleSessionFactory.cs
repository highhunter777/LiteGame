using LiteGame.Battle.Session.Online.Logic.Network;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Identity;
using System;
using LiteFramework;
using LiteFramework.Services.Identity;

using LiteFramework.Core.Event;
using LiteFramework.Adapters.Unity;


namespace LiteGame.Battle.Session.Online.Logic
{

    /// <summary>
    /// Match 域的所有权载体（显式持有 BattleContext 与局内事件总线，随域释放）。
    /// </summary>
    public sealed class BattleSessionHost : IDisposable
    {
        public BattleContext Context { get; }
        /// <summary>本局事件总线（Match Scope 独占；随域释放，清空局内订阅）。</summary>
        public IEventBus Events { get; }
        private bool _disposed;

        public BattleSessionHost(BattleContext context, IEventBus events)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
            Events = events ?? throw new ArgumentNullException(nameof(events));
        }

        /// <summary>幂等释放：Context 先、Events 后；Context 失败仍释放 Events，并保留首个异常。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                Context.Dispose();
            }
            catch (Exception failure)
            {
                try { Events.Dispose(); }
                catch (Exception cleanupFailure) { failure.Data[nameof(Events)] = cleanupFailure; }
                throw;
            }
            Events.Dispose();
        }
    }

    /// <summary>默认 Match 域工厂（输入服务为根域常驻——跨对局复用，随域声明进工厂依赖）。
    /// 对局材料只经 <see cref="IMatchRuntime"/> 端口取：资源域（<see cref="IMatchRuntime.Scope"/>）、
    /// 客户端端口（<see cref="IMatchRuntime.Client"/>）、本局规则与地图委托——不认会话/地图域实现件。</summary>
    public sealed class BattleSessionFactory : IBattleSessionFactory
    {
        private readonly BattleLogContext _battleLogContext;
        private readonly InputService _input;
        private readonly Func<uint> _gameplayDigestBase;
        private readonly ClientIdentity _diagnostics;

        /// <param name="gameplayDigestBase">本地装载产物的玩法数据身份基摘要提供者
        /// （装配点绑定 `ConfigService.GameplayDigestBase`——**惰性读**:本工厂在 Preload 之前构造，
        /// 首次取值发生在 Create（进房，恒在装载之后）；经 BattleContext 校验 `StartGame.ConfigHash`，
        /// 见该类批 E 校验点）。</param>
        public BattleSessionFactory(InputService input, Func<uint> gameplayDigestBase,
            ClientIdentity diagnostics, BattleLogContext battleLogContext)
        {
            _battleLogContext = battleLogContext ?? throw new ArgumentNullException(nameof(battleLogContext));
            _input = input;
            _gameplayDigestBase = gameplayDigestBase ?? throw new ArgumentNullException(nameof(gameplayDigestBase));
            _diagnostics = diagnostics;
        }

        public BattleSessionHost Create(IMatchRuntime account, global::LiteSim.Match.MatchTestRules rules = null)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            EventBus matchEvents = null;
            BattleContext context = null;
            try
            {
                matchEvents = new EventBus();
                IBattleClient battle = account.Client;
                // 多图批：本局判定图行键取 **JoinAck 权威事实**（0 = 未标注 → 首图口径，
                // 单源裁决经 IMatchRuntime.ResolveMapId）——与 Match 加载的地图场景同一行键（视觉=判定同图）。
                int mapId = account.ResolveMapId(battle.MapId);
                uint digestBase = _gameplayDigestBase();
                context = new BattleContext(battle, account.Scope, _battleLogContext, _input,
                    account.Maps(mapId),      // 判定图经端口委托取（Battle 不认 Map 域类型）
                    gameplayDigestBase: digestBase,
                    rules: rules,             // 每局规则随会话显式注入（无静态"当前局"）
                    events: matchEvents,      // 局内事件总线随 Match Scope 释放
                    matchIdentity: new GameplayMatchIdentity(digestBase),
                    diagnosticsIdentity: _diagnostics);
                return new BattleSessionHost(context, matchEvents);
            }
            catch (Exception failure)
            {
                try { context?.Dispose(); }
                catch (Exception cleanupFailure) { failure.Data[nameof(BattleContext)] = cleanupFailure; }
                try { matchEvents?.Dispose(); }
                catch (Exception cleanupFailure) { failure.Data[nameof(EventBus)] = cleanupFailure; }
                throw;
            }
        }
    }

    /// <summary>默认对局运行工厂：持有 BattleSessionFactory 与可选规则/诊断观察钩子。</summary>
    public sealed class BattleRunFactory : IBattleRunFactory
    {
        private readonly IBattleSessionFactory _matchSessions;
        private readonly Action<LiteSim.Match.MatchTestRules> _onMatchRulesAttached;
        private readonly Action<LiteSim.Match.MatchTestRules> _onMatchRulesDetached;
        private readonly IBattleDevDiagnostics _diagnostics;

        public BattleRunFactory(IBattleSessionFactory matchSessions,
            Action<LiteSim.Match.MatchTestRules> onMatchRulesAttached = null,
            Action<LiteSim.Match.MatchTestRules> onMatchRulesDetached = null,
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
            BattleSessionHost match = null;
            try
            {
                match = _matchSessions.Create(account, account.Rules);
                return new BattleSession(match, _onMatchRulesAttached, _onMatchRulesDetached, _diagnostics);
            }
            catch (Exception failure)
            {
                try { match?.Dispose(); }
                catch (Exception cleanupFailure) { failure.Data[nameof(BattleSessionHost)] = cleanupFailure; }
                throw;
            }
        }
    }
}
