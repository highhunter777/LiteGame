#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using UnityEngine;

namespace LiteGame.Battle.Dev.Session
{
    /// <summary>DevHud 内建段的身份位（启动布局选择用；每段一位，段定义侧逐一登记）。</summary>
    [Flags]
    public enum DevHudSectionFlags
    {
        None = 0,
        Errors = 1 << 0,
        NetDiag = 1 << 1,
        Perf = 1 << 2,
        Stats = 1 << 3,
        LogRecent = 1 << 4,
        DiagTrace = 1 << 5,
        LogSink = 1 << 6,
    }

    /// <summary>场景级开发启动配置与客户端测试选项初值。
    /// 时钟/事件旋钮见 <see cref="DebugRuntimeTuner"/>；运行期开发入口见 <see cref="DebugConsole"/>（F3）。
    /// 挂 GameEntry 同 GameObject，随 DontDestroyOnLoad 常驻。release 构建零残留（条件编译）。</summary>
    public sealed class DevStartupConfig : MonoBehaviour
    {
        [Header("开发落点（直入）")]
        [Tooltip("启动时跳过登录页，直连已独立启动的外部 RoomServer（Room-Test）。")]
        public bool DirectToTraining;

        /// <summary>DevHud 出厂默认展开集（精简四段：错误/联机诊断/性能/模块 Stats）。</summary>
        public const DevHudSectionFlags DefaultDevHudExpanded =
            DevHudSectionFlags.Errors | DevHudSectionFlags.NetDiag |
            DevHudSectionFlags.Perf | DevHudSectionFlags.Stats;

        [Header("客户端测试选项（进房时应用）")]
        [Tooltip("瞄准激光：进房初值；对局中可在 GM 面板现场开合")]
        public bool LaserSight = true;
        [Tooltip("伤害数字：进房初值；对局中可在 GM 面板现场开合")]
        public bool DamageNumbers = true;
        [Tooltip("爆头自动验证：替换输入源自动打爆头（进房初值；对局中可在 GM 面板现场开合）")]
        public bool AutoHeadshot;
        [Tooltip("爆头区域可视化：进房初值；对局中可在 GM 面板现场开合")]
        public bool DrawHeadshotDebug;

        [System.NonSerialized, HideInInspector]
        public bool BotFrozen;

        [Header("DevHUD 初始布局")]
        [Tooltip("首次运行（本机无折叠记忆）时默认展开的段；未勾选段默认折叠。运行中在 HUD 里折叠/展开会持久化并覆盖本设置；GM「联机诊断」页可一键按此重排。")]
        public DevHudSectionFlags DevHudDefaultExpanded = DefaultDevHudExpanded;

        /// <summary>直入训练场开关的全局读点（流程层不认识本组件）。</summary>
        public static bool DirectToTrainingEnabled;

        /// <summary>DevHud 初始展开集（场景无本组件时套出厂默认）。</summary>
        public static DevHudSectionFlags ResolveDevHudDefaultExpanded()
        {
            var config = UnityEngine.Object.FindAnyObjectByType<DevStartupConfig>(FindObjectsInactive.Include);
            return config != null ? config.DevHudDefaultExpanded : DefaultDevHudExpanded;
        }

        /// <summary>进入 Room-Test 前应用客户端选项。场景无配置时使用选项表默认值。</summary>
        public static void ApplySnapshotOrDefaults()
        {
            var config = UnityEngine.Object.FindAnyObjectByType<DevStartupConfig>(FindObjectsInactive.Include);
            if (config == null)
            {
                foreach (TestModeOptions.Info option in TestModeOptions.Client)
                    TestModeOptions.Set(option.Id, option.Default);
            }
            else
            {
                TestModeOptions.Set(TestModeOptions.Id.LaserSight, config.LaserSight);
                TestModeOptions.Set(TestModeOptions.Id.DamageNumbers, config.DamageNumbers);
                TestModeOptions.Set(TestModeOptions.Id.AutoHeadshot, config.AutoHeadshot);
                TestModeOptions.Set(TestModeOptions.Id.DrawHeadshotDebug, config.DrawHeadshotDebug);
            }
            TestModeRuntime.Current.Active = true;
        }

        private void Awake() => PublishSwitches();

        private void Update() => PublishSwitches();

        private void PublishSwitches()
        {
            DirectToTrainingEnabled = DirectToTraining;
        }
    }
}
#endif
