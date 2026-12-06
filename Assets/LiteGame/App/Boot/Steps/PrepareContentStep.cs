using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.Errors;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Boot;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.IO;
using LiteFramework.Services.Scene;
using LiteGame.Battle.World.View.Presentation;
using UnityEngine.U2D;

namespace LiteGame.App.Boot.Steps
{
    /// <summary>步骤 2：接管 AOT 阶段已更新的 YooAsset 内容服务（或按需自建），初始化并校验入口资源。</summary>
    internal sealed class PrepareContentStep : IBootStep
    {
        private const string AtlasDirectory = "Assets/ShareResource/UI/Atlases";
        private static readonly string[] PreloadAtlases =
        {
            "Atlas_UI_Common",
            "Atlas_UI_Weapons",
            "Atlas_UI_BattleScope",
        };

        private readonly BootContext _ctx;

        public PrepareContentStep(BootContext ctx) => _ctx = ctx;

        public string Name => "Content";
        public float Weight => 0.35f;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            IContentService content;
            ISceneService scenes;
            if (_ctx.PreinitializedContent is YooAssetContentService preinitYoo)
            {
                content = preinitYoo;
                scenes = new SceneService(preinitYoo);
            }
            else
            {
                IFileStore files = _ctx.Infrastructure.Files;
                (content, scenes) = _ctx.CreateContent(files);
            }

            _ctx.Content = content;
            _ctx.Scenes = scenes;
            _ctx.CacheMaintenance = content as IContentCacheMaintenance;
            _ctx.ContentPackageVersion = content is YooAssetContentService yooVer ? yooVer.PackageVersion : string.Empty;

            // ShutdownStack 严格逆序释放：先入 Content、后入 Scenes，退出时保证先释放场景再关内容服务。
            _ctx.Shutdown.OwnAsync(content.ShutdownAsync, content.Dispose);
            _ctx.Shutdown.Own(scenes.ReleaseAll);

            MetaEntryConfig deploy = _ctx.Deploy;
            var remote = deploy != null && deploy.HasCdn
                ? new YooAssetRemoteOptions(deploy.ContentUrl, deploy.ContentFallbackUrl, deploy.ContentTimeoutSeconds)
                : default;

            if (content is YooAssetContentService yoo)
                await yoo.InitializeAsync(remote, ct);
            else
                await content.InitializeAsync(ct);

            ct.ThrowIfCancellationRequested();
            _ctx.ContentPackageVersion = content is YooAssetContentService yooAfter ? yooAfter.PackageVersion : string.Empty;

            if (content is IContentLocationCatalog catalog && !catalog.IsLocationValid(BattleViewPaths.DefaultEntityPrefab))
            {
                throw new ClientErrorException(ErrorKind.Recoverable,
                    $"入口资源检查失败：清单缺少 {BattleViewPaths.DefaultEntityPrefab}");
            }

            await BindSpriteAtlasesAsync(content, ct);

            Log.Info($"[Content] ready version={(string.IsNullOrEmpty(_ctx.ContentPackageVersion) ? "builtin" : _ctx.ContentPackageVersion)}", LogTag.Content);
        }

        /// <summary>
        /// 绑定 Unity <see cref="SpriteAtlasManager.atlasRequested"/> 到当前内容服务并预热核心 UI 图集，
        /// 避免打包后 SpriteAtlas 在 AssetBundle 中因无人响应请求而显示白方块。
        /// </summary>
        private async UniTask BindSpriteAtlasesAsync(IContentService content, CancellationToken ct)
        {
            var leases = new Dictionary<string, AssetLease<SpriteAtlas>>(StringComparer.Ordinal);
            var catalog = content as IContentLocationCatalog;
            bool disposed = false;

            async UniTask<SpriteAtlas> LoadAtlasAsync(string tag, CancellationToken token)
            {
                if (disposed || string.IsNullOrEmpty(tag)) return null;
                if (leases.TryGetValue(tag, out AssetLease<SpriteAtlas> cached) && cached != null && cached.Asset != null)
                    return cached.Asset;

                string location = $"{AtlasDirectory}/{tag}.spriteatlas";
                if (catalog != null && !catalog.IsLocationValid(location))
                    return null;

                try
                {
                    AssetLease<SpriteAtlas> lease = await content.AcquireAsync<SpriteAtlas>(location, ct: token);
                    if (disposed || lease == null || lease.Asset == null)
                    {
                        lease?.Dispose();
                        return null;
                    }
                    if (leases.ContainsKey(tag))
                    {
                        lease.Dispose();
                        return leases[tag].Asset;
                    }
                    leases[tag] = lease;
                    return lease.Asset;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                catch (Exception ex)
                {
                    Log.Warning($"[Content] SpriteAtlas 装载失败 tag={tag}: {ex.Message}", LogTag.Content);
                    return null;
                }
            }

            void OnAtlasRequested(string tag, Action<SpriteAtlas> callback)
            {
                if (disposed || callback == null) return;
                if (leases.TryGetValue(tag, out AssetLease<SpriteAtlas> cached) && cached != null && cached.Asset != null)
                {
                    callback(cached.Asset);
                    return;
                }
                ResolveDeferredAsync(tag, callback).Forget();
            }

            async UniTaskVoid ResolveDeferredAsync(string tag, Action<SpriteAtlas> callback)
            {
                SpriteAtlas atlas = await LoadAtlasAsync(tag, CancellationToken.None);
                if (!disposed && atlas != null)
                    callback(atlas);
            }

            SpriteAtlasManager.atlasRequested += OnAtlasRequested;
            _ctx.Shutdown.Own(() =>
            {
                disposed = true;
                SpriteAtlasManager.atlasRequested -= OnAtlasRequested;
                foreach (AssetLease<SpriteAtlas> lease in leases.Values)
                    lease?.Dispose();
                leases.Clear();
            });

            for (int i = 0; i < PreloadAtlases.Length; i++)
                await LoadAtlasAsync(PreloadAtlases[i], ct);
        }
    }
}
