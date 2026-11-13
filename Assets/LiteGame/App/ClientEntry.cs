using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame.App.Composition;
using LiteGame.Modules.Battle;
using LiteGame.Modules.Composition;
using LiteGame.Modules.Config;
using LiteGame.Modules.Dev;
using LiteGame.Modules.Input;
using LiteGame.Modules.Map;
using LiteGame.Modules.UI;
using UnityEngine;
using LiteGame.Modules.Meta;

namespace LiteGame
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
        private DeployBake _deployBake;
        private ServiceContainer _container;
        private StageMachine<ProcedureId, ProcedureArgs> _fsm;

        /// <inheritdoc />
        public void Configure(ClientHost host, GameObject hostObject)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _hostObject = hostObject ?? throw new ArgumentNullException(nameof(hostObject));

            // 组合根：适配器工厂 + 跨域装订（ComposeAfter）。
            _appComposition = new AppComposition();
            _deployBake = new DeployBake();               // 包内烙入（内容/联机两段共用同一实例，只读一次）
            // 线性组合根（B1b）：从上往下读即启动顺序；未迁入的段仍走 AddSegment。
            _composition = new CompositionRoot(_appComposition.CameraServiceFactory());
            host.CompositionRoot(_composition);
            RegisterSegments(host);
            // 全部模块成功后、装配面密封前做跨域装订（桥/模态/身份/输入拦截/开发装饰/帧驱动序/密封）。
            host.ComposeRoot(_appComposition.ComposeAfter);
        }

        /// <inheritdoc />
        public UniTask StartAsync(CancellationToken ct)
        {
            _container = _host.Product<ServiceContainer>();
            _fsm = _host.Product<StageMachine<ProcedureId, ProcedureArgs>>();
            if (_fsm == null)
                throw new InvalidOperationException("host bootstrap incomplete: procedure machine missing");

            // 开发运行期调节件注入（Dev 装配钩子；未绑定/未挂载 = no-op）。
            DevHooks.Current?.InjectRuntimeTuners(_hostObject,
                _host.Product<IWorldClock>(), _host.Product<IUIClock>(),
                _host.Product<EventBus>(), _host.Product<CommandBus>());
            // 内存循环实测探针：**不进 dev 条件块**——本构建为非 dev Player（dev 块在此被剔除），
            // 靠 -memloop 命令行门控（未带参数 = 一次数组查找后无操作，同 -content.cdnUrl 风格）
            MemoryLoopProbe.TryArm(_container);
            // 模态输入恢复探针：同款命令行门控（-inputmodal）——正常启动零影响。
            InputModalProbe.TryArm(_host);

            _fsm.Start(ProcedureId.Launch);
            LogCompositionSummary();
            return UniTask.CompletedTask;
        }

        /// <summary>装配摘要（段数/产物数/未解析数；完整报告留在 <c>ClientHost.AssemblyReport</c>，调试控制台 <c>assembly</c> 可见）。</summary>
        private void LogCompositionSummary()
        {
            AssemblyReport report = _host.AssemblyReport;
            if (report == null) return;
            Log.Info($"装配完成：段 {report.SegmentOrder.Count} / 产物 {report.Products.Count} / 未解析 {report.Unresolved.Count}",
                LogTag.GameEntry);
            for (int i = 0; i < report.Unresolved.Count; i++) Log.Warning("未解析读取：" + report.Unresolved[i], LogTag.GameEntry);
        }

        /// <summary>
        /// 尚未迁入线性组合根的装配段（B1b 第 1~2 步：7 个叶子段已迁走，剩 10 段）。
        /// 迁完一段就在此删一行——禁"两条路径并存"（<c>Log.Install</c>/<c>UIAnimationClock.Bind</c>/<c>SettingService.Load</c> 会跑两遍）。
        /// </summary>
        private void RegisterSegments(ClientHost host)
        {
            host.AddSegment(new ContentSegment(_deployBake,        // ⑤ 内容/场景/缓存租约（配置/程序集字节通道来源）
                    _appComposition.ContentServiceFactory(),
                    _appComposition.SceneServiceFactory(),
                    _appComposition.ConfigHealthProbeFactory(),
                    _appComposition.CodeHealthProbeFactory()))
                .AddSegment(new TimelineSegment())               // ⑨ 世界时间轴（依赖 ⑧）
                .AddSegment(new ConfigSegment(_appComposition.ConfigServiceFactory()))          // ⑪ 表投影数据源
                .AddSegment(new MapSegment())                 // ⑫ 地图提供者（依赖 ⑪ 的表链）
                .AddSegment(new UISegment(_appComposition.PageServicesFactory()))   // ⑬ UI 能力：服务/导航/反馈面（页面逻辑＝prefab 组件）
                .AddSegment(new InputSegment(_appComposition.IntentSourceFactory()))            // ⑭ 输入服务（设备源由组合根注入）
                .AddSegment(new MetaSegment(_deployBake))     // ⑮ 联机入口（部署快照 + 客户端 + 入口编排件）
                .AddSegment(new BattleSegment(() => DevHooks.Diagnostics,
                    () => DevHooks.Current?.CreateBattleOverlay(),
                    new LiteFramework.Animation.AnimatorAnimationBackendFactory()))
                                                                    // ⑯ 战斗域（表现内核 + 会话/对局工厂；诊断与动画后端由 App 注入）。
                .AddSegment(new SessionSegment())             // ⑰ 会话（账号会话 + 传输端口；对局运行归 ⑯）
                .AddSegment(new ProcedureSegment(_appComposition.RoomBridgeFactory()));      // ⑱ 应用壳（流程机 + 页面流 + 恢复）
        }
    }
}
