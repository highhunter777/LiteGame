using LiteGame.Battle.World.View.Presentation;
using LiteGame.App.Contracts.Diagnostics;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Errors;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Serialization;
using LiteFramework.Hosting.Identity;
using LiteFramework.Hosting.Recovery;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Config;
using LiteFramework.Services.Content.Health;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteFramework.Services.Scene;
using LiteGame.App.Content.Config;
using UnityEngine.Networking;

namespace LiteGame.App.Content
{
    /// <summary>Owns content and its scene handles. Scenes must release before content in both shutdown paths.</summary>
    internal sealed class ClientContent : IDisposable
    {
        private readonly AssetsHealthProbe _entryAssets;
        private PatchRunner _patch;
        private bool _hasCdn;
        private bool _disposed;

        internal ClientContent(IContentService service, ISceneService scenes)
        {
            Service = service ?? throw new ArgumentNullException(nameof(service));
            Scenes = scenes ?? throw new ArgumentNullException(nameof(scenes));
            _entryAssets = new AssetsHealthProbe(Service, new[] { BattleViewPaths.DefaultEntityPrefab });
        }

        internal IContentService Service { get; }
        internal ISceneService Scenes { get; private set; }
        internal ActivationTransactionStore Activation { get; private set; }

        internal void Build(DeployBake deployBake, IFileStore files, IJsonCodec json, IdentityContext identity)
        {
            Activation = new ActivationTransactionStore(new FileActivationRecordIO(files: files));
            ContentCdnConfig deploy = ContentDeployConfig.Load(Environment.GetCommandLineArgs(), deployBake.ReadArgs());
            _hasCdn = deploy.HasCdn;
            _patch = ContentPatchAssembly.CreateRunner(files, json, identity,
                Service, _entryAssets, Activation, deploy);
        }

        internal async UniTask PrepareAsync(CancellationToken ct)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ClientContent));
            if (_patch == null) throw new InvalidOperationException("内容事务未装配");

            try
            {
                RecoveryPolicy policy = RecoveryPolicy.Default;
                bool allFailuresWereTransientCdn = true;
                bool useLocalFallback = false;
                for (int attempt = 1; ; attempt++)
                {
                    ErrorKind failureKind;
                    string failureMessage;
                    try
                    {
                        PatchRunResult result = await _patch.RunAsync(ct);
                        ct.ThrowIfCancellationRequested();
                        Log.Info($"内容事务：phase={result.FinalPhase} {result}", GameLogTags.Patch);
                        if (result.Succeeded || result.NoWork) break;
                        if (result.Detail != null)
                            throw new ClientErrorException(ErrorKind.Recoverable,
                                $"内容事务失败留档未落盘（{result.FinalPhase}）：{result.Failure} {result.Detail}");

                        failureKind = ClassifyPatchFailure(result);
                        failureMessage = $"内容更新失败（{result.FinalPhase}）：{result.Failure}";
                    }
                    catch (InvalidOperationException ex) when (_hasCdn &&
                        ex.InnerException is UnityWebRequestException request && IsTransientCdnOfferFailure(request))
                    {
                        ct.ThrowIfCancellationRequested();
                        failureKind = ErrorKind.Transient;
                        failureMessage = $"CDN 候选信封暂不可达（HTTP {request.ResponseCode}）";
                    }

                    allFailuresWereTransientCdn &= failureKind == ErrorKind.Transient;
                    bool retriesExhausted = attempt > policy.MaxAttempts;
                    if (retriesExhausted && allFailuresWereTransientCdn)
                    {
                        useLocalFallback = true;
                        break;
                    }

                    if (retriesExhausted || failureKind is not (ErrorKind.Transient or ErrorKind.Recoverable))
                        throw new ClientErrorException(failureKind, failureMessage);

                    await UniTask.Delay(policy.DelayFor(attempt), DelayType.UnscaledDeltaTime,
                        cancellationToken: ct);
                }

                await Service.InitializeAsync(ct);
                string problem = await _entryAssets.CheckAsync(null, ct);
                ct.ThrowIfCancellationRequested();
                if (problem != null || (useLocalFallback && _entryAssets.LastChecked == 0))
                    throw new ClientErrorException(ErrorKind.Recoverable,
                        $"入口资源检查失败（{_entryAssets.Name}）：{problem ?? "本地清单缺少入口资源"}");

                Log.Info($"[Content] entry-assets ok probe={_entryAssets.Name} checked={_entryAssets.LastChecked} skipped={_entryAssets.LastSkipped}", LogTag.Content);
                if (useLocalFallback)
                    Log.Warning("CDN 暂不可达，使用校验通过的已确认或内置内容", GameLogTags.Patch);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && !ErrorClassification.IsCancellation(ex))
            {
                try { Activation.RecordFailure($"内容准备失败：{ex.Message}"); }
                catch (Exception persistEx)
                {
                    Log.Error($"内容失败留档未落盘：{persistEx.Message}", GameLogTags.Patch);
                }
                throw;
            }
        }

        private ErrorKind ClassifyPatchFailure(PatchRunResult result)
        {
            if (result.Failure.Kind == DownloadFailureKind.DigestMismatch) return ErrorKind.Security;
            if (_hasCdn && result.FinalPhase == PatchPhase.Fetching && result.Failure.IsTransient)
                return ErrorKind.Transient;
            if (result.FinalPhase != PatchPhase.Recovering) return ErrorKind.Recoverable;

            return _patch.LastRejectReason switch
            {
                ReleaseRejectReason.UnknownOrRevokedKey or ReleaseRejectReason.BadSignature or
                    ReleaseRejectReason.Expired or ReleaseRejectReason.Revoked or
                    ReleaseRejectReason.RevisionRollback => ErrorKind.Security,
                ReleaseRejectReason.UnsupportedSchema or ReleaseRejectReason.PlatformMismatch or
                    ReleaseRejectReason.IncompatiblePlayer or ReleaseRejectReason.UnsupportedEffectWindow => ErrorKind.Compatibility,
                _ => ErrorKind.Recoverable,
            };
        }

        private static bool IsTransientCdnOfferFailure(UnityWebRequestException request)
            => request.Result == UnityWebRequest.Result.ConnectionError
                || request.ResponseCode is 408 or 429 or >= 500 and <= 599;

        internal UniTask ShutdownAsync(CancellationToken ct)
        {
            ReleaseScenes();
            return Service.ShutdownAsync(ct);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { ReleaseScenes(); }
            finally { Service.Dispose(); }
        }

        private void ReleaseScenes()
        {
            var scenes = Scenes;
            Scenes = null;
            scenes?.ReleaseAll();
        }
    }
}
