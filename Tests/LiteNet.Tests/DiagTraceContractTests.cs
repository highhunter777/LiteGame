using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LiteSync.Diagnostics;
using Xunit;

namespace LiteNet.Tests
{
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class DiagTraceCollection
    {
        public const string Name = "DiagTrace static ring";
    }

    [Collection(DiagTraceCollection.Name)]
    public sealed class DiagTraceContractTests : IDisposable
    {
        public DiagTraceContractTests() => DiagTrace.ResetForTesting();

        public void Dispose() => DiagTrace.ResetForTesting();

        [Fact]
        public void CapacityAndOverflowRetainNewestEventsInSequenceOrder()
        {
            Assert.Equal(64, DiagTrace.Capacity);
            int total = DiagTrace.Capacity * 3 + 7;
            for (int i = 1; i <= total; i++)
                DiagTrace.Emit(DiagStage.Room, DiagCode.JoinRejectedRoom, "key-" + i, "detail-" + i);

            Assert.Equal(total, DiagTrace.Total);
            Assert.Equal(DiagTrace.Capacity, DiagTrace.Recent.Count);
            for (int i = 0; i < DiagTrace.Capacity; i++)
            {
                long expected = total - DiagTrace.Capacity + i + 1;
                DiagEvent actual = DiagTrace.Recent[i];
                Assert.Equal(expected, actual.Seq);
                Assert.Equal("key-" + expected, actual.Key);
                Assert.Equal("detail-" + expected, actual.Detail);
                Assert.Equal(DiagStage.Room, actual.Stage);
                Assert.Equal(DiagCode.JoinRejectedRoom, actual.Code);
            }
        }

        [Fact]
        public void RecentIsAStableLiveReadOnlyViewWithBothEnumerationContracts()
        {
            IReadOnlyList<DiagEvent> view = DiagTrace.Recent;
            Assert.Same(view, DiagTrace.Recent);
            Assert.False(view is IList<DiagEvent>);
            Assert.False(view is IList);
            Assert.Empty(view);

            DiagTrace.Emit(DiagStage.Session, DiagCode.JoinAttempt);
            DiagTrace.Emit(DiagStage.Build, DiagCode.JoinRejectedBuildHash);

            Assert.Same(view, DiagTrace.Recent);
            Assert.Equal(new long[] { 1, 2 }, view.Select(e => e.Seq));
            Assert.Equal(new long[] { 1, 2 }, ((IEnumerable)view).Cast<DiagEvent>().Select(e => e.Seq));
            Assert.Null(view[0].Key);
            Assert.Null(view[0].Detail);
        }

        [Fact]
        public void ResetClearsExistingViewTotalAndFormatAndRestartsSequence()
        {
            IReadOnlyList<DiagEvent> view = DiagTrace.Recent;
            for (int i = 0; i <= DiagTrace.Capacity; i++)
                DiagTrace.Emit(DiagStage.Room, DiagCode.JoinRejectedRoom, "old-key", "old-detail");

            DiagTrace.ResetForTesting();

            Assert.Same(view, DiagTrace.Recent);
            Assert.Empty(view);
            Assert.Equal(0, DiagTrace.Total);
            Assert.Equal(string.Empty, DiagTrace.Format());
            Assert.Throws<ArgumentOutOfRangeException>(() => view[0]);
            DiagTrace.Emit(DiagStage.Session, DiagCode.JoinAttempt);
            Assert.Equal(1, view[0].Seq);
            Assert.Null(view[0].Key);
            Assert.Null(view[0].Detail);
        }

        [Fact]
        public void IndexerRejectsNegativeCountAndCapacityBoundaries()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DiagTrace.Recent[-1]);
            Assert.Throws<ArgumentOutOfRangeException>(() => DiagTrace.Recent[0]);
            DiagTrace.Emit(DiagStage.Room, DiagCode.JoinRejectedRoom);
            Assert.Throws<ArgumentOutOfRangeException>(() => DiagTrace.Recent[1]);
            for (int i = 0; i < DiagTrace.Capacity; i++)
                DiagTrace.Emit(DiagStage.Room, DiagCode.JoinRejectedRoom);
            Assert.Throws<ArgumentOutOfRangeException>(() => DiagTrace.Recent[DiagTrace.Capacity]);
            Assert.Equal("i", Assert.Throws<ArgumentOutOfRangeException>(() => DiagTrace.Recent[-1]).ParamName);
        }

        [Theory]
        [InlineData(null, 0, null, "room=-;player=0;build=-")]
        [InlineData("", -7, "", "room=-;player=-7;build=-")]
        [InlineData("房间甲", -2147483648, "版本β", "room=房间甲;player=-2147483648;build=版本β")]
        [InlineData(" room ", 2147483647, " hash ", "room= room ;player=2147483647;build= hash ")]
        public void JoinKeyPreservesFieldOrderPlaceholdersAndInput(string room, int player, string build, string expected)
        {
            Assert.Equal(expected, DiagTrace.JoinKey(room, player, build));
        }

        [Theory]
        [InlineData(null, null, "#42 Session JoinAttempt key=-")]
        [InlineData("", "", "#42 Session JoinAttempt key=")]
        [InlineData("房间键", "详情β", "#42 Session JoinAttempt key=房间键 | 详情β")]
        public void LineHasFixedFieldOrderAndOmitsEmptyDetail(string key, string detail, string expected)
        {
            var item = new DiagEvent(42, 123, DiagStage.Session, DiagCode.JoinAttempt, key, detail);
            Assert.Equal(expected, DiagTrace.Line(in item));
        }

        [Fact]
        public void FormatUsesOnlyLineFeedWithTrailingNewlineInRingOrder()
        {
            DiagTrace.Emit(DiagStage.Session, DiagCode.JoinAttempt);
            DiagTrace.Emit(DiagStage.Room, DiagCode.JoinRejectedRoom, "room=甲", "原因");

            Assert.Equal("#1 Session JoinAttempt key=-\n#2 Room JoinRejectedRoom key=room=甲 | 原因\n", DiagTrace.Format());
            Assert.DoesNotContain("\r", DiagTrace.Format());
        }

        [Fact]
        public void ConcurrentEmitCountsEveryEventAndRetainsLastContiguousSequence()
        {
            const int workers = 8;
            const int eventsPerWorker = 257;
            Parallel.For(0, workers, worker =>
            {
                for (int i = 0; i < eventsPerWorker; i++)
                    DiagTrace.Emit(DiagStage.Room, DiagCode.JoinRejectedRoom, "worker=" + worker, "event=" + i);
            });

            long total = workers * eventsPerWorker;
            Assert.Equal(total, DiagTrace.Total);
            Assert.Equal(DiagTrace.Capacity, DiagTrace.Recent.Count);
            Assert.Equal(Enumerable.Range(0, DiagTrace.Capacity).Select(i => total - DiagTrace.Capacity + i + 1),
                DiagTrace.Recent.Select(e => e.Seq));
            Assert.All(DiagTrace.Recent, item =>
            {
                Assert.Equal(DiagStage.Room, item.Stage);
                Assert.Equal(DiagCode.JoinRejectedRoom, item.Code);
                Assert.StartsWith("worker=", item.Key);
                Assert.StartsWith("event=", item.Detail);
            });
        }

        [Fact]
        public void DiagnosticsTypesBelongToSyncAndNetHasNoProductDiagnosticsOrHotReferences()
        {
            Type[] types = { typeof(DiagEvent), typeof(DiagStage), typeof(DiagCode), typeof(DiagTrace) };
            Assert.All(types, type => Assert.Equal("LiteSync", type.Assembly.GetName().Name));
            var net = typeof(LiteNet.Transport.IClientTransport).Assembly;
            Assert.DoesNotContain(net.GetExportedTypes(), type => type.Namespace == "LiteNet.Diagnostics");
            Assert.DoesNotContain(net.GetReferencedAssemblies(), reference =>
                reference.Name == "LiteSync" || reference.Name == "LiteSim" || reference.Name == "Google.Protobuf");
        }
    }
}
