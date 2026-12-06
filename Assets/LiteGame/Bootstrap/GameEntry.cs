using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Recovery;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Bootstrap
{
    /// <summary>
    /// 极薄 AOT 引导壳：防重入 → 先执行 YooAsset 原生热更 → 装载最新热更 DLL → 移交内容服务并启动 IGameApp，
    /// 同时提供 3s 有界退出桥与实时进度遮罩。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameEntry : MonoBehaviour
    {
        public const int GracefulShutdownMaxMs = 3000;
        private const float ProgressDelaySeconds = 0.25f;

        private static bool _booted;

        private IGameApp _app;
        private YooAssetContentService _pendingContent;
        private bool _quitting;
        private bool _quitApproved;
        private float? _showProgressAt;
        private float _lastProgress;
        private GameObject _progressOverlay;
        private Text _progressLabel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForEditorReload() => _booted = false;

        /// <summary>运行中的产品应用实例（未启动完成或已关闭时为 null）。</summary>
        public IGameApp App => _app is { IsRunning: true } ? _app : null;

        public IReadOnlyList<IModuleStats> Stats => App?.Stats ?? Array.Empty<IModuleStats>();

        public IReadOnlyList<string> BootSteps => App?.BootSteps ?? Array.Empty<string>();

        private void Awake()
        {
            if (_booted)
            {
                Log.Warning($"检测到重复 GameEntry（场景 {gameObject.scene.name}）", LogTag.GameEntry);
                Destroy(gameObject);
                return;
            }

            _booted = true;
            Log.SetHelper(new UnityLogHelper());
            DontDestroyOnLoad(gameObject);

            _showProgressAt = Time.realtimeSinceStartup + ProgressDelaySeconds;
            BootAsync(destroyCancellationToken).ForgetLogged(nameof(GameEntry));
        }

        private void OnEnable() => Application.wantsToQuit += OnWantsToQuit;
        private void OnDisable() => Application.wantsToQuit -= OnWantsToQuit;

        private async UniTask BootAsync(CancellationToken destroyed)
        {
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(destroyed, Application.exitCancellationToken);
            CancellationToken ct = startup.Token;
            string phase = "更新资源与代码包";
            try
            {
                ct.ThrowIfCancellationRequested();
                OnProgress(0.05f);

                // 1. AOT 阶段先执行 YooAsset 原生更新（资源 + Luban 表 + Hot DLL 三合一）
                var content = new YooAssetContentService();
                _pendingContent = content;
                YooAssetRemoteOptions remote = ReadCdnOptions();
                await content.InitializeAsync(remote, ct);
                ct.ThrowIfCancellationRequested();
                OnProgress(0.40f);

                // 2. 从刚更新完的 YooAsset 装载最新热更 DLL（无远端代码包时自动回落内置槽）
                phase = "装载产品入口";
                IGameApp app = await ClientEntryLoader.LoadAsync(content, ct);
                ct.ThrowIfCancellationRequested();
                OnProgress(0.50f);

                // 3. 移交内容服务所有权并启动 Hot 运行时
                phase = "启动客户端";
                _app = app;
                _pendingContent = null;
                var scaledProgress = new Progress<float>(p => OnProgress(0.50f + Mathf.Clamp01(p) * 0.50f));
                await app.StartAsync(gameObject, content, scaledProgress, ct);
                ct.ThrowIfCancellationRequested();

                Log.Info($"[BootstrapReady] client startup complete (steps={app.BootSteps.Count}, stats={app.Stats.Count})", LogTag.Bootstrap);
            }
            catch (Exception error)
            {
                bool stopping = _quitting || ct.IsCancellationRequested
                    || (error is OperationCanceledException canceled && canceled.CancellationToken.IsCancellationRequested);

                ReleasePendingContent();
                _app?.ForceDispose();
                if (!stopping)
                    BootstrapErrorPresenter.Show($"{phase}失败：{error.Message}", ErrorRecoveryService.Classify(error));
            }
            finally
            {
                HideProgressOverlay(destroyed);
            }
        }

        private static YooAssetRemoteOptions ReadCdnOptions()
        {
            string baked = new DeployBake().ReadArgs();
            string[] bakedTokens = string.IsNullOrWhiteSpace(baked)
                ? Array.Empty<string>()
                : baked.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string[] cli = Environment.GetCommandLineArgs() ?? Array.Empty<string>();

            var merged = new string[bakedTokens.Length + cli.Length];
            bakedTokens.CopyTo(merged, 0);
            cli.CopyTo(merged, bakedTokens.Length);

            string baseUrl = "";
            string fallbackUrl = "";
            int timeoutSeconds = 30;
            for (int i = 0; i < merged.Length; i++)
            {
                string arg = merged[i];
                if (string.IsNullOrEmpty(arg) || arg[0] != '-') continue;
                string key = arg.TrimStart('-');
                string value = null;
                int eq = key.IndexOf('=');
                if (eq >= 0)
                {
                    value = key.Substring(eq + 1);
                    key = key.Substring(0, eq);
                }
                else if (i + 1 < merged.Length && !merged[i + 1].StartsWith("-"))
                {
                    value = merged[++i];
                }
                if (string.IsNullOrEmpty(value)) continue;

                if (string.Equals(key, "content.url", StringComparison.OrdinalIgnoreCase))
                    baseUrl = value.TrimEnd('/');
                else if (string.Equals(key, "content.fallback", StringComparison.OrdinalIgnoreCase))
                    fallbackUrl = value.TrimEnd('/');
                else if (string.Equals(key, "content.timeout", StringComparison.OrdinalIgnoreCase)
                         && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sec) && sec >= 1)
                    timeoutSeconds = sec;
            }
            return new YooAssetRemoteOptions(baseUrl, fallbackUrl, timeoutSeconds);
        }

        private void OnProgress(float value)
        {
            _lastProgress = Mathf.Clamp01(value);
            if (_progressLabel != null)
                _progressLabel.text = $"Starting… {Mathf.RoundToInt(_lastProgress * 100f)}%";
        }

        private void Update()
        {
            if (_showProgressAt is float deadline && Time.realtimeSinceStartup >= deadline)
            {
                _showProgressAt = null;
                _progressLabel = BootstrapErrorPresenter.CreateOverlay("BootstrapProgress", out _progressOverlay, transform);
                _progressOverlay.GetComponent<Canvas>().sortingOrder = short.MaxValue;
                _progressLabel.raycastTarget = false;
                _progressLabel.fontSize = 26;
                OnProgress(_lastProgress);
            }

            if (!_quitting)
                _app?.Tick(Time.unscaledDeltaTime);
        }

        private bool OnWantsToQuit()
        {
            if (_quitApproved || (_app == null && _pendingContent == null) || Application.isEditor) return true;
            if (_quitting) return false;
            _quitting = true;
            ApproveAfterShutdownAsync().ForgetLogged(nameof(GameEntry));
            return false;
        }

        private async UniTask ApproveAfterShutdownAsync()
        {
            await RunGracefulShutdownAsync();
            _quitApproved = true;
            Application.Quit();
        }

        public void OnApplicationQuit()
        {
            if ((_app == null && _pendingContent == null) || _quitting) return;
            _quitting = true;
            ReleasePendingContent();
            _app?.ForceDispose();
        }

        private void OnDestroy()
        {
            if ((_app != null || _pendingContent != null) && !_quitting)
            {
                _quitting = true;
                ReleasePendingContent();
                if (_app != null)
                {
                    UniTask flow = RunGracefulShutdownAsync();
                    if (!flow.GetAwaiter().IsCompleted)
                    {
                        Log.Warning("宿主销毁时异步关闭未完成，强制释放应用资源", LogTag.Bootstrap);
                        _app.ForceDispose();
                    }
                }
            }

            if (_app != null || _pendingContent != null || _booted) ResetForEditorReload();
        }

        private async UniTask RunGracefulShutdownAsync()
        {
            ReleasePendingContent();
            if (_app == null) return;
            using var timeoutCts = new CancellationTokenSource();
            UniTask shutdown = ShutdownSafeAsync(_app);
            UniTask timeout = UniTask.Delay(
                TimeSpan.FromMilliseconds(GracefulShutdownMaxMs),
                DelayType.UnscaledDeltaTime,
                PlayerLoopTiming.Update,
                timeoutCts.Token);

            if (await UniTask.WhenAny(shutdown, timeout) == 1)
            {
                Log.Warning($"优雅关闭超过 {GracefulShutdownMaxMs}ms，强制释放应用资源", LogTag.Bootstrap);
                _app.ForceDispose();
            }

            timeoutCts.Cancel();
        }

        private static async UniTask ShutdownSafeAsync(IGameApp app)
        {
            try { await app.ShutdownAsync(default); }
            catch (Exception ex) { Log.Error(ex, "应用优雅关闭异常", LogTag.Bootstrap); }
        }

        private void ReleasePendingContent()
        {
            YooAssetContentService pending = _pendingContent;
            _pendingContent = null;
            try { pending?.Dispose(); }
            catch { /* 强制释放不抛 */ }
        }

        private void HideProgressOverlay(CancellationToken destroyed)
        {
            _showProgressAt = null;
            _progressLabel = null;
            GameObject overlay = _progressOverlay;
            _progressOverlay = null;
            if (overlay != null && !destroyed.IsCancellationRequested)
            {
                overlay.SetActive(false);
                Destroy(overlay);
            }
        }
    }
}
