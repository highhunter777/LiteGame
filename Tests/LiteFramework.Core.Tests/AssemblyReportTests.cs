using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Lifecycle;
using Xunit;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Diagnostics;


namespace LiteFramework.Tests
{
    public sealed class AssemblyReportTests
    {
        [Fact]
        public void FailureDoesNotPublishReport()
        {
            var root = new ReportRoot { Failure = new InvalidOperationException("build") };
            var host = new ClientHost().CompositionRoot(root);
            Assert.Same(root.Failure, Assert.Throws<InvalidOperationException>(() => host.InitializeAsync().GetAwaiter().GetResult()));
            Assert.Null(host.AssemblyReport);
            Assert.Equal(HostState.Closed, host.State);
        }

        [Fact]
        public void ReportCopiesOrderedStepsAndRejectsMutationThroughCasts()
        {
            var root = new ReportRoot();
            var host = new ClientHost().CompositionRoot(root);
            host.InitializeAsync().GetAwaiter().GetResult();
            AssemblyReport report = host.AssemblyReport;
            root.Source[0] = "changed";
            root.Source.Add("late");
            Assert.Equal(new[] { "Build", "Wire" }, report.Steps);
            Assert.Equal("steps=2:Build,Wire", report.ToText());
            Assert.False(report.Steps is string[]);
            var list = Assert.IsAssignableFrom<IList<string>>(report.Steps);
            Assert.True(list.IsReadOnly);
            Assert.Throws<NotSupportedException>(() => list[0] = "mutated");
            Assert.Throws<NotSupportedException>(() => list.Clear());
            host.ForceReleaseRoot();
            Assert.Equal("steps=2:Build,Wire", report.ToText());
        }

        [Fact]
        public void EmptyHostReportHasOnlyEmptySteps()
        {
            var host = new ClientHost();
            host.InitializeAsync().GetAwaiter().GetResult();
            Assert.Empty(host.AssemblyReport.Steps);
            Assert.Equal("steps=0:", host.AssemblyReport.ToText());
            host.ForceReleaseRoot();
        }

        private sealed class ReportRoot : IClientCompositionRoot
        {
            public readonly List<string> Source = new List<string>();
            public Exception Failure;
            public IReadOnlyList<string> Steps => Source;
            public UniTask BuildAsync(ClientScope scope, CancellationToken ct) { Source.Add("Build"); return Failure == null ? UniTask.CompletedTask : UniTask.FromException(Failure); }
            public UniTask WireAsync(CancellationToken ct) { Source.Add("Wire"); return UniTask.CompletedTask; }
            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }
    }
}
