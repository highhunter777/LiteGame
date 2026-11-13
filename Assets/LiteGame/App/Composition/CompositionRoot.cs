using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Hosting.Abstractions;
using LiteFramework.UI;
using LiteGame.Modules.Camera;
using LiteGame.Modules.Dev;
using LiteGame.Modules.Dev.FallbacksSubModule;
using LiteGame.Modules.Settings;
using LiteNet;
using UnityEngine;

namespace LiteGame.App.Composition
{
    /// <summary>
    /// 产品线性组合根（《客户端目标架构总设计》§2）：从上往下读就是构造顺序，没有注册表、没有拓扑排序。
    /// 三段生命周期：<see cref="BuildAsync"/>（构造）、<see cref="WireAsync"/>（后绑定）、
    /// <see cref="DisposeAsync"/>（逆序 await 异步关闭 → 逆序 Dispose 同步资源）／
    /// <see cref="ForceDispose"/>（跳过异步关闭、只逆序 Dispose 同步资源；<c>ForceReleaseRoot</c> 语义，幂等不抛）。
    /// 顺序约束（调用方必须知道）：
    /// 1) 平台基础设施最先——<c>FrameworkInfrastructure.Create</c> 内含 <c>Log.Install</c> 与结构化日志安装，是进程级静态副作用；
    /// 2) 时钟早于任何 UI 动效消费——<c>UIAnimationClock.Bind</c> 是静态绑定，必须先于 DOTween 轨驱动构造；
    /// 3) 设置最前段加载——<c>SettingService.Load</c> 是装配期磁盘 IO，必须早于 UI/音频服务构造。
    /// 装配不产生全局可变状态：本类只在进程内构造一次，装配完成后不再接受登记。
    /// </summary>
    internal sealed class CompositionRoot : IClientCompositionRoot
    {
        /// <summary>成功构造的同步资源（按构造顺序追加，释放时逆序；同引用只登记一次）。</summary>
        private readonly List<IDisposable> _sync = new List<IDisposable>();

        /// <summary>异步关闭动作（按构造顺序追加，关闭时逆序 await；全部跑完才放同步资源）。</summary>
        private readonly List<Func<CancellationToken, UniTask>> _async = new List<Func<CancellationToken, UniTask>>();

        private readonly List<string> _steps = new List<string>();

        private readonly Func<ICameraService> _createCamera;
        private SettingService _settings;
        private ICameraService _camera;
        private GameObject _cameraHost;
        private bool _disposed;

        /// <param name="createCamera">相机服务工厂（Cinemachine 适配器由 AppComposition 构造——组合根只认端口）。</param>
        internal CompositionRoot(Func<ICameraService> createCamera)
            => _createCamera = createCamera ?? throw new ArgumentNullException(nameof(createCamera));

        /// <inheritdoc />
        public IReadOnlyList<string> Steps => _steps;

        // ---- 产物（internal 只读：后续步骤经此接线；不暴露可变 setter）----

        internal FrameworkInfrastructure Infrastructure { get; private set; }

        internal EventBus Events { get; private set; }

        internal IWorldClock WorldClock { get; private set; }

        internal IUIClock UIClock { get; private set; }

        internal SettingService Settings => _settings;

        internal GameSettings GameSettings { get; private set; }

        internal LookPreferences Look { get; private set; }

        internal IdentityContext Identity { get; private set; }

        internal ICameraService Camera => _camera;

        internal IDevSession DevSession { get; private set; }

        // ---- 构造 ----

        /// <inheritdoc />
        public UniTask BuildAsync(ClientContext context, CancellationToken ct)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            return BuildGuardedAsync(context, ct);
        }

        /// <summary>失败回滚：任一步抛异常 → 逆序释放已成功部分 → 重抛
        /// （"只关闭已经成功的部分"由列表长度保证，不靠框架记账）。</summary>
        private async UniTask BuildGuardedAsync(ClientContext context, CancellationToken ct)
        {
            try
            {
                BuildPlatformInfrastructure(context);
                BuildEvents(context);
                BuildClocks(context);
                BuildSettings(context);
                BuildIdentity(context);
                BuildCamera(context);
                BuildDevSession(context);
                await UniTask.CompletedTask;
                ct.ThrowIfCancellationRequested();
            }
            catch
            {
                ForceDispose();
                throw;
            }
        }

        /// <inheritdoc />
        public UniTask WireAsync(ClientContext context, CancellationToken ct)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            // 后绑定阶段。本批只迁叶子段（无"后面才有的依赖"），故此处为空实现；
            // 构造环在此落地：AccountDomain ← IAccountReentry（MetaSegment 建、ProcedureSegment 才有）、
            // UISegment ↔ PageServices（AppComposition 装订）。一律设为只此一次的后绑定，未设时走降级实现。
            ct.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        // ---- 各单元：从上往下读即启动顺序 ----

        /// <summary>① 平台基础设施：<c>Log.Install</c> 是进程级静态副作用，必须最先。</summary>
        private void BuildPlatformInfrastructure(ClientContext context)
        {
            _steps.Add("PlatformInfrastructure");
            Infrastructure = FrameworkInfrastructure.Create(FrameworkInfrastructureOptions.FromDevBuild());
            Own(Infrastructure);

            // 只登记有生产消费者的端口：ILog / IWallClock 无取件人，不再入容器。
            context.Put<IFileStore>(Infrastructure.Files);
            context.Put<IJsonCodec>(Infrastructure.Json);
            context.Put<CommandBus>(Infrastructure.Commands);                // 具体键（战斗域/组合根取件）
            context.Put<ICommandBus>(Infrastructure.Commands);               // 端口键（与具体键同实例）
            // 帧序成员：FrameSchedule 的计划表按类型校验登记，是本批仍在用的取件人。
            context.Put<IMainThreadDispatcher>(Infrastructure.Dispatcher);
        }

        /// <summary>② 事件域：根总线唯一产出方（字段保留，供后续 Battle/Procedure 接线）。</summary>
        private void BuildEvents(ClientContext context)
        {
            _steps.Add("Events");
            Events = FrameworkEvents.Create(DevBuildFacts.IsDevelopment);
            Own(Events);                                                    // 关闭时清订阅/排队
            context.Put<EventBus>(Events);
        }

        /// <summary>③ 时钟域：双轨时钟分域（逻辑轨受时停/变速，UI 轨不受）+ 墙钟。</summary>
        private void BuildClocks(ClientContext context)
        {
            _steps.Add("Clocks");
            FrameworkClocks clocks = FrameworkClocks.Create(Infrastructure.WallClock);   // 墙钟与日志 sink 共实例
            WorldClock = clocks.World;
            UIClock = clocks.UI;
            context.Put<IWorldClock>(WorldClock);
            context.Put<IUIClock>(UIClock);
            UIAnimationClock.Bind(UIClock);                                 // 静态绑定：先于任何 DotweenUIClockDriver 构造
        }

        /// <summary>④ 设置：装配期加载磁盘偏好（必须早于 UI/音频服务构造）；退出时回写。</summary>
        private void BuildSettings(ClientContext context)
        {
            _steps.Add("Settings");
            _settings = new SettingService(context.Require<IFileStore>());
            _settings.Load();                                               // 装配期磁盘 IO
            context.Put<SettingService>(_settings);

            GameSettings = new GameSettings(_settings, Application.isMobilePlatform);
            context.Put<GameSettings>(GameSettings);

            // 视角偏好单实例：具体键供设置门面 Refresh（改灵敏度即生效），端口键供战斗域只读。
            Look = new LookPreferences(GameSettings);
            context.Put<LookPreferences>(Look);
            context.Put<ILookPreferences>(Look);

            _async.Add(_ => CloseSettings());                               // 关闭期保存（逆序 await）
        }

        /// <summary>⑤ 身份上下文：Build/Schema 的唯一构造点。</summary>
        private void BuildIdentity(ClientContext context)
        {
            _steps.Add("Identity");
            var build = new BuildIdentity(
                BuildHash.Value,
                Application.version,
                Application.platform.ToString(),
                channel: string.Empty,
                UIApiManifest.ApiVersion);

            // 0 = 未声明（协议/Sim 轴尚无单源常量；Off 下不参与数值比较）。
            var schema = new SchemaIdentity(
                protocolVersion: 0,
                simVersion: 0,
                configSchemaVersion: 0,
                saveSchemaVersion: ActivationRecord.CurrentSchemaVersion);

            Identity = new IdentityContext(build, schema);
            context.Put<IdentityContext>(Identity);
        }

        /// <summary>⑥ 主相机 + 相机服务：只保证"有投影面"（构图/档位/跟随归 vcam 场景配置）。</summary>
        private void BuildCamera(ClientContext context)
        {
            _steps.Add("Camera");
            Own(new DelegatedDisposable(DisposeCameraResources));             // 先关服务再销毁自建主相机

            EnsureCamera();
            _camera = _createCamera();
            context.Put<ICameraService>(_camera);

            if (_camera is IRenderCameraSource cameraSource && !cameraSource.HasCamera)
                Log.Info($"[Camera] 启动场景暂无虚拟相机：{cameraSource.LastResolveReason}——" +
                         "切到配了 vcam 的场景后会自动接线（相机配置归场景）", LogTag.Camera);
        }

        /// <summary>⑦ 开发会话端口（无 Dev 程序集 = 全关空实现）。</summary>
        private void BuildDevSession(ClientContext context)
        {
            _steps.Add("DevSession");
            DevSession = DevHooks.Current?.CreateSession() ?? NullDevSession.Instance;
            context.Put<IDevSession>(DevSession);
        }

        // ---- 关闭 ----

        /// <inheritdoc />
        public async UniTask DisposeAsync(CancellationToken ct)
        {
            if (_disposed) return;
            _disposed = true;

            Exception cancelled = null;
            try
            {
                // 阶段 ①：逆序 await 全部异步关闭——同步资源是它们的依赖，必须等它们跑完才放。
                for (int i = _async.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        await _async[i](ct);
                    }
                    catch (OperationCanceledException ex)
                    {
                        cancelled = ex;                                 // 有界等待：不起新的异步关闭，仍要放同步资源
                        break;
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "组合根异步关闭失败", LogTag.GameEntry);
                    }
                }
            }
            finally
            {
                // 阶段 ②：逆序 Dispose 同步资源（异步阶段被打断也必须完成）。
                ReleaseSync();
            }

            if (cancelled != null) throw cancelled;
        }

        /// <inheritdoc />
        public void ForceDispose()
        {
            _disposed = true;
            ReleaseSync();
        }

        /// <summary>登记同步资源（按引用去重：同一实例反复登记只释放一次）。</summary>
        private void Own(IDisposable resource)
        {
            if (resource == null) return;
            for (int i = 0; i < _sync.Count; i++)
                if (ReferenceEquals(_sync[i], resource)) return;
            _sync.Add(resource);
        }

        /// <summary>逆序释放同步资源；单项异常不阻断其余（强制路径不得抛——不变量优先于诊断）。</summary>
        private void ReleaseSync()
        {
            for (int i = _sync.Count - 1; i >= 0; i--)
            {
                try
                {
                    _sync[i].Dispose();
                }
                catch (Exception ex)
                {
                    try { Log.Warning("组合根同步资源释放失败：" + ex.GetType().Name, LogTag.GameEntry); }
                    catch (Exception) { /* 强制路径：日志不可用也不得抛 */ }
                }
            }
            _sync.Clear();
            _async.Clear();
        }

        /// <summary>设置回写（关闭期一次；<c>SettingService.Save</c> 自身吞异常不炸退出）。</summary>
        private UniTask CloseSettings()
        {
            _settings?.Save();
            return UniTask.CompletedTask;
        }

        /// <summary>相机资源释放：先关服务再销毁自建主相机（vcam/Brain 归场景）。</summary>
        private void DisposeCameraResources()
        {
            _camera?.Shutdown();                                            // 只销毁自建的焦点目标
            _camera = null;
            if (_cameraHost != null)
            {
                LiteFramework.Services.UnityObjects.UnityObjects.Destroy(_cameraHost);
                _cameraHost = null;
            }
        }

        /// <summary>保证有一台主相机：场景里有（含 tag MainCamera）就用它，没有才建默认相机并告警。</summary>
        private void EnsureCamera()
        {
            UnityEngine.Camera scene = UnityEngine.Camera.main;
            if (scene != null) return;

            // 兜底必须出声：漏配主相机仍给投影面，但不再让"白板相机"冒充配置成功（资产问题不静默）。
            Log.Warning($"[Camera] 场景[{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}]"
                        + "无 MainCamera——已建默认相机兜底（构图/跟随全缺，请补场景资产）", LogTag.Camera);

            _cameraHost = new GameObject("[MainCamera]");
            _cameraHost.AddComponent<UnityEngine.Camera>();
            _cameraHost.tag = "MainCamera";
        }
    }
}
