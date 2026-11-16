using LiteGame.Lobby.RoomFlow;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame.App.Composition;

using LiteGame.Modules.Config;
using LiteGame.App.Development;
using LiteGame.Lobby;
using LiteGame.Account;
using UnityEngine;
using LiteGame.App.Content.Config;
using LiteGame.App.Lifecycle;
using LiteGame.App.Probes;
using LiteGame.Bootstrap;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Logging;
using LiteFramework.Hosting.Diagnostics;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Scene;



namespace LiteGame.App
{
    /// <summary>
    /// 产品组合根入口（B1.5）：承接原 GameEntry 的**模块装配序**与**启动续体**。
    /// </summary>
    public sealed class ClientEntry : IClientEntry
    {
        private ClientHost _host;
        private GameObject _hostObject;
        private AppComposition _appComposition;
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
        public IRoomFlow Rooms => _composition?.Rooms;
        public StageMachine<ProcedureId, ProcedureArgs> Procedures => _composition?.Procedures;

        /// <inheritdoc />
        public void Configure(ClientHost host, GameObject hostObject)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _hostObject = hostObject ?? throw new ArgumentNullException(nameof(hostObject));

            // 组合根：适配器工厂（new 唯一创建点）。
            _appComposition = new AppComposition();
            // 线性组合根（B1b）：从上往下读即启动顺序；装配段已全部迁入组合根。
            // 包内烙入读取件（内容/联机两链共用同一实例，只读一次）由组合根持有。
            _composition = new CompositionRoot(
                new DeployBake(),
                _appComposition.ContentServiceFactory(),
                _appComposition.SceneServiceFactory(),
                _appComposition.ConfigHealthProbeFactory(),
                _appComposition.CodeHealthProbeFactory(),
                _appComposition.ConfigServiceFactory(),
                _appComposition.IntentSourceFactory(),
                _appComposition.CameraServiceFactory(),
                _appComposition.RoomBridgeFactory(),
                _appComposition.SimParams(),
                () => DevHooks.Diagnostics,
                () => DevHooks.Current?.CreateBattleOverlay(),
                new global::LiteFramework.Adapters.Unity.AnimationBackends.Animator.AnimatorAnimationBackendFactory());
            host.CompositionRoot(_composition);
        }

        /// <inheritdoc />
        public UniTask StartAsync(CancellationToken ct)
        {
            StageMachine<ProcedureId, ProcedureArgs> procedures = Procedures;
            if (procedures == null)
                throw new InvalidOperationException("host bootstrap incomplete: procedure machine missing");

            // 开发运行期调节件注入（Dev 装配钩子；未绑定/未挂载 = no-op）。
            DevHooks.Current?.InjectRuntimeTuners(_hostObject,
                _composition.WorldClock, _composition.UIClock,
                _composition.Events, Commands);
            // 内存循环实测探针：**不进 dev 条件块**——本构建为非 dev Player（dev 块在此被剔除），
            // 靠 -memloop 命令行门控（未带参数 = 一次数组查找后无操作，同 -content.cdnUrl 风格）
            MemoryLoopProbe.TryArm(_composition.Entities, _composition.PrefabLeases);
            // 模态输入恢复探针：同款命令行门控（-inputmodal）——正常启动零影响。
            InputModalProbe.TryArm(_composition.Input, _composition.UI);

            procedures.Start(ProcedureId.Launch);
            LogCompositionSummary();
            return UniTask.CompletedTask;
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
