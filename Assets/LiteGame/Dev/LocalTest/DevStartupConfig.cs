#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using LiteGame.App.Contracts.BattleLifecycle;
using UnityEngine;

using LiteGame.Dev.Cheats;

namespace LiteGame.Dev.LocalTest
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

    /// <summary>挂在 GameEntry 所在对象，由开发装配注入会话。</summary>
    public sealed class DevStartupConfig : MonoBehaviour
    {
        [Header("本地测试启动")]
        [Tooltip("启动时进入本地测试会话。")]
        public bool DirectToTraining;
        public DevLocalTestConfig LocalTest;
        public DevLocalCheatConfig LocalCheats;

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
        [Tooltip("启动即隐藏 DevHUD（勾选＝进游戏时 HUD 关着，运行中随时按 F1 开合）。开合状态不持久化：下次启动仍按本开关初值。")]
        public bool DevHudStartHidden;

        [Tooltip("首次运行（本机无折叠记忆）时默认展开的段；未勾选段默认折叠。运行中在 HUD 里折叠/展开会持久化并覆盖本设置；GM「联机诊断」页可一键按此重排。")]
        public DevHudSectionFlags DevHudDefaultExpanded = DefaultDevHudExpanded;

        /// <summary>DevHud 初始展开集（场景无本组件时套出厂默认）。</summary>
        public static DevHudSectionFlags ResolveDevHudDefaultExpanded()
        {
            var config = UnityEngine.Object.FindAnyObjectByType<DevStartupConfig>(FindObjectsInactive.Include);
            return config != null ? config.DevHudDefaultExpanded : DefaultDevHudExpanded;
        }

        /// <summary>DevHud 启动可见性（场景无本组件＝按旧口径显示）。</summary>
        public static bool ResolveDevHudStartHidden()
        {
            var config = UnityEngine.Object.FindAnyObjectByType<DevStartupConfig>(FindObjectsInactive.Include);
            return config != null && config.DevHudStartHidden;
        }

        public bool TryBuildLocalRequest(out LocalBattleRequest request, out string error)
        {
            if (LocalTest != null)
                return LocalTest.TryBuildRequest(LocalCheats, out request, out error);

            request = default;
            error = "请为 Boot 宿主指定本地测试配置。";
            return false;
        }
    }
}
#endif
