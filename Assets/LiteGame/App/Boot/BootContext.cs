using System;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Event;
using LiteFramework.Core.Fsm;
using LiteFramework.Services.IO;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Boot;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Identity;
using LiteFramework.Services.Scene;
using LiteFramework.Services.Settings;
using LiteGame.App.Config;
using LiteGame.App.Flow.Battle;
using LiteGame.App.Flow.Stages;
using LiteGame.App.Domains;
using LiteGame.App.Boot;
using LiteGame.App.UI;
using LiteGame.Battle.Combat.Config.Logic;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.World.Map.Logic.Contracts;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.HotFramework.Audio;
using UnityEngine;

namespace LiteGame.App.Boot
{
    /// <summary>启动管线共享装配上下文，按三层运行时域（App / Account / Battle）组织。</summary>
    internal sealed class BootContext
    {
        public BootContext(
            GameObject hostObject,
            ClientScope rootScope,
            ShutdownStack shutdown,
            ModuleStatsRegistry stats,
            IContentService preinitializedContent,
            Func<IFileStore, (IContentService Content, ISceneService Scenes)> createContent,
            Func<IIntentSource> createInput,
            Action<Action<float>[]> activateFrameLoop)
        {
            HostObject = hostObject;
            RootScope = rootScope ?? throw new ArgumentNullException(nameof(rootScope));
            Shutdown = shutdown ?? throw new ArgumentNullException(nameof(shutdown));
            Stats = stats ?? throw new ArgumentNullException(nameof(stats));
            PreinitializedContent = preinitializedContent;
            CreateContent = createContent ?? throw new ArgumentNullException(nameof(createContent));
            CreateInput = createInput ?? throw new ArgumentNullException(nameof(createInput));
            ActivateFrameLoop = activateFrameLoop ?? throw new ArgumentNullException(nameof(activateFrameLoop));
        }

        public GameObject HostObject { get; }
        public ClientScope RootScope { get; }
        public ShutdownStack Shutdown { get; }
        public ModuleStatsRegistry Stats { get; }
        public IContentService PreinitializedContent { get; }
        public Func<IFileStore, (IContentService Content, ISceneService Scenes)> CreateContent { get; }
        public Func<IIntentSource> CreateInput { get; }
        public Action<Action<float>[]> ActivateFrameLoop { get; }

        public BattleLogContext BattleLogContext { get; } = new BattleLogContext();
        public SimParamsOverrides SimParamsOverrides { get; } = new SimParamsOverrides();
        public DeployBake DeployBake { get; } = new DeployBake();

        // Layer 1: App (Process Scope)
        public MetaEntryConfig Deploy;
        public FrameworkInfrastructure Infrastructure;
        public EventBus Events;
        public IWorldClock WorldClock;
        public IUIClock UIClock;
        public SettingService Settings;
        public GameSettings GameSettings;
        public LookPreferences Look;
        public ClientIdentity Identity;
        public ClientCamera Camera;
        public ITimelineRunner TimelineRunner;
        public IContentService Content;
        public ISceneService Scenes;
        public string ContentPackageVersion = string.Empty;
        public IContentCacheMaintenance CacheMaintenance;
        public IConfigService Config;
        public IMapProvider Map;
        public AudioService Audio;
        public UIRuntime Ui;
        public PageFlow PageFlow;
        public ProcedureBattle ProcedureBattle;
        public StageMachine<ProcedureId, ProcedureArgs> Procedures;
        public BattleFlowController ProcedureFlow;
        public UIPageBootstrap Pages;
        public IDevDecoration DevDecoration;

        // Layer 2: Account & Lobby Runtime
        public AccountDomain Account;

        // Layer 3: Battle Runtime
        public BattleDomain Battle;

        public void Own(IDisposable resource)
        {
            if (resource == null) return;
            if (Shutdown.IsClosing || RootScope.Token.IsCancellationRequested)
            {
                resource.Dispose();
                throw new OperationCanceledException(RootScope.Token);
            }
            Shutdown.Own(resource);
        }
    }
}
