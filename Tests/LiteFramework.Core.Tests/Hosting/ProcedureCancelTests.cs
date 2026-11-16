using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Hosting.Lifecycle;
using Xunit;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Scope;


namespace LiteFramework.Tests
{
    /// <summary>
    /// 统一取消链用例（C1-⑦：《商业级通用客户端框架总设计》§4 原则 4"所有跨帧异步必须绑定 CancellationToken" + §6.1 根取消源 + §C1 退出条件"启动任一阶段取消或失败都能回到确定状态"）。
    /// </summary>
    public sealed class ProcedureCancelTests
    {
        private enum Id { A, B, C }

        private readonly struct Req { }

        /// <summary>记录 RunAsync 收到的取消令牌与宿主根令牌的阶段（测试观察口）。</summary>
        private sealed class RecordingStage : ProcedureStageBase<Id, Req>
        {
            public CancellationToken LastCt;
            public CancellationToken LastRoot;

            public RecordingStage(CancellationToken rootToken = default) : base(rootToken) { }

            protected override void RunAsync(IStageHost<Id, Req> m, in Req req, CancellationToken ct)
            {
                LastCt = ct;                                  // 同步记录即可（无需推进）
                LastRoot = RootToken;
            }
        }

        private static void Pump(UniTask task)
        {
            var awaiter = task.GetAwaiter();
            while (!awaiter.IsCompleted) { }
            awaiter.GetResult();
        }

        // ---- 流程阶段 CTS × 根令牌 ----

        [Fact]
        public void 阶段_无根令牌_离场取消语义保持不变()
        {
            var a = new RecordingStage();
            var b = new RecordingStage();
            var m = new StageMachine<Id, Req>("t", (Id.A, a), (Id.B, b));
            m.Start(Id.A);

            Assert.False(a.LastCt.IsCancellationRequested);
            m.Request(Id.B);
            m.Tick(0.016f);                                      // 帧末迁移：A.OnLeave → 取消 A 的阶段 CTS

            Assert.True(a.LastCt.IsCancellationRequested);        // 离场即取消（原语义不回退）
            Assert.False(b.LastCt.IsCancellationRequested);       // 新阶段令牌独立
        }

        [Fact]
        public void 阶段_链接根令牌_根取消级联到在途阶段()
        {
            var rootCts = new CancellationTokenSource();
            var a = new RecordingStage(rootCts.Token);
            var m = new StageMachine<Id, Req>("t", (Id.A, a));
            m.Start(Id.A);

            Assert.False(a.LastCt.IsCancellationRequested);
            rootCts.Cancel();                                     // 宿主关闭（ShutdownAsync 先行 Cancel 根）

            Assert.True(a.LastCt.IsCancellationRequested);        // 在途阶段立即观察到（统一取消链）
        }

        [Fact]
        public void 阶段_根令牌已取消_新进阶段立即观察到取消()
        {
            var rootCts = new CancellationTokenSource();
            rootCts.Cancel();
            var a = new RecordingStage(rootCts.Token);
            var m = new StageMachine<Id, Req>("t", (Id.A, a));
            m.Start(Id.A);                                        // 链接 CTS 在根已取消后创建

            Assert.True(a.LastCt.IsCancellationRequested);        // 阶段 OnEnter 即见取消（不接受"迟到才取消"）
        }

        [Fact]
        public void 阶段_离场释放链接CTS_不释放根令牌源()
        {
            var rootCts = new CancellationTokenSource();
            var a = new RecordingStage(rootCts.Token);
            var b = new RecordingStage(rootCts.Token);
            var m = new StageMachine<Id, Req>("t", (Id.A, a), (Id.B, b));
            m.Start(Id.A);

            m.Request(Id.B);
            m.Tick(0.016f);                                       // A 离场（取消 + Dispose 自身链接 CTS）

            Assert.True(a.LastCt.IsCancellationRequested);
            Assert.False(b.LastCt.IsCancellationRequested);        // 根未取消：B 的阶段令牌仍健康
            Assert.False(rootCts.IsCancellationRequested);         // 阶段释放不影响根（所有权单向）
            rootCts.Dispose();
        }

        [Fact]
        public void 阶段_被外部Request打断_阶段令牌取消而根令牌未取消_照卸判据可辨()
        {
            // 判据前提（收尾"卸不卸场景"分流用 RootToken 而非本阶段令牌）：本阶段令牌被 OnLeave 取消有两条来源——① 宿主关闭（根级联）② 外部 Request 打断（主动离场同形）。
            var rootCts = new CancellationTokenSource();
            var a = new RecordingStage(rootCts.Token);
            var b = new RecordingStage(rootCts.Token);
            var m = new StageMachine<Id, Req>("t", (Id.A, a), (Id.B, b));
            m.Start(Id.A);

            m.Request(Id.B);                                      // 外部打断（房间页「离开」/设置页「退出对局」走 Request(Main) 同形）
            m.Tick(0.016f);                                       // A.OnLeave → 取消 A 的阶段 CTS

            Assert.True(a.LastCt.IsCancellationRequested);         // 阶段令牌取消（原判据会把这条误当"宿主关闭"而不卸）
            Assert.False(a.LastRoot.IsCancellationRequested);      // 根令牌未取消 = 不是宿主关闭 ⇒ 新判据照卸

            rootCts.Cancel();                                     // 宿主关闭（关闭序第①步取消根）
            Assert.True(a.LastRoot.IsCancellationRequested);       // 根取消 = 宿主关闭 ⇒ 新判据跳过卸载
            rootCts.Dispose();
        }

        [Fact]
        public void 阶段_无根形态_根令牌恒未取消_照卸判据不吃无根形态()
        {
            var a = new RecordingStage();                          // 无根（纯 L1/工具场景）
            var m = new StageMachine<Id, Req>("t", (Id.A, a));
            m.Start(Id.A);

            Assert.False(a.LastRoot.IsCancellationRequested);      // 无根 = 恒不当作宿主关闭
        }

        // ---- ClientHost 关闭序列 ----

        /// <summary>关闭期探针：在 DisposeAsync 内回读根令牌状态，验证「根取消先于异步关闭」。</summary>
        private sealed class RootCancelProbe : IClientCompositionRoot
        {
            public bool RootCancelledBeforeDispose;
            public ClientScope CapturedRoot;
            public IReadOnlyList<string> Steps => Array.Empty<string>();

            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct)
            {
                CapturedRoot = rootScope;
                return UniTask.CompletedTask;
            }
            public UniTask WireAsync( CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct)
            {
                RootCancelledBeforeDispose = CapturedRoot.Token.IsCancellationRequested;
                return UniTask.CompletedTask;
            }
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }

        [Fact]
        public void 宿主关闭_根令牌先于线性组合根关闭被取消()
        {
            var probe = new RootCancelProbe();
            var host = new ClientHost();
            host.CompositionRoot(probe);

            Pump(host.InitializeAsync());
            Assert.False(host.RootScope.Token.IsCancellationRequested);   // 运行期根令牌健康

            Pump(host.ShutdownAsync());

            Assert.True(probe.RootCancelledBeforeDispose);                 // 取消先于异步关闭执行
            Assert.True(host.RootScope.IsDisposed);
        }

        /// <summary>WireAsync 挂起在 gate 上，续延后若根已取消即抛 OCE（守关闭竞态中止装配）。</summary>
        private sealed class PendingWireRoot : IClientCompositionRoot
        {
            private readonly UniTaskCompletionSource _gate;
            private ClientScope _scope;
            public bool WireStarted;
            public bool WireCompleted;
            public PendingWireRoot(UniTaskCompletionSource gate) => _gate = gate;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct) { _scope = rootScope; return UniTask.CompletedTask; }

            public async UniTask WireAsync( CancellationToken ct)
            {
                WireStarted = true;
                await _gate.Task;
                if (_scope.Token.IsCancellationRequested)
                    throw new OperationCanceledException("装配被宿主关闭打断");
                WireCompleted = true;
            }

            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }

        [Fact]
        public void 关闭竞态_初始化在途时宿主关闭_装配中止且回调不再继续()
        {
            var gate = new UniTaskCompletionSource();
            var root = new PendingWireRoot(gate);
            var host = new ClientHost();
            host.CompositionRoot(root);

            var initTask = host.InitializeAsync();                // Build 完成、Wire 挂起
            Assert.True(root.WireStarted);
            Assert.False(root.WireCompleted);

            Pump(host.ShutdownAsync());                           // 退出打断引导：根取消 → 组合根释放 → 根释放

            gate.TrySetResult();                                   // Wire 此刻续延 → 守卫触发 OCE → 回滚
            Assert.ThrowsAny<OperationCanceledException>(() => Pump(initTask));

            Assert.False(root.WireCompleted, "装配中止：Wire 之后的装配步骤不得再执行");
            Assert.NotEqual(HostState.Running, host.State);
            Assert.Equal(HostState.Closed, host.State);
        }
    }
}
