using System;
using System.Collections.Generic;
using LiteFramework.Core.Clock;
using LiteFramework.Services.Command;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Identity;
using LiteGame.App.Config;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Boot;
using LiteGame.Battle;
using LiteGame.Battle.Combat.Characters.Presentation.RootMotion;
using LiteGame.Battle.Combat.Commands.Logic;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Hud.Presentation.Crosshair;
using LiteGame.Battle.Session.Entry.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Network;
using LiteGame.Battle.Settlement.Logic;
using LiteGame.Battle.Settlement.Logic.Contracts;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.World.Map.Logic;
using LiteGame.Battle.World.Map.Logic.Contracts;
using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteGame.Battle.World.View.Presentation.Catalog;
using LiteGame.HotFramework.Audio;
using LiteGame.HotFramework.Vfx;

namespace LiteGame.App.Domains
{
    /// <summary>
    /// 战斗与对局运行时域：集中持有输入、实体池、VFX、Prefab 租约、战斗工厂与对局会话工厂，
    /// Dispose 按依赖逆序一次性释放全部战斗资源。
    /// </summary>
    internal sealed class BattleDomain : IDisposable
    {
        private readonly RootMotionDigestHolder _rootMotionDigest = new RootMotionDigestHolder();
        private IIntentSource _intentSource;
        private bool _disposed;

        internal BattleDomain(
            ClientScope rootScope,
            Func<ClientScope> accountScopeProvider,
            MetaEntryConfig deploy,
            IContentService content,
            IWorldClock worldClock,
            AudioService audio,
            CommandBus commands,
            IEventBus events,
            ICameraService camera,
            IConfigService config,
            IMapProvider map,
            ClientIdentity identity,
            BattleLogContext logContext,
            IBattleLookPreferences look,
            IIntentSource intentSource,
            IDevAssembly dev)
        {
            if (rootScope == null) throw new ArgumentNullException(nameof(rootScope));
            if (deploy == null) throw new ArgumentNullException(nameof(deploy));
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (worldClock == null) throw new ArgumentNullException(nameof(worldClock));
            if (audio == null) throw new ArgumentNullException(nameof(audio));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            if (logContext == null) throw new ArgumentNullException(nameof(logContext));

            _intentSource = intentSource;
            try
            {
                Input = new InputService();
                Input.SetSource(intentSource);

                PrefabLeases = new PrefabLeaseCache(content);
                Vfx = new VfxService(PrefabLeases.GetAsync, worldClock, new VfxCatalog(), VfxBudget.Default());
                Commands = new BattleCommands(commands);
                ClientFactory = new BattleClientFactory();

                var domains = new BattleSessionFactory(Input, () => config.GameplayDigestBase, identity, logContext);
                Runs = new BattleRunFactory(
                    domains,
                    dev != null ? (Action<LiteSim.Match.MatchTestRules>)dev.AttachMatchRules : null,
                    dev != null ? (Action<LiteSim.Match.MatchTestRules>)dev.DetachMatchRules : null,
                    dev?.BattleDiagnostics);
                Settlement = new SettlementSummary(() => config.Strategy.Rank);
                Views = new BattleViewGroupFactory(new BattleViewDeps
                {
                    Content = content,
                    Input = Input,
                    Camera = camera,
                    Vfx = Vfx,
                    WorldClock = worldClock,
                    Audio = audio,
                    Commands = commands,
                    CrosshairFeel = new CrosshairFeelProfile(() => ReadCrosshairFeel(config.Tables.TbCrosshair)),
                    LaserSightOverride = dev?.LaserSightOverride,
                    DamageNumbersEnabled = dev?.DamageNumbersEnabled,
                    LookPreferences = look,
                    RootMotionDigest = _rootMotionDigest,
                    DevOverlayOf = () => dev?.CreateBattleOverlay(),
                    StrategyOf = () => config.Strategy,
                    WeaponPresentationOf = () => config.WeaponPresentation,
                });

                var transport = new BattleTransportFactory(deploy, config);
                MatchSessions = new MatchSessionFactory(
                    rootScope, transport.Create, identity,
                    ClientFactory, id => map.GetMap(id), BattleScenes.ResolveMapId,
                    accountScopeProvider);
            }
            catch (Exception failure)
            {
                try { Dispose(); }
                catch (Exception cleanupFailure) { failure.Data[nameof(BattleDomain)] = cleanupFailure; }
                throw;
            }
        }

        internal InputService Input { get; private set; }
        internal PrefabLeaseCache PrefabLeases { get; private set; }
        internal VfxService Vfx { get; private set; }
        internal IBattleCommands Commands { get; private set; }
        internal IBattleRunFactory Runs { get; private set; }
        internal IBattleViewGroupFactory Views { get; private set; }
        internal IBattleClientFactory ClientFactory { get; private set; }
        internal ISettlementSummary Settlement { get; private set; }
        internal MatchSessionFactory MatchSessions { get; private set; }
        internal string RootMotionDigest => _rootMotionDigest.Digest;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            VfxService vfx = Vfx;
            PrefabLeaseCache leases = PrefabLeases;
            InputService input = Input;
            IIntentSource intentSource = _intentSource;

            Vfx = null;
            PrefabLeases = null;
            Input = null;
            _intentSource = null;
            Commands = null;
            Runs = null;
            Views = null;
            ClientFactory = null;
            Settlement = null;
            MatchSessions = null;

            List<Exception> failures = null;
            TryRelease(() => vfx?.Shutdown());
            TryRelease(() => leases?.ReleaseAll());
            TryRelease(() =>
            {
                try { (intentSource as IDisposable)?.Dispose(); }
                finally { input?.ResetAll(); }
            });

            if (failures != null) throw new AggregateException("战斗运行时释放失败", failures);

            void TryRelease(Action release)
            {
                try { release(); }
                catch (Exception failure) { (failures ??= new List<Exception>()).Add(failure); }
            }
        }

        private static Dictionary<int, CrosshairFeel> ReadCrosshairFeel(cfg.TbCrosshair table)
        {
            var rows = new Dictionary<int, CrosshairFeel>();
            foreach (cfg.Crosshair row in table.DataList)
                rows[row.Id] = new CrosshairFeel(row.StaticMaxScale, row.BurstGrowth, row.BurstCap, row.Kick);
            return rows;
        }
    }
}
