using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Boot;
using LiteFramework.Services.Identity;
using LiteFramework.Services.Settings;
using LiteGame.App.Boot;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.HotFramework.UI.Anim;
using UnityEngine;

namespace LiteGame.App.Boot.Steps
{
    /// <summary>步骤 1：构造平台基础设施、事件、时钟、设置、身份、相机与时间线。</summary>
    internal sealed class InitCoreStep : IBootStep
    {
        private readonly BootContext _ctx;

        public InitCoreStep(BootContext ctx) => _ctx = ctx;

        public string Name => "Core";
        public float Weight => 0.15f;

        public UniTask ExecuteAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            var options = FrameworkInfrastructureOptions.FromDevBuild();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-startup-smoke") >= 0)
                options = new FrameworkInfrastructureOptions(options.IsDevelopment, LogLevel.Info, options.InstallStructuredLog);
            _ctx.Infrastructure = FrameworkInfrastructure.Create(options);
            _ctx.Own(_ctx.Infrastructure);
            _ctx.Own(_ctx.Infrastructure.Logger.BindContextProvider(_ctx.BattleLogContext.CaptureFields));

            _ctx.Events = FrameworkEvents.Create(DevBuildFacts.IsDevelopment);
            _ctx.Own(_ctx.Events);

            FrameworkClocks clocks = FrameworkClocks.Create(_ctx.Infrastructure.WallClock);
            _ctx.WorldClock = clocks.World;
            _ctx.UIClock = clocks.UI;
            UIAnimationClock.Bind(_ctx.UIClock);
            _ctx.Shutdown.Own(UIAnimationClock.ResetForEditorReload);

            _ctx.Settings = new SettingService(_ctx.Infrastructure.Files);
            _ctx.Settings.Load();
            _ctx.Shutdown.Own(_ctx.Settings.SaveIfDirty);
            _ctx.GameSettings = new GameSettings(_ctx.Settings, Application.isMobilePlatform);

            _ctx.Look = new LookPreferences(_ctx.GameSettings, _ctx.Events);
            _ctx.Own(_ctx.Look);

            _ctx.Deploy = MetaDeployConfig.Load(Environment.GetCommandLineArgs(), _ctx.DeployBake.ReadArgs());
            _ctx.Identity = new ClientIdentity(
                LiteProtocol.BuildHash.Value,
                Application.version,
                Application.platform.ToString());

            _ctx.Camera = new ClientCamera();
            _ctx.Own(_ctx.Camera);
            _ctx.TimelineRunner = new GameTimelineRunner(_ctx.WorldClock);

            return UniTask.CompletedTask;
        }
    }
}
