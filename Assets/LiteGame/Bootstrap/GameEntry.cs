using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Hosting.Diagnostics;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Adapters.Unity.Async;



namespace LiteGame.Bootstrap
{
    /// <summary>
    /// 进程壳（AOT 侧，B1.5）：只做**场景入口 + 宿主生命周期 + 入口装载 + 错误面**。
    /// </summary>
    [DefaultExecutionOrder(-1000)]   // 引导件必须最先 Awake：FileSystem/Log 由本件经 ClientHost 建立，其余组件依赖这套基础设施
    public sealed class GameEntry : MonoBehaviour
    {
        private static bool _booted;   // 重复引导守卫（场景误含引导件时静默销毁新件；不持生命周期）

        /// <summary>编辑器静态清理（§6.1"清理静态兼容状态，支持关闭 Domain Reload 的编辑器场景"）：
        /// Domain-Reload-Off 时静态跨 Play 残留——_booted 不复位会把第二次 Play 的引导件当重复件静默销毁
        /// （引导死锁）。AppLifetime 已桥接 ClientHost.ResetForEditorReload；本类与 UI 动效时钟的静态在此复位。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForEditorReload()
        {
            _booted = false;
            global::LiteFramework.Services.UI.Anim.UIAnimationClock.ResetForEditorReload();
        }

        private ClientHost _host;
        private IClientEntry _entry;              // 产品入口（反射装载；本件只认 IClientEntry）
        private CancellationTokenSource _bootCts;
        private UniTask<bool> _hostInit;          // Awake 启动、Start 等待；失败已出错误面
        private bool _active;

        /// <summary>只读统计列表（DevHud 跨程序集拉取用）：**不是解析入口**，不含容器语义。</summary>
        public IReadOnlyList<IModuleStats> Stats => Entry?.Stats ?? Array.Empty<IModuleStats>();

        /// <summary>运行中的产品入口；宿主未运行或根作用域已取消时为 null。</summary>
        public IClientEntry Entry => _host != null && _host.State == HostState.Running
            && _host.RootScope != null && !_host.RootScope.Token.IsCancellationRequested ? _entry : null;

        /// <summary>装配报告（调试控制台/GM 读取面；未完成装配 = null，不是服务解析口）。</summary>
        public AssemblyReport AssemblyReport => _host?.AssemblyReport;

        private void Awake()
        {
            // 重复引导守卫（叠加加载场景时的真实隐患）：场景实例若误含 GameEntry，DontDestroyOnLoad + Awake
            // 会二次引导并覆盖静态设施——静默销毁重复件，保留首个引导。
            if (_booted)
            {
                Log.Warning($"检测到重复 GameEntry（场景 {gameObject.scene.name} 误含引导件）——已销毁，保留首个引导", LogTag.GameEntry);
                Destroy(gameObject);
                return;
            }
            _booted = true;
            _active = true;

            // ClientHost + 平台桥（AppLifetime 同 GameObject：接管 Pause/Focus/LowMemory/Quit 与退出善后）。
            _host = new ClientHost();
            gameObject.AddComponent<AppLifetime>().Bind(_host);

            _bootCts = new CancellationTokenSource();

            // 入口装载：产品组合根（LiteGame.ClientEntry）登记线性组合根；失败即冷启动错误面。
            try
            {
                _entry = ClientEntryLoader.Load();
                _entry.Configure(_host, gameObject);
            }
            catch (Exception ex)
            {
                Log.Error($"GameEntry 入口装载失败：{ex.Message}", LogTag.GameEntry);
                BootstrapErrorPresenter.Show(ex);
                _bootCts.Cancel();
                _active = false;
                _booted = false;          // 装载失败也必须允许下一场重新引导（否则错误态跨 Play 死锁）
                return;
            }

            // 跨场景存活（引导件被场景卸载销毁 = 泵停转 = 全局静默冻结）。
            DontDestroyOnLoad(gameObject);
            _hostInit = InitializeHostAsync(_bootCts.Token);
        }

        /// <summary>等待组合根完成构造与后绑定；失败进入确定错误态。</summary>
        private async UniTask<bool> InitializeHostAsync(CancellationToken ct)
        {
            try
            {
                await _host.InitializeAsync(ct);
                return true;
            }
            catch (OperationCanceledException)
            {
                // 引导取消：进入确定空闲态（Host 已回滚），不起流程。
                Log.Warning("GameEntry 引导被取消（Host 已回滚到确定状态）", LogTag.GameEntry);
                return false;
            }
            catch (Exception ex)
            {
                Log.Error($"GameEntry 引导失败：{ex.Message}", LogTag.GameEntry);
                BootstrapErrorPresenter.Show(ex);   // 分类展示（未标记 = Fatal）
                return false;
            }
        }

        /// <summary>Unity Start：宿主可能异步完成——等待初始化结果后再调用产品启动续体。</summary>
        private void Start()
        {
            if (!_active) return;
            StartEntryAsync(_bootCts.Token).ForgetLogged("GameEntry");
        }

        private async UniTask StartEntryAsync(CancellationToken ct)
        {
            if (!await _hostInit) return;
            try
            {
                await _entry.StartAsync(ct);
            }
            catch (OperationCanceledException) { /* 正常取消，静默 */ }
            catch (Exception ex)
            {
                Log.Error($"GameEntry 启动续体失败：{ex.Message}", LogTag.GameEntry);
                BootstrapErrorPresenter.Show(ex);
            }
        }

        private void Update()
        {
            if (!_active) return;
            _host?.Tick(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (!_active) return;                            // 重复引导件销毁前的最后一步不参与
            _bootCts?.Cancel();                              // 引导期残留异步取消（AppLifetime 负责完整关闭）
            _active = false;
            // 宿主关停后 UI 动效时钟必须清绑：静态残留会指向已销毁时钟，后续裸建 UIService
            // （PlayMode 夹具/工具）仍走 Manual 轨而无人泵 → 转场 2s 超时。
            global::LiteFramework.Services.UI.Anim.UIAnimationClock.ResetForEditorReload();
            _booted = false;                                 // 同一 Play 会话允许重新引导（测试/编辑器重建）
        }
    }
}
