using System;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Serialization;
using LiteFramework.Hosting.Identity;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Candidate;
using LiteFramework.Services.Content.Candidate.Http;
using LiteFramework.Services.Content.Config;
using LiteFramework.Services.Content.Health;
using LiteFramework.Services.Content.Health.Space;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteGame.App.Content.Config;
using LiteGame.Bootstrap.Content;

namespace LiteGame.App.Content
{
    internal static class ContentPatchAssembly
    {
        internal static PatchRunner CreateRunner(IFileStore files, IJsonCodec json, IdentityContext identity,
            IContentService content, AssetsHealthProbe entryAssets, ActivationTransactionStore activation,
            ContentCdnConfig deploy)
        {
            if (content is not IGenerationSink generationSink)
                throw new InvalidOperationException("内容服务必须实现 IGenerationSink（代次推进端口）");
            if (content is not IContentCandidateRuntime candidateRuntime)
                throw new InvalidOperationException("内容服务必须实现 IContentCandidateRuntime（候选初始化端口）");

            string candidateRoot = ReleaseLayout.CandidateRootRelative;
            Func<string, ICandidateFetcher> fetcherFactory;
            ICandidateProvider provider;
            Func<ReleaseManifest, DownloadPlan> planFactory;
            if (deploy.HasCdn)
            {
                var source = new DownloadSource("cdn", deploy.BaseUrl);
                fetcherFactory = root => new HttpCandidateFetcher(root, deploy.TimeoutSeconds, files);
                provider = new HttpCandidateProvider(deploy.BaseUrl, deploy.OfferPath, json, deploy.TimeoutSeconds);
                planFactory = manifest => new DownloadPlan(manifest, new[] { source });
                Log.Info($"内容通道：CDN {deploy.BaseUrl}（信封 {deploy.OfferPath}）", LogTag.Content);
            }
            else
            {
                fetcherFactory = root => new LocalDirectoryCandidateFetcher(root, files, sourceRoot: candidateRoot);
                provider = new FileSystemCandidateProvider(json, files: files);
                planFactory = null;
                Log.Info("内容通道：本地信封（未配置 CDN）", LogTag.Content);
            }

            var trustedKeys = new TrustedKeyStore();
            int anchors = ContentTrustAnchors.ApplyTo(trustedKeys);                  // 锚点已 provisioning
            Log.Info($"内容信任锚：{anchors} 个（keyId → 验签器；未登记/已撤销 → 拒）", LogTag.Content);

            var storage = new ReleaseCandidateStorage(candidateRoot, files, activation, fetcherFactory);
            var coordinator = new PatchCoordinator(
                activation,
                storage,
                // 空间预检探**内容将写入的卷**——候选根即写入目标（FileSystem 相对路径，
                // 卷归属与 RootPath 同卷：RootPath = Application.persistentDataPath）。
                new WriteProbeDiskSpaceProbe(candidateRoot, files: files),
                storage,
                new ReleaseCandidateHealthCheck(storage, root => new CompositeHealthCheck(
                    new CandidateConfigHealthProbe(root, ReleaseLayout.ConfigPaths, json, files),
                    new ConfigCandidateHealthProbe(files, root),
                    new CodeAssembliesHealthProbe(root, ReleaseLayout.CodeAssemblies, files),
                    entryAssets)),
                new ContentActivator(content, candidateRuntime, storage.RootFor),
                generationSink);                                                 // 确认/回退时推进加载代次

            return new PatchRunner(
                provider,
                identity.CreatePlayerCapabilities(),
                activation,
                coordinator,
                trustedKeys.AsResolver(),                                        // keyId → 验签器；未登记/已撤销 → null → 拒（§6）
                budget: null,
                planFactory: planFactory);
        }
    }
}
