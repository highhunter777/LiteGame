using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Diagnostics;
using LiteFramework.Hosting.Lifecycle.Events;
using LiteFramework.Hosting.Lifecycle.Shutdown;


namespace LiteFramework.Hosting.Lifecycle
{
    /// <summary>客户端宿主：真正的启动与关闭持有者， MonoBehaviour 侧只留引导适配器（GameEntry）与平台事件桥（AppLifetime）。</summary>
    public sealed class ClientHost
    {
        private readonly object _gate = new object();
        private readonly PlatformEventHub _platform = new PlatformEventHub();
        private readonly List<(string name, Func<CancellationToken, UniTask> flush)> _flushHooks = new List<(string, Func<CancellationToken, UniTask>)>();
        private ClientScope _rootScope;
        private IClientCompositionRoot _linearRoot;          // 线性组合根（主链构造、关闭链末尾释放）
        private HostState _state;                            // Created/Initializing/Running/ShuttingDown/Closed
        private readonly ShutdownCoordinator _shutdown;

        public ClientHost()
        {
            _shutdown = new ShutdownCoordinator(
                () => _rootScope,
                SnapshotFlushHooks,
                SetState,
                () => _linearRoot);
        }

        /// <summary>装配报告（初始化成功后有值；失败/取消路径为 null）。</summary>
        public AssemblyReport AssemblyReport { get; private set; }

        public HostState State { get { lock (_gate) return _state; } }

        /// <summary>运行期根作用域（初始化成功后可用；未初始化时为 null）。</summary>
        public ClientScope RootScope => _rootScope;

        /// <summary>登记退出前刷新钩子（设置保存/存档落盘/遥测冲刷/崩溃前最后日志——按登记顺序执行； 单钩子失败不阻断退出，聚合上报）。须在启动前登记。</summary>
        public ClientHost AddPreShutdownFlush(string name, Func<CancellationToken, UniTask> flush)
        {
            if (flush == null) throw new ArgumentNullException(nameof(flush));
            lock (_gate)
            {
                if (_state != HostState.Created) throw new InvalidOperationException($"刷新钩子 {name} 登记过晚：Host 已进入阶段 {_state}");
                _flushHooks.Add((name, flush));
            }
            return this;
        }

        /// <summary>订阅平台暂停/恢复（参数 = 是否暂停）。平台桥（AppLifetime）转发；订阅者异常被吞并上报，不影响其他订阅者。</summary>
        public ClientHost SubscribePause(Action<bool> handler) { _platform.SubscribePause(handler); return this; }

        /// <summary>订阅焦点变化（参数 = 是否获得焦点）。</summary>
        public ClientHost SubscribeFocus(Action<bool> handler) { _platform.SubscribeFocus(handler); return this; }

        /// <summary>订阅低内存通知（平台桥转发；响应策略归订阅者）。</summary>
        public ClientHost SubscribeLowMemory(Action handler) { _platform.SubscribeLowMemory(handler); return this; }

        /// <summary>登记线性组合根：启动时构造、后绑定；关闭时先异步释放组合根，再释放根作用域。必须早于启动登记。</summary>
        public ClientHost CompositionRoot(IClientCompositionRoot root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            lock (_gate)
            {
                if (_state != HostState.Created) throw new InvalidOperationException($"组合根登记过晚：Host 已进入阶段 {_state}");
                if (_linearRoot != null) throw new InvalidOperationException("组合根已登记（一对一）");
                _linearRoot = root;
            }
            return this;
        }

        /// <summary>已登记的线性组合根（未登记 = null；引导适配器/诊断读口）。</summary>
        public IClientCompositionRoot LinearCompositionRoot => _linearRoot;

        /// <summary>线性主链：BuildAsync → WireAsync → 构造步骤报告 → Running。</summary>
        public async UniTask InitializeAsync(CancellationToken ct = default)
        {
            lock (_gate)
            {
                if (_state != HostState.Created) throw new InvalidOperationException($"Host 状态 {_state} 不允许初始化（重复启动/已关闭）");
                _rootScope = new ClientScope("Root");
                _state = HostState.Initializing;
            }

            try
            {
                ThrowIfInitializationCanceled(ct);
                if (_linearRoot != null)
                {
                    await _linearRoot.BuildAsync(_rootScope, ct);
                    ThrowIfInitializationCanceled(ct);
                    await _linearRoot.WireAsync(ct);
                    ThrowIfInitializationCanceled(ct);
                }

                var report = new AssemblyReport(_linearRoot?.Steps ?? Array.Empty<string>());
                lock (_gate)
                {
                    ThrowIfInitializationCanceled(ct);
                    AssemblyReport = report;
                    _state = HostState.Running;
                }
            }
            catch (Exception)
            {
                _shutdown.ForceRelease();
                throw;
            }
        }

        private void ThrowIfInitializationCanceled(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _rootScope.Token.ThrowIfCancellationRequested();
            lock (_gate)
            {
                if (_state != HostState.Initializing)
                    throw new OperationCanceledException(_rootScope.Token);
            }
        }

        /// <summary>主线程帧入口：仅在运行态驱动产品组合根，关闭请求立即停泵。</summary>
        public void Tick(float realDelta)
        {
            if (State != HostState.Running || _shutdown.IsShutdownRequested
                || _rootScope == null || _rootScope.Token.IsCancellationRequested) return;
            _linearRoot?.Tick(realDelta);
        }

        /// <summary>优雅关闭：**先行取消根令牌**（统一取消链——级联流程/任务在途异步）→ 按登记顺序执行刷新钩子
        /// → 线性组合根异步关闭 → 根 Scope。</summary>
        public UniTask ShutdownAsync(CancellationToken ct = default) => _shutdown.ShutdownAsync(ct);

        /// <summary>关闭路径聚合的异常（刷新钩子 + 线性组合根 + 根释放；诊断上报用，Host 不抛）。</summary>
        public IReadOnlyList<Exception> ShutdownFailures => _shutdown.Failures;

        /// <summary>平台事件订阅者异常（与关闭失败分离；诊断用）。</summary>
        public IReadOnlyList<Exception> PlatformFailures => _platform.Failures;

        /// <summary>平台桥入口：暂停/恢复。</summary>
        public void RaiseApplicationPause(bool paused) => _platform.RaisePause(paused);

        /// <summary>平台桥入口：焦点变化。</summary>
        public void RaiseApplicationFocus(bool focused) => _platform.RaiseFocus(focused);

        /// <summary>平台桥入口：低内存。</summary>
        public void RaiseLowMemory() => _platform.RaiseLowMemory();

        /// <summary>强制同步释放（退出/销毁路径的确定性兜底）：释放线性组合根/根 Scope；不调用异步关闭。</summary>
        public void ForceReleaseRoot() => _shutdown.ForceRelease();

        private void SetState(HostState state)
        {
            lock (_gate) _state = state;
        }

        private IReadOnlyList<(string name, Func<CancellationToken, UniTask> flush)> SnapshotFlushHooks()
        {
            lock (_gate) return new List<(string, Func<CancellationToken, UniTask>)>(_flushHooks);
        }

        /// <summary>编辑器静态清理（关闭 Domain Reload 场景）：AppLifetime 经 RuntimeInitializeOnLoadMethod(SubsystemRegistration) 调用。</summary>
        public static void ResetForEditorReload()
        {
            // 当前无静态状态（Host 实例由 GameEntry 持有，随场景/GO 销毁）。
            // 预留：静态门面（如未来 Log/FileSystem 的编辑器态）在此统一重置。
        }
    }
}
