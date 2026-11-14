using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Abstractions;
using Xunit;

namespace LiteFramework.Tests
{
    /// <summary>
    /// 装配报告用例：段的排序/提供-消费随段归零删除；只保留「失败路径不产出报告」与「主链成功产出报告」两个仍有对象的语义。
    /// </summary>
    public sealed class AssemblyReportTests
    {
        private static void Pump(UniTask task)
        {
            var awaiter = task.GetAwaiter();
            while (!awaiter.IsCompleted) { }
            awaiter.GetResult();
        }

        [Fact]
        public void 装配失败_不产出报告且进入关闭终态()
        {
            var host = new ClientHost();
            host.CompositionRoot(new FailingRoot());

            Assert.Throws<InvalidOperationException>(() => Pump(host.InitializeAsync()));

            Assert.Null(host.AssemblyReport);
            Assert.Equal(HostState.Closed, host.State);
        }

        [Fact]
        public void 装配成功_报告段序为空且产物来自框架与组合根()
        {
            var host = new ClientHost();
            host.CompositionRoot(new MarkerRoot());

            Pump(host.InitializeAsync());

            Assert.NotNull(host.AssemblyReport);
            Assert.Empty(host.AssemblyReport.SegmentOrder);             // 段已归零
            Assert.Contains(host.AssemblyReport.Products, p => p.Product == typeof(Marker));
            Assert.Contains(host.AssemblyReport.Products, p => p.Product == typeof(FrameSchedule));
            Assert.Empty(host.AssemblyReport.Unresolved);
        }

        private sealed class Marker { }

        /// <summary>在 <c>BuildAsync</c> 内登记产物的线性组合根（装配报告用例的产物来源）。</summary>
        private sealed class MarkerRoot : IClientCompositionRoot
        {
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientContext context, CancellationToken ct)
            {
                context.Put(new Marker());
                return UniTask.CompletedTask;
            }
            public UniTask WireAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void ForceDispose() { }
        }

        private sealed class FailingRoot : IClientCompositionRoot
        {
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientContext context, CancellationToken ct)
                => UniTask.FromException(new InvalidOperationException("init failed"));
            public UniTask WireAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void ForceDispose() { }
        }
    }
}
