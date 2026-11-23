using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Logging;
using LiteFramework.Hosting.Diagnostics;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Scene;
using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using LiteGame.App.Startup;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Content.Config;
using LiteGame.App.Startup.Development;
using LiteGame.App.GameFlow.Stages;
using LiteGame.App.GameFlow.Recovery;
using LiteGame.App.Startup.Probes;
using LiteGame.Bootstrap;
using UnityEngine;

namespace LiteGame.App
{
    /// <summary>将产品组合根装到 Host，并完成首屏启动。</summary>
    public sealed class ClientEntry : IClientEntry
    {
        private ClientHost _host;
        private GameObject _hostObject;
        private CompositionRoot _composition;

        internal CompositionRoot Composition => _composition;

        /// <inheritdoc />
        public IReadOnlyList<IModuleStats> Stats => _composition?.Stats ?? Array.Empty<IModuleStats>();

        /// <summary>已构造的产品能力，只读投影到同一组合根实例。</summary>
        public IContentService Content => _composition?.Content;
        public IConfigService Config => _composition?.Config;
        public ISceneService Scenes => _composition?.Scenes;
        public CommandBus Commands => _composition?.Infrastructure?.Commands;
        public IAccountDomain Accounts => _composition?.Accounts;
        public MetaLoginService MetaLogin => _composition?.MetaLogin;
        public IBattleLauncher BattleLauncher => _composition?.BattleLauncher;
        public StageMachine<ProcedureId, ProcedureArgs> Procedures => _composition?.Procedures;

        /// <inheritdoc />
        public void Configure(ClientHost host, GameObject hostObject)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _hostObject = hostObject ?? throw new ArgumentNullException(nameof(hostObject));

            _composition = new CompositionRoot(devSession: DevHooks.Current?.CreateSession(_hostObject));
            _host.CompositionRoot(_composition);
        }

        /// <inheritdoc />
        public async UniTask StartAsync(CancellationToken ct)
        {
            StageMachine<ProcedureId, ProcedureArgs> procedures = Procedures;
            if (_host?.State != HostState.Running || procedures == null)
                throw new InvalidOperationException("host bootstrap incomplete: frame driver not running");

            ConfigureRuntimeTools();

            using var inputPause = _composition.UI.Focus.PauseInput();
            await _composition.OpenStartupLandingAsync(ct);
            ct.ThrowIfCancellationRequested();
            procedures.Start(ProcedureId.Main);
            LogCompositionSummary();
        }

        private void ConfigureRuntimeTools()
        {
            DevHooks.Current?.InjectRuntimeTuners(_hostObject,
                _composition.WorldClock, _composition.UIClock,
                _composition.Events, Commands);

            // 发布构建同样支持 -memloop 和 -inputmodal，由探针自行检查命令行。
            MemoryLoopProbe.TryArm(_composition.Entities, _composition.PrefabLeases);
            InputModalProbe.TryArm(_composition.Input, _composition.UI);
        }

        /// <summary>真实构造顺序与统计数量摘要；完整报告经调试控制台 <c>assembly</c> 查看。</summary>
        private void LogCompositionSummary()
        {
            AssemblyReport report = _host.AssemblyReport;
            if (report == null) return;
            Log.Info($"装配完成：单元 {report.Steps.Count} / 统计 {Stats.Count}", LogTag.GameEntry);
        }
    }
}
