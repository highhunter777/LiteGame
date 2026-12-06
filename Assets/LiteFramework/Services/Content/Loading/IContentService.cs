using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteFramework.Services.Content.Loading
{
    /// <summary>资源租约：对已加载资产的一份可释放持有权。</summary>
    public sealed class AssetLease<T> : IDisposable where T : class
    {
        private readonly Action<AssetLease<T>> _releaseCallback;
        private bool _released;

        public string Key { get; }
        public T Asset { get; }
        public bool IsReleased { get { lock (this) return _released; } }

        public AssetLease(string key, T asset, Action<AssetLease<T>> releaseCallback)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Asset = asset;
            _releaseCallback = releaseCallback ?? throw new ArgumentNullException(nameof(releaseCallback));
        }

        public void Dispose()
        {
            lock (this)
            {
                if (_released) return;
                _released = true;
            }
            _releaseCallback(this);
        }
    }

    /// <summary>内容定位清单查询端口：检查路径是否在当前资源清单内。</summary>
    public interface IContentLocationCatalog
    {
        bool IsLocationValid(string location);
    }

    /// <summary>受控下载缓存清理端口（保留内置包不动，供恢复动作调用）。</summary>
    public interface IContentCacheMaintenance
    {
        UniTask<bool> ClearCacheAsync(CancellationToken ct = default);
    }

    /// <summary>内容服务端口：按租约加载与释放资源，屏蔽底层包管理器细节。</summary>
    public interface IContentService : IDisposable
    {
        UniTask InitializeAsync(CancellationToken ct = default);
        bool IsInitialized { get; }
        UniTask<AssetLease<T>> AcquireAsync<T>(string location, ContentGeneration generation = default, CancellationToken ct = default) where T : class;
        IReadOnlyList<string> ListAssetPathsByTag(string tag);
        UniTask ShutdownAsync(CancellationToken ct = default);
    }
}
