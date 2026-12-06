using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Boot;
using Xunit;

namespace LiteFramework.Tests
{
    /// <summary>验证 BootPipeline、ShutdownStack 与 ClientScope 的顺序、进度、取消与逆序释放契约。</summary>
    public sealed class BootPipelineAndScopeTests
    {
        [Fact]
        public async Task BootPipeline_按序执行并汇报归一化进度()
        {
            var trace = new List<string>();
            var progresses = new List<float>();
            var pipeline = new BootPipeline(new IBootStep[]
            {
                new ActionStep("Core", 0.25f, () => trace.Add("Core")),
                new ActionStep("Content", 0.50f, () => trace.Add("Content")),
                new ActionStep("Landing", 0.25f, () => trace.Add("Landing")),
            });

            var progress = new ImmediateProgress(v => progresses.Add(v));
            await pipeline.RunAsync(progress);

            Assert.Equal(new[] { "Core", "Content", "Landing" }, trace);
            Assert.Equal(new[] { "Core", "Content", "Landing" }, pipeline.CompletedSteps);
            Assert.Equal(0f, progresses[0], 3);
            Assert.Equal(0.25f, progresses[1], 3);
            Assert.Equal(0.75f, progresses[2], 3);
            Assert.Equal(1f, progresses[progresses.Count - 1], 3);
        }

        [Fact]
        public async Task BootPipeline_中途失败或取消立即停止并保留原异常()
        {
            var boom = new InvalidOperationException("step failed");
            var trace = new List<string>();
            var pipeline = new BootPipeline(new IBootStep[]
            {
                new ActionStep("First", 0.5f, () => trace.Add("First")),
                new ActionStep("Boom", 0.5f, () => throw boom),
                new ActionStep("Never", 0.5f, () => trace.Add("Never")),
            });

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () => await pipeline.RunAsync());
            Assert.Same(boom, ex);
            Assert.Equal(new[] { "First" }, pipeline.CompletedSteps);
            Assert.Equal(new[] { "First" }, trace);
        }

        [Fact]
        public async Task ShutdownStack_正常关闭严格逆序执行异步与同步项()
        {
            var trace = new List<string>();
            var stack = new ShutdownStack();
            stack.Own(() => trace.Add("sync1"));
            stack.OwnAsync(async _ => { await UniTask.Yield(); trace.Add("async2"); }, () => trace.Add("force2"));
            stack.Own(() => trace.Add("sync3"));

            await stack.ShutdownAsync();
            await stack.ShutdownAsync(); // 幂等

            Assert.Equal(new[] { "sync3", "async2", "sync1" }, trace);
        }

        [Fact]
        public void ShutdownStack_强制关闭跳过异步步骤仅逆序跑同步兜底()
        {
            var trace = new List<string>();
            var stack = new ShutdownStack();
            stack.Own(() => trace.Add("sync1"));
            stack.OwnAsync(_ => { trace.Add("async2"); return UniTask.CompletedTask; }, () => trace.Add("force2"));
            stack.Own(() => trace.Add("sync3"));

            stack.ForceDispose();
            stack.ForceDispose(); // 幂等

            Assert.Equal(new[] { "sync3", "force2", "sync1" }, trace);
        }

        [Fact]
        public void 作用域_登记进已死作用域_就地释放并显性失败()
        {
            var trace = new List<string>();
            var scope = new ClientScope("test");
            scope.Dispose();

            Assert.Throws<ObjectDisposedException>(() => scope.Register(new Tracer(trace, "late")));
            Assert.Equal(new[] { "release:late" }, trace);
        }

        [Fact]
        public void 作用域_父子取消链接_父取消级联子孙()
        {
            var root = new ClientScope("root");
            var child = new ClientScope("account", root);
            var grand = new ClientScope("match", child);

            Assert.False(child.Token.IsCancellationRequested);
            root.Cancel();

            Assert.True(child.Token.IsCancellationRequested);
            Assert.True(grand.Token.IsCancellationRequested);
            child.Dispose();
            grand.Dispose();
            root.Dispose();
        }

        [Fact]
        public void 作用域_取消回调抛异常仍逆序释放_异常聚合且幂等()
        {
            var scope = new ClientScope("test");
            var boom = new InvalidOperationException("cancel failed");
            scope.Token.Register(() => throw boom);
            var trace = new List<string>();
            scope.Register(new Tracer(trace, "first"));
            scope.Register(new Tracer(trace, "second"));
            scope.Dispose();
            scope.Dispose();
            Assert.Equal(new[] { "release:second", "release:first" }, trace);
            Assert.Same(boom, Assert.IsType<AggregateException>(Assert.Single(scope.DisposeFailures)).InnerException);
            Assert.True(scope.IsDisposed);
            Assert.Equal(0, scope.OwnedCount);
        }

        private sealed class ActionStep : IBootStep
        {
            private readonly Action _action;
            public ActionStep(string name, float weight, Action action) { Name = name; Weight = weight; _action = action; }
            public string Name { get; }
            public float Weight { get; }
            public UniTask ExecuteAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested(); _action(); return UniTask.CompletedTask; }
        }

        private sealed class ImmediateProgress : IProgress<float>
        {
            private readonly Action<float> _onReport;
            public ImmediateProgress(Action<float> onReport) => _onReport = onReport;
            public void Report(float value) => _onReport(value);
        }

        private sealed class Tracer : IDisposable
        {
            private readonly List<string> _trace;
            private readonly string _name;
            public Tracer(List<string> trace, string name) { _trace = trace; _name = name; }
            public void Dispose() => _trace.Add("release:" + _name);
        }
    }
}
