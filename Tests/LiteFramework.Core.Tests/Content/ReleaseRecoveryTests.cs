using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Candidate;
using LiteFramework.Services.Content.Health.Space;
using LiteFramework.Services.Content.Release;
using LiteFramework.Services.Content.Version;
using Xunit;

namespace LiteFramework.Tests
{
    public sealed class ReleaseRecoveryTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "release-recovery-" + Guid.NewGuid().ToString("N"));
        private readonly FileSystem _files;
        public ReleaseRecoveryTests() => _files = new FileSystem(new Paths(_root), new Json());
        public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        [Fact]
        public void ConfirmedA_UnhealthyB_MissingC_PreserveExactA_AndRejectSameIdentityOverwrite()
        {
            var io = new FakeActivationIO();
            var store = new ActivationTransactionStore(io);
            var storage = Storage(store);
            var health = new FakeHealthCheck();
            var activator = new FakeActivator();
            var coordinator = new PatchCoordinator(store, storage, new FakeDiskSpaceProbe(long.MaxValue), storage,
                health, activator, new FakeGenerationSink());
            var a = Manifest("A", "config/a.bytes", "AAA");
            PutInbox(a, "AAA");
            Assert.True(Run(coordinator, a).Succeeded);
            string confirmedRoot = storage.RootFor(a);
            Assert.Equal("AAA", _files.ReadAllText(confirmedRoot + "/config/a.bytes"));
            var b = Manifest("B", "config/b.bytes", "BBB");
            PutInbox(b, "BBB");
            health.UnhealthyReason = "entry failed";
            Assert.Equal(PatchPhase.HealthChecking, Run(coordinator, b).FinalPhase);
            Assert.False(_files.DirectoryExists(ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, "B")));
            Assert.Equal(new ContentGeneration("A", 1), activator.LastRebuiltGeneration);
            Assert.Equal(PatchPhase.Fetching, Run(coordinator, Manifest("C", "missing", "C")).FinalPhase);
            Assert.Equal("A", store.Current.ConfirmedReleaseId);
            Assert.Equal(1UL, store.Current.ConfirmedVersion);
            Assert.Equal(1, store.Current.ConfirmedRevision);
            Assert.Equal("AAA", _files.ReadAllText(confirmedRoot + "/config/a.bytes"));
            PutInbox(a, "XXX");
            CandidateFetchResult fetched = PatchTestFixtures.Pump(storage.FetchAsync(a, PatchTestFixtures.PlanFor(a)));
            Assert.True(CandidateContentVerifier.Verify(a, storage, fetched.Paths).Passed);
            Assert.Equal("AAA", _files.ReadAllText(confirmedRoot + "/config/a.bytes"));
        }

        [Fact]
        public void LegacyA_FailedB_PreservesRoot_AndMissingNewIdentityCannotSelectLegacy()
        {
            var io = new FakeActivationIO();
            io.Seed(new ActivationRecord { ConfirmedReleaseId = "A", ConfirmedVersion = 7 });
            var store = new ActivationTransactionStore(io);
            var storage = Storage(store);
            _files.WriteAllText(ReleaseLayout.CandidateRootRelative + "/config/a.bytes", "legacy");
            var b = Manifest("B", "missing", "B");
            Assert.False(PatchTestFixtures.Pump(storage.FetchAsync(b, PatchTestFixtures.PlanFor(b))).Succeeded);
            storage.CleanupTempAsync("B").GetAwaiter().GetResult();
            Assert.Equal(ReleaseLayout.CandidateRootRelative, storage.RootFor(Manifest("A", "config/a.bytes", "legacy")));
            Assert.Equal("legacy", _files.ReadAllText(ReleaseLayout.CandidateRootRelative + "/config/a.bytes"));
            store.Confirm("B", 8, 2);
            Assert.Equal(ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, "B"), storage.RootFor(b));
        }

        [Fact]
        public void InboxExtrasAreNotCopied_ButRealCandidateExtrasAreRejected()
        {
            var store = new ActivationTransactionStore(new FakeActivationIO());
            var storage = Storage(store);
            var candidate = Manifest("B", "config/required", "ok");
            PutInbox(candidate, "ok");
            _files.WriteAllText("inbox/removed-old-file", "old");
            var fetched = PatchTestFixtures.Pump(storage.FetchAsync(candidate, PatchTestFixtures.PlanFor(candidate)));
            Assert.True(CandidateContentVerifier.Verify(candidate, storage, fetched.Paths).Passed);
            _files.WriteAllText(storage.RootFor(candidate) + "/unexpected", "extra");
            fetched = PatchTestFixtures.Pump(storage.FetchAsync(candidate, PatchTestFixtures.PlanFor(candidate)));
            Assert.Equal(DownloadFailureKind.UnexpectedFile, CandidateContentVerifier.Verify(candidate, storage, fetched.Paths).Failure.Kind);
        }

        [Fact]
        public void ReleaseIdentityEncoding_IsInjectiveOnCaseDotsReservedNames_AndBoundedAtLimit()
        {
            var roots = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in new[] { "A", "a", "a.", "CON", "con", "NUL", "nul.", new string('A', 128) })
            {
                string path = ReleaseLayout.ReleaseRoot("candidate", id);
                Assert.True(roots.Add(path), id);
                Assert.Matches("^r-[0-9a-v]+$", Path.GetFileName(path));
                Assert.True(Path.GetFileName(path).Length <= 207);
                _files.WriteAllText(path + "/value", id);
                Assert.Equal(id, _files.ReadAllText(path + "/value"));
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FailedHealthRollback_RetainsCandidateUntilRebuild_AndUsesUncanceledToken(bool cancel)
        {
            var store = new ActivationTransactionStore(new FakeActivationIO());
            var files = new FakeCandidateFileSource();
            var manifest = PatchTestFixtures.ManifestWithFiles(files, "B", ("a", "B"));
            var fetcher = new FakeFetcher();
            using var cts = new CancellationTokenSource();
            var activator = new RecordingActivator(cts, cancel);
            var health = new FakeHealthCheck { UnhealthyReason = "bad" };
            var coordinator = new PatchCoordinator(store, files, new FakeDiskSpaceProbe(long.MaxValue), fetcher,
                health, activator, new FakeGenerationSink());
            if (cancel) Assert.Throws<OperationCanceledException>(() => PatchTestFixtures.Pump(coordinator.RunAsync(
                manifest, PatchTestFixtures.PlanFor(manifest), PatchTestFixtures.SpaceFor(manifest), cts.Token)));
            else Assert.False(Run(coordinator, manifest).Succeeded);
            Assert.Empty(fetcher.Cleaned);
            Assert.False(activator.RollbackTokenCanceled);
            int calls = fetcher.Calls;
            Assert.Throws<IOException>(() => Run(coordinator, manifest));
            Assert.Equal(calls, fetcher.Calls);
            activator.FailRollback = false;
            Assert.True(PatchTestFixtures.Pump(coordinator.RunAsync(null, null, default)).NoWork);
            Assert.Equal("builtin", store.Current.ConfirmedReleaseId);
        }

        [Theory]
        [InlineData(0, false)] [InlineData(1, false)] [InlineData(2, false)] [InlineData(3, false)]
        [InlineData(0, true)] [InlineData(1, true)] [InlineData(2, true)] [InlineData(3, true)]
        public void EveryPersistenceBoundary_ReloadsAuthoritativeRecordAfterBeforeOrAfterCommitFailure(int boundary, bool afterCommit)
        {
            var io = new FaultIO();
            var store = new ActivationTransactionStore(io, () => 1);
            Action[] operations = { () => store.BeginCandidate("B"), () => store.MarkPendingActivation(),
                () => store.Confirm("B", 1, 42), () => store.AbandonCandidate("failed") };
            for (int i = 0; i < boundary; i++) operations[i]();
            io.FailBefore = !afterCommit; io.FailAfter = afterCommit;
            Assert.Throws<IOException>(operations[boundary]);
            var disk = new ActivationTransactionStore(io).Current;
            Assert.Equal(disk.ConfirmedReleaseId, store.Current.ConfirmedReleaseId);
            Assert.Equal(disk.ConfirmedVersion, store.Current.ConfirmedVersion);
            Assert.Equal(disk.ConfirmedRevision, store.Current.ConfirmedRevision);
            Assert.Equal(disk.PendingReleaseId, store.Current.PendingReleaseId);
            Assert.Equal(disk.RecordSequence, store.RecordSequence);
            Assert.Equal(disk.Integrity, store.Current.Integrity);
            if (disk.RecordSequence > 0) Assert.True(ActivationRecordIntegrity.Verify(store.Current));
        }

        private ReleaseCandidateStorage Storage(ActivationTransactionStore store) => new ReleaseCandidateStorage(
            ReleaseLayout.CandidateRootRelative, _files, store, target => new LocalDirectoryCandidateFetcher(target, _files, "inbox"));
        private void PutInbox(ReleaseManifest manifest, string value) => _files.WriteAllText("inbox/" + manifest.Files[0].Path, value);
        private static PatchRunResult Run(PatchCoordinator coordinator, ReleaseManifest manifest) => PatchTestFixtures.Pump(
            coordinator.RunAsync(manifest, PatchTestFixtures.PlanFor(manifest), PatchTestFixtures.SpaceFor(manifest)));
        private static ReleaseManifest Manifest(string id, string path, string value) => new ReleaseManifest
        { ReleaseId = id, Revision = 1, Files = new System.Collections.Generic.List<ReleaseFileEntry>
            { new ReleaseFileEntry { Path = path, Length = Encoding.UTF8.GetByteCount(value), Sha256 = ContentHash.Sha256Hex(Encoding.UTF8.GetBytes(value)) } } };
        private sealed class Paths : IPathProvider { public Paths(string root) => RootPath = root; public string RootPath { get; } }
        private sealed class Json : IJsonSerializer { public string Serialize<T>(T value) => "{}"; public T Deserialize<T>(string json) => default; }
        private sealed class FaultIO : IActivationRecordIO
        {
            private ActivationRecord _record;
            public bool FailBefore, FailAfter;
            public ActivationRecord TryLoad() => _record;
            public void Save(ActivationRecord record)
            {
                if (FailBefore) { FailBefore = false; throw new IOException("before"); }
                _record = record;
                if (FailAfter) { FailAfter = false; throw new IOException("after"); }
            }
        }
        private sealed class RecordingActivator : IContentActivator
        {
            private readonly CancellationTokenSource _cts; private readonly bool _cancel;
            public bool FailRollback = true, RollbackTokenCanceled;
            public RecordingActivator(CancellationTokenSource cts, bool cancel) { _cts = cts; _cancel = cancel; }
            public UniTask ActivateAsync(ReleaseManifest candidate, CancellationToken ct = default)
            { if (_cancel) _cts.Cancel(); return UniTask.CompletedTask; }
            public UniTask RebuildConfirmedAsync(ContentGeneration confirmed, CancellationToken ct = default)
            { RollbackTokenCanceled |= ct.IsCancellationRequested; if (FailRollback) throw new IOException("rollback"); return UniTask.CompletedTask; }
        }
    }
}
