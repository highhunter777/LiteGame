using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity.Async;
using LiteFramework.Adapters.Unity.Logging;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Hosting.Diagnostics;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Hosting.Recovery;

using UnityEngine;

namespace LiteGame.Bootstrap
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameEntry : MonoBehaviour
    {
        private const float ProgressDelaySeconds = 0.25f;
        private static bool _booted;

        private ClientHost _host;
        private IClientEntry _entry;
        private float? _showProgressAt;
        private GameObject _progress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForEditorReload()
        {
            _booted = false;

        }

        public IReadOnlyList<IModuleStats> Stats => Entry?.Stats ?? Array.Empty<IModuleStats>();

        /// <summary>首屏交接完成且宿主根作用域仍运行时提供产品入口。</summary>
        public IClientEntry Entry => _host?.State == HostState.Running
            && _host.RootScope?.Token.IsCancellationRequested == false ? _entry : null;

        public AssemblyReport AssemblyReport => _host?.AssemblyReport;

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
            _host = new ClientHost();
            gameObject.AddComponent<AppLifetime>().Bind(_host);
            DontDestroyOnLoad(gameObject);

            _showProgressAt = Time.realtimeSinceStartup + ProgressDelaySeconds;
            BootAsync(destroyCancellationToken).ForgetLogged(nameof(GameEntry));
        }

        private async UniTask BootAsync(CancellationToken destroyed)
        {
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(destroyed, Application.exitCancellationToken);
            var ct = startup.Token;
            string step = "装载产品入口";
            try
            {
                ct.ThrowIfCancellationRequested();
                // AOT 通过反射装载入口，在宿主初始化前登记产品组合根。
                var entry = ClientEntryLoader.Load();
                entry.Configure(_host, gameObject);

                step = "装配客户端";
                await _host.InitializeAsync(ct);

                step = "打开首屏并启动运行期";
                using var rootStop = _host.RootScope.Token.Register(startup.Cancel);
                // StartAsync 依赖 Update 已经驱动宿主帧泵。
                await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, ct);
                await entry.StartAsync(ct);
                ct.ThrowIfCancellationRequested();
                _entry = entry;
                Log.Info("[BootstrapReady] client startup complete", LogTag.Bootstrap);
            }
            catch (Exception error)
            {
                var state = _host.State;
                // 初始化失败也会取消根。根取消要和已取消的异常令牌一起判断，装配可抛出链接令牌。
                bool stopping = ct.IsCancellationRequested || state == HostState.ShuttingDown
                    || (error is OperationCanceledException canceled && canceled.CancellationToken.IsCancellationRequested
                        && _host.RootScope?.Token.IsCancellationRequested == true);

                if (state is not (HostState.ShuttingDown or HostState.Closed))
                    _host.ForceReleaseRoot();
                if (!stopping)
                    BootstrapErrorPresenter.Show($"{step}失败：{error.Message}", ErrorRecoveryService.Classify(error));
            }
            finally
            {
                _showProgressAt = null;
                var progress = _progress;
                _progress = null;
                // 销毁续体可能在 OnDestroy 内恢复，此时子遮罩随父物体清理。
                if (progress != null && !destroyed.IsCancellationRequested)
                {
                    progress.SetActive(false);
                    Destroy(progress);
                }
            }
        }

        private void Update()
        {
            if (_showProgressAt is float deadline && Time.realtimeSinceStartup >= deadline)
            {
                _showProgressAt = null;
                var label = BootstrapErrorPresenter.CreateOverlay("BootstrapProgress", out _progress, transform);
                _progress.GetComponent<Canvas>().sortingOrder = short.MaxValue;
                label.raycastTarget = false;
                label.fontSize = 26;
                label.text = "Starting…";
            }

            _host?.Tick(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (_host != null)
                ResetForEditorReload();
        }
    }
}
