using System.Collections.Generic;
using System.Threading;
using System;
using Cysharp.Threading.Tasks;

namespace LiteFramework.Services.Content.Loading
{
    /// <summary>
    /// 资源租约：对已加载资产的一份**可释放持有权**。
    /// </summary>
    public sealed class AssetLease<T> : IDisposable where T : class
    {
        private readonly Action<AssetLease<T>> _releaseCallback;
        private bool _released;

        /// <summary>租约标识（location 或缓存键；诊断/断言用）。</summary>
        public string Key { get; }

        /// <summary>持有的资产对象（实现方保证 Release 后不可再依赖；是否置 null 由实现方决定）。</summary>
        public T Asset { get; }

        /// <summary>是否已释放。</summary>
        public bool IsReleased { get { lock (this) return _released; } }

        /// <summary>实现方工厂缝（IContentService 实现方创建租约；消费方只 Dispose 不构造）。</summary>
        public AssetLease(string key, T asset, Action<AssetLease<T>> releaseCallback)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Asset = asset;
            _releaseCallback = releaseCallback ?? throw new ArgumentNullException(nameof(releaseCallback));
        }

        /// <summary>释放租约（幂等；仅首次触发回调通知服务方递减引用）。</summary>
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

    /// <summary>
    /// 内容定位清单查询端口（<see cref="IContentService"/> 的可选扩展）：当前位置是否在**当前代次**的 资源清单内。
    /// </summary>
    public interface IContentLocationCatalog
    {
        /// <summary>location 是否在当前代次的资源清单内（不可寻址包以资源完整路径为 location）。</summary>
        bool IsLocationValid(string location);
    }

    /// <summary>
    /// 内容代次推进端口：ContentGeneration 持有固定资源目录、脚本集合、配置快照及依赖 ID。
    /// </summary>
    public interface IGenerationSink
    {
        void Advise(ContentGeneration generation);
    }

    /// <summary>
    /// 内容服务端口：用可注入 IContentService 取代静态所有权。
    /// Dispose 同步释放句柄与在途加载，必须幂等；ShutdownAsync 复用同步清理并可追加有界善后。
    /// </summary>
    public interface IContentService : System.IDisposable
    {
        /// <summary>初始化（幂等）。</summary>
        UniTask InitializeAsync(CancellationToken ct = default);

        /// <summary>内容服务是否已就绪（初始化成功后为真；关闭后为假）。</summary>
        bool IsInitialized { get; }

        /// <summary>获取资源租约（引用计数 +1；失败抛含 location 的异常；ct 取消贯穿加载）。
        /// <paramref name="generation"/> 固定本次获取的**内容代次**（加载/缓存键包含代次——
        /// 默认 = 当前代；旧 Scope 应显式携带自己的代次，不从全局 Current 混取新内容）。</summary>
        UniTask<AssetLease<T>> AcquireAsync<T>(string location, ContentGeneration generation = default, CancellationToken ct = default) where T : class;

        /// <summary>
        /// 按 tag 列出内容路径（如 "ui" → 全部 UI 资产路径）。
        /// </summary>
        IReadOnlyList<string> ListAssetPathsByTag(string tag);

        /// <summary>优雅关闭：释放全部剩余租约与缓存（幂等）。</summary>
        UniTask ShutdownAsync(CancellationToken ct = default);
    }
}
