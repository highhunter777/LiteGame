using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.Clock;
using LiteFramework.Services.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Core.Fsm;
using LiteFramework.Services.IO;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Boot;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Scene;
using LiteFramework.Services.Settings;
using LiteGame.App.Boot.Steps;
using LiteGame.App.Config;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Flow.Stages;
using LiteGame.App.Boot;
using LiteGame.App.UI;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Input.Presentation;
using LiteGame.Battle.Session.Entry.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Bootstrap;
using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.HotFramework.UI.Runtime;
using UnityEngine;

namespace LiteGame.App.Boot
{
    /// <summary>
    /// Hot 侧产品应用根：通过 BootPipeline 驱动冷启动，通过单一 ShutdownStack 逆序关闭。
    /// </summary>
    public sealed class GameApp : IGameApp
    {
        private readonly object _gate = new object();
        private readonly ShutdownStack _shutdown = new ShutdownStack();
        private readonly ModuleStatsRegistry _stats = new ModuleStatsRegistry();
        private readonly Func<IFileStore, (IContentService Content, ISceneService Scenes)> _createContent;
        private readonly Func<IIntentSource> _createInput;
        private readonly bool _skipLanding;

        private ClientScope _rootScope;
        private BootContext _ctx;
        private BootPipeline _pipeline;
        private Action<float>[] _frameSteps;
        private bool _started;
        private bool _running;
        private bool _shutdownRequested;
        private bool _rootDisposed;
        private UniTaskCompletionSource _shutdownSignal;

        public GameApp() : this(null, null, skipLanding: false) { }

        internal GameApp(
            Func<IFileStore, (IContentService Content, ISceneService Scenes)> createContent,
            Func<IIntentSource> createInput = null,
            bool skipLanding = false)
        {
            _createContent = createContent ?? CreateDefaultContent;
            _createInput = createInput ?? (() => new NewInputIntentSource(lookPreferences: Look));
            _skipLanding = skipLanding;
        }

        public bool IsRunning => _running && !_shutdown.IsClosing && _rootScope is { Token: { IsCancellationRequested: false } };
        public IReadOnlyList<IModuleStats> Stats => CanTick ? _stats.View : Array.Empty<IModuleStats>();
        public IReadOnlyList<string> BootSteps => _pipeline?.CompletedSteps ?? Array.Empty<string>();

        public IContentService Content => _ctx?.Content;
        public IConfigService Config => _ctx?.Config;
        public ISceneService Scenes => _ctx?.Scenes;
        public CommandBus Commands => _ctx?.Infrastructure?.Commands;
        public IAccountService Accounts => _ctx?.Account?.Accounts;
        public MetaLoginService MetaLogin => _ctx?.Account?.MetaLogin;
        public IBattleLauncher BattleLauncher => _ctx?.ProcedureFlow;
        public StageMachine<ProcedureId, ProcedureArgs> Procedures => _ctx?.Procedures;

        internal ClientScope RootScope => _rootScope;
        internal FrameworkInfrastructure Infrastructure => _ctx?.Infrastructure;
        internal EventBus Events => _ctx?.Events;
        internal IWorldClock WorldClock => _ctx?.WorldClock;
        internal IUIClock UIClock => _ctx?.UIClock;
        internal SettingService Settings => _ctx?.Settings;
        internal LookPreferences Look => _ctx?.Look;
        internal ICameraService Camera => _ctx?.Camera?.Service;
        internal InputService Input => _ctx?.Battle?.Input;
        internal UIPageDirectory PageDirectory => _ctx?.Ui?.Directory;
        internal UIService UI => _ctx?.Ui?.UI;
        internal PrefabLeaseCache PrefabLeases => _ctx?.Battle?.PrefabLeases;
        internal IBattleViewGroupFactory BattleViews => _ctx?.Battle?.Views;
        internal MatchSessionFactory MatchSessions => _ctx?.Battle?.MatchSessions;

        public async UniTask StartAsync(GameObject hostObject, IContentService preinitializedContent, IProgress<float> progress, CancellationToken ct)
        {
            lock (_gate)
            {
                if (_shutdown.IsClosing || _shutdownRequested)
                {
                    preinitializedContent?.Dispose();
                    throw new ObjectDisposedException(nameof(GameApp));
                }
                if (_started) throw new InvalidOperationException("GameApp 已启动");
                _started = true;
                _rootScope = new ClientScope("Root");
            }

            if (hostObject != null) DevHooks.Current?.BindHost(hostObject);

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _rootScope.Token);
            CancellationToken bootToken = linked.Token;
            try
            {
                bootToken.ThrowIfCancellationRequested();
                _ctx = new BootContext(hostObject, _rootScope, _shutdown, _stats, preinitializedContent,
                    _createContent, _createInput, steps => _frameSteps = steps);

                var steps = new List<IBootStep>
                {
                    new InitCoreStep(_ctx),
                    new PrepareContentStep(_ctx),
                    new LoadConfigStep(_ctx),
                    new InitSystemsStep(_ctx),
                };
                if (!_skipLanding) steps.Add(new OpenLandingStep(_ctx));

                _pipeline = new BootPipeline(steps);
                await _pipeline.RunAsync(progress, bootToken);
                bootToken.ThrowIfCancellationRequested();

                lock (_gate)
                {
                    if (_shutdownRequested || _shutdown.IsClosing)
                        throw new OperationCanceledException(_rootScope.Token);
                    _running = true;
                }
            }
            catch
            {
                if (_ctx?.Content == null) preinitializedContent?.Dispose();
                ForceDispose();
                throw;
            }
        }

        public void Tick(float realDelta)
        {
            if (!CanTick) return;
            _ctx?.DevDecoration?.Tick();
            Action<float>[] steps = _frameSteps;
            if (steps == null) return;
            foreach (Action<float> tick in steps)
            {
                if (!CanTick) return;
                tick(realDelta);
            }
        }

        public async UniTask ShutdownAsync(CancellationToken ct = default)
        {
            UniTaskCompletionSource waitSignal = null;
            lock (_gate)
            {
                if (_shutdownRequested)
                {
                    waitSignal = _shutdownSignal;
                    if (waitSignal == null) return;
                }
                else
                {
                    _shutdownRequested = true;
                    _running = false;
                    _shutdownSignal = new UniTaskCompletionSource();
                }
            }

            if (waitSignal != null)
            {
                await waitSignal.Task;
                return;
            }

            StopFrames();
            try
            {
                _rootScope?.Cancel();
                await _shutdown.ShutdownAsync(ct);
            }
            finally
            {
                _shutdown.ForceDispose();
                DisposeRootScope();
                UniTaskCompletionSource signal;
                lock (_gate) signal = _shutdownSignal;
                signal?.TrySetResult();
            }
        }

        public void ForceDispose()
        {
            lock (_gate)
            {
                _shutdownRequested = true;
                _running = false;
            }

            StopFrames();
            try { _rootScope?.Cancel(); } catch { /* 强制释放不抛 */ }
            _shutdown.ForceDispose();
            DisposeRootScope();

            lock (_gate) _shutdownSignal?.TrySetResult();
        }

        private bool CanTick => _frameSteps != null && !_shutdown.IsClosing
            && _rootScope is { Token: { IsCancellationRequested: false } };

        private void StopFrames()
        {
            _frameSteps = null;
            _stats.Dispose();
        }

        private void DisposeRootScope()
        {
            lock (_gate)
            {
                if (_rootDisposed) return;
                _rootDisposed = true;
                _rootScope?.Dispose();
            }
        }

        private static (IContentService, ISceneService) CreateDefaultContent(IFileStore files)
        {
            var content = new YooAssetContentService(files);
            try { return (content, new SceneService(content)); }
            catch { content.Dispose(); throw; }
        }
    }
}
