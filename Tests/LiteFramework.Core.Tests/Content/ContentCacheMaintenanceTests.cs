using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using LiteFramework;
using Xunit;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteFramework.Services.Content.Version;


namespace LiteFramework.Core.Tests
{
    /// <summary>
    /// M3-5c 恢复动作「清缓存」（《客户端依赖注入专项设计》§6.2 / 《热更与内容发布专项设计》§8）： 受控内容缓存清理 = 先关内容运行时 → 仅删在途隔离产物 → 放弃在途记录；保留已确认内容和内置包。
    /// </summary>
    public sealed class ContentCacheMaintenanceTests : IDisposable
    {
        private readonly string _root;
        private readonly FileSystem _files;

        public ContentCacheMaintenanceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "litegame-cache-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _files = new FileSystem(new FakePathProvider(_root), new FakeJsonSerializer());
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
            catch (Exception) { /* 测试清理失败不影响结论 */ }
        }

        [Fact]
        public async Task 清缓存_仅删在途隔离产物_保留Confirmed和内置()
        {
            _files.WriteAllText(ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, "pending") + "/config/tbconfig.bytes", "cfg");
            _files.WriteAllText(ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, "pending") + "/bundle/yoo/version.txt", "v");
            _files.WriteAllText("builtin/yoo/version.txt", "内置包根");     // 内置包根（StreamingAssets 形态）不在删除范围

            var io = new MemoryIO { Preloaded = Confirmed("release-2", 5UL) };
            var store = new ActivationTransactionStore(io);
            store.BeginCandidate("pending");
            _files.WriteAllText(ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, "release-2") + "/confirmed", "A");
            var content = new FakeContent();
            var maintenance = new ContentCacheMaintenance(content, _files, store);

            ContentCacheClearResult result = await maintenance.ClearAsync();

            Assert.True(result.Cleared);
            Assert.Equal(2, result.DeletedFiles);
            Assert.Equal(4, result.DeletedBytes);                          // "cfg"(3) + "v"(1)
            Assert.False(result.RolledBackToBuiltin);
            Assert.False(_files.DirectoryExists(ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, "pending")));
            Assert.Equal("A", _files.ReadAllText(ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, "release-2") + "/confirmed"));
            Assert.Null(store.Current.PendingReleaseId);
            Assert.True(_files.Exists("builtin/yoo/version.txt"));         // 内置包根不动
            Assert.Equal(1, content.ShutdownCount);                        // 先关运行时再删
            Assert.Equal(new ContentGeneration("release-2", 5UL), store.ActiveGeneration);
            Assert.Equal(ContentCacheMaintenance.RollbackReason, store.Current.LastFailure);
        }

        [Fact]
        public async Task 清缓存_空目录_幂等_保留已确认记录()
        {
            var store = new ActivationTransactionStore(new MemoryIO { Preloaded = Confirmed("release-3", 1UL) });
            var maintenance = new ContentCacheMaintenance(new FakeContent(), _files, store);

            ContentCacheClearResult first = await maintenance.ClearAsync();
            ContentCacheClearResult second = await maintenance.ClearAsync();

            Assert.False(first.Cleared);
            Assert.Equal(0, first.DeletedFiles);
            Assert.False(first.RolledBackToBuiltin);
            Assert.False(second.Cleared);
            Assert.False(second.RolledBackToBuiltin);
            Assert.Equal(new ContentGeneration("release-3", 1UL), store.ActiveGeneration);
        }

        [Fact]
        public async Task 清缓存_取消_不关运行时也不删文件()
        {
            _files.WriteAllText("content/candidate/config/a.bytes", "a");
            var content = new FakeContent();
            var store = new ActivationTransactionStore(new MemoryIO { Preloaded = Confirmed("release-4", 2UL) });
            var maintenance = new ContentCacheMaintenance(content, _files, store);

            await Assert.ThrowsAsync<OperationCanceledException>(
                async () => await maintenance.ClearAsync(new CancellationToken(canceled: true)));

            Assert.Equal(0, content.ShutdownCount);
            Assert.True(_files.Exists("content/candidate/config/a.bytes"));
            Assert.Equal("release-4", store.Current.ConfirmedReleaseId);
        }

        private static ActivationRecord Confirmed(string releaseId, ulong version)
            => new ActivationRecord { ConfirmedReleaseId = releaseId, ConfirmedVersion = version };

        private sealed class FakeContent : IContentService
        {
            public int ShutdownCount;

            public bool IsInitialized => true;

            public UniTask InitializeAsync(CancellationToken ct = default) => UniTask.CompletedTask;

            public UniTask<AssetLease<T>> AcquireAsync<T>(string location, ContentGeneration generation = default,
                CancellationToken ct = default) where T : class
                => throw new NotSupportedException("用例不加载资源");

            public IReadOnlyList<string> ListAssetPathsByTag(string tag) => Array.Empty<string>();

            public void Dispose() { }
            public UniTask ShutdownAsync(CancellationToken ct = default)
            {
                ShutdownCount++;
                return UniTask.CompletedTask;
            }
        }

        private sealed class MemoryIO : IActivationRecordIO
        {
            public ActivationRecord Preloaded;
            public ActivationRecord TryLoad() => Preloaded;
            public void Save(ActivationRecord record) => Preloaded = record;
        }

        private sealed class FakePathProvider : IPathProvider
        {
            private readonly string _root;
            public FakePathProvider(string root) => _root = root;
            public string RootPath => _root;
        }

        private sealed class FakeJsonSerializer : IJsonSerializer
        {
            public string Serialize<T>(T value) => "{}";
            public T Deserialize<T>(string json) => default;
        }
    }
}
