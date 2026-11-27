using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.RootMotion;
using LiteGame.Battle.Combat.Commands.Logic;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Hud.Presentation.Crosshair;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Network;
using LiteGame.Battle.Settlement.Logic;
using LiteGame.Battle.Settlement.Logic.Contracts;
using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteGame.Battle.World.View.Presentation.Catalog;
using System;
using System.Collections.Generic;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Command;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Identity;
using LiteGame.HotFramework.Audio;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Entity;
using LiteGame.HotFramework.Vfx;
using LiteGame.App.Content.Config;
using LiteGame.App.Startup.Development;
using LiteGame.App.Contracts.BattleLifecycle;

namespace LiteGame.App.Startup
{
    /// <summary>持有跨对局复用的战斗服务与工厂。装配和释放由宿主在主线程调用。</summary>
    internal sealed class BattleServices : IDisposable
    {
        private enum State { New, Building, Built, Disposed }

        private State _state;
        private EntityService _entities;
        private PrefabLeaseCache _prefabLeases;
        private VfxService _vfx;
        private AudioService _audio;
        private IBattleCommands _commands;
        private IBattleRunFactory _runs;
        private IBattleViewGroupFactory _views;
        private IBattleClientFactory _clientFactory;
        private readonly RootMotionDigestHolder _rootMotionDigest = new RootMotionDigestHolder();
        private ISettlementSummary _settlement;

        internal bool IsBuilt => _state == State.Built;

        internal EntityService Entities => RequireBuilt(_entities);
        internal PrefabLeaseCache PrefabLeases => RequireBuilt(_prefabLeases);
        internal VfxService Vfx => RequireBuilt(_vfx);
        internal AudioService Audio => RequireBuilt(_audio);
        internal IBattleCommands Commands => RequireBuilt(_commands);
        internal IBattleRunFactory Runs => RequireBuilt(_runs);
        internal IBattleViewGroupFactory Views => RequireBuilt(_views);
        internal IBattleClientFactory ClientFactory => RequireBuilt(_clientFactory);
        internal string RootMotionDigest => _rootMotionDigest.Digest;
        internal ISettlementSummary Settlement => RequireBuilt(_settlement);

        internal void Build(ClientScope scope, IContentService content, IWorldClock worldClock, IUIClock uiClock,
            CommandBus commands, InputService input, ICameraService camera, IConfigService config,
            DiagnosticIdentity identity, BattleLogContext logContext, IBattleLookPreferences look,
            Func<IBattleDevDiagnostics> diagnostics, Func<IBattleDevOverlay> overlay,
            Func<bool?> laserSightOverride = null, Func<bool> damageNumbersEnabled = null,
            Action<LiteSim.Match.MatchTestRules> onMatchRulesAttached = null,
            Action<LiteSim.Match.MatchTestRules> onMatchRulesDetached = null)
        {
            ThrowIfDisposed();
            if (_state != State.New) throw new InvalidOperationException("战斗服务已开始装配");
            if (scope == null) throw new ArgumentNullException(nameof(scope));
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (worldClock == null) throw new ArgumentNullException(nameof(worldClock));
            if (uiClock == null) throw new ArgumentNullException(nameof(uiClock));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (logContext == null) throw new ArgumentNullException(nameof(logContext));

            _state = State.Building;
            try
            {
                _prefabLeases = new PrefabLeaseCache(content);
                _audio = new AudioService();
                ThrowIfDisposed();
                _audio.BindClocks(worldClock, uiClock);
                _entities = new EntityService(_prefabLeases.GetAsync) { HostScope = scope };
                ThrowIfDisposed();
                _vfx = new VfxService(_prefabLeases.GetAsync, worldClock, new VfxCatalog(), VfxBudget.Default());
                ThrowIfDisposed();

                _commands = new BattleCommands(commands);
                _clientFactory = new BattleClientFactory();

                // 配置投影在预加载后按需读取，开发叠加层按局创建。
                Func<BattleStrategyProfile> strategy = () => config.Strategy;
                Func<LiteGame.Battle.Combat.Weapons.Presentation.WeaponPresentationCatalog> weaponPresentation = () => config.WeaponPresentation;
                var domains = new BattleDomainFactory(input, () => config.GameplayDigestBase, identity, logContext);
                IBattleDevDiagnostics devDiagnostics = diagnostics?.Invoke();
                ThrowIfDisposed();
                _runs = new BattleRunFactory(domains, onMatchRulesAttached, onMatchRulesDetached, devDiagnostics);
                _settlement = new SettlementSummary(() => strategy().Rank);
                _views = new BattleViewGroupFactory(content, input, camera, _vfx, worldClock, _audio, commands,
                    new CrosshairFeelProfile(() => ReadCrosshairFeel(config.Tables.TbCrosshair)),
                    laserSightOverride, damageNumbersEnabled, look,
                    _rootMotionDigest, overlay, strategy, weaponPresentation);
                _state = State.Built;
            }
            catch (Exception failure)
            {
                // 构造日志或注入回调可以重入 Dispose。回收在关闭后才从构造器返回的实例。
                _state = State.Disposed;
                try { ReleaseResources(); }
                catch (Exception cleanupFailure) { failure.Data[nameof(BattleServices)] = cleanupFailure; }
                throw;
            }
        }

        private static Dictionary<int, CrosshairFeel> ReadCrosshairFeel(cfg.TbCrosshair table)
        {
            var rows = new Dictionary<int, CrosshairFeel>();
            foreach (cfg.Crosshair row in table.DataList)
                rows[row.Id] = new CrosshairFeel(row.StaticMaxScale, row.BurstGrowth, row.BurstCap, row.Kick);
            return rows;
        }

        public void Dispose()
        {
            if (_state == State.Disposed) return;
            _state = State.Disposed;
            ReleaseResources();
        }

        private void ReleaseResources()
        {
            EntityService entities = _entities;
            AudioService audio = _audio;
            VfxService vfx = _vfx;
            PrefabLeaseCache prefabLeases = _prefabLeases;
            _entities = null;
            _audio = null;
            _vfx = null;
            _prefabLeases = null;
            _commands = null;
            _runs = null;
            _views = null;
            _clientFactory = null;
            _settlement = null;

            List<Exception> failures = null;
            // 先关闭使用者，再归还 prefab 租约。单项失败不打断其余释放。
            TryRelease(() => entities?.Shutdown());
            TryRelease(() => audio?.Shutdown());
            TryRelease(() => vfx?.Shutdown());
            TryRelease(() => prefabLeases?.ReleaseAll());
            if (failures != null) throw new AggregateException("战斗服务释放失败", failures);

            void TryRelease(Action release)
            {
                try { release(); }
                catch (Exception failure) { (failures ??= new List<Exception>()).Add(failure); }
            }
        }

        private T RequireBuilt<T>(T service)
        {
            ThrowIfDisposed();
            if (_state != State.Built) throw new InvalidOperationException("战斗服务尚未完成装配");
            return service;
        }

        private void ThrowIfDisposed()
        {
            if (_state == State.Disposed) throw new ObjectDisposedException(nameof(BattleServices));
        }
    }
}
