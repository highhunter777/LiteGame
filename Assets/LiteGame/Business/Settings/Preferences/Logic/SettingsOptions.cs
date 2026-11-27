using LiteFramework;
using LiteFramework.Core.Event;
using System;
using LiteGame.Bootstrap.Config;
using System.Collections.Generic;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;

namespace LiteGame.Business.Settings.Preferences.Logic
{
    /// <summary>
    /// 控制设置的值域（视角手感），单源。
    /// </summary>
    public static class ControlOptions
    {
        public const float MinLookSensitivity = 0.2f;
        public const float MaxLookSensitivity = 3f;
        public const float DefaultLookSensitivity = 1f;

        public const float MinAdsSensitivity = 0.5f;
        public const float MaxAdsSensitivity = 1.5f;
        public const float DefaultAdsSensitivity = 1f;

        /// <summary>开镜方式：0 = 长按开镜，1 = 点按切换开镜。</summary>
        public const int AdsModeHold = 0;
        public const int AdsModeToggle = 1;
        public const int DefaultAdsMode = AdsModeHold;

        /// <summary>越肩视角：0 = 右肩，1 = 左肩。</summary>
        public const int ShoulderRight = 0;
        public const int ShoulderLeft = 1;
        public const int DefaultShoulderSide = ShoulderRight;

        public static float ClampLookSensitivity(float value)
            => float.IsNaN(value) ? DefaultLookSensitivity : System.Math.Clamp(value, MinLookSensitivity, MaxLookSensitivity);

        public static float ClampAdsSensitivity(float value)
            => float.IsNaN(value) ? DefaultAdsSensitivity : System.Math.Clamp(value, MinAdsSensitivity, MaxAdsSensitivity);

        public static int SnapAdsMode(int value)
            => value == AdsModeToggle ? AdsModeToggle : AdsModeHold;

        public static int SnapShoulderSide(int value)
            => value == ShoulderLeft ? ShoulderLeft : ShoulderRight;
    }

    /// <summary>
    /// 显示设置的值域与换算（显示模式 / 垂直同步 / 窗口尺寸 / 分辨率字符串），单源。
    /// </summary>
    public static class DisplayOptions
    {
        /// <summary>显示模式：独占全屏。</summary>
        public const int ModeExclusiveFullscreen = 0;
        /// <summary>显示模式：无边框全屏（窗口化全屏，Alt+Tab 友好——桌面默认）。</summary>
        public const int ModeBorderless = 1;
        /// <summary>显示模式：窗口。</summary>
        public const int ModeWindowed = 2;

        public const int DefaultMode = ModeBorderless;

        /// <summary>垂直同步：跟随画质档位内置值。</summary>
        public const int VSyncFollowPreset = -1;
        public const int VSyncOff = 0;
        public const int VSyncOn = 1;

        /// <summary>窗口模式默认尺寸（分辨率未指定时使用）。</summary>
        public const int WindowWidth = 1280;
        public const int WindowHeight = 720;

        public static bool IsMode(int value) => value >= ModeExclusiveFullscreen && value <= ModeWindowed;
        public static bool IsVSync(int value) => value >= VSyncFollowPreset && value <= VSyncOn;

        public static int SnapMode(int value) => IsMode(value) ? value : DefaultMode;
        public static int SnapVSync(int value) => IsVSync(value) ? value : VSyncFollowPreset;

        /// <summary>解析 <c>"1920x1080"</c>（大小写不敏感，允许 <c>×</c> 与空白）；空串＝未指定。</summary>
        public static bool TryParseResolution(string text, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string normalized = text.Trim().Replace("×", "x").Replace(" ", string.Empty).ToLowerInvariant();
            int separator = normalized.IndexOf('x');
            if (separator <= 0 || separator >= normalized.Length - 1) return false;
            return int.TryParse(normalized.Substring(0, separator), out width)
                && int.TryParse(normalized.Substring(separator + 1), out height)
                && width > 0 && height > 0;
        }

        /// <summary>宽高 → 存档串（InvariantCulture：区域设置不参与数字格式化）。</summary>
        public static string FormatResolution(int width, int height)
            => width.ToString(System.Globalization.CultureInfo.InvariantCulture) + "x"
                + height.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>宽高 → 展示串（<c>"1920 × 1080"</c>，只用于下拉项文本）。</summary>
        public static string FormatResolutionLabel(int width, int height)
            => width.ToString(System.Globalization.CultureInfo.InvariantCulture) + " × "
                + height.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 帧率上限档（显示设置）：**平台可选档 + 默认值 + 引擎目标值换算**单源。
    /// </summary>
    public static class FrameRateOptions
    {
        /// <summary>无限制（引擎侧换算为 -1＝不设 targetFrameRate）。</summary>
        public const int Unlimited = StartupFrameRate.Unlimited;

        /// <summary>移动端既定档：60 帧。</summary>
        public const int MobileDefault = StartupFrameRate.MobileDefault;

        private static readonly int[] DesktopOptions = { Unlimited, 30, MobileDefault, 90, 120, 144 };
        private static readonly int[] MobileOptions = { 30, MobileDefault };

        /// <summary>当前平台可选档（顺序即 UI 下拉顺序；只读，调用方不得改）。</summary>
        public static IReadOnlyList<int> For(bool isMobile) => isMobile ? MobileOptions : DesktopOptions;

        /// <summary>平台默认档（首启与"恢复默认"同源）。</summary>
        public static int DefaultFor(bool isMobile) => StartupFrameRate.DefaultFor(isMobile);

        /// <summary>值是否在当前平台档位内（门面写入前的第二道闸）。</summary>
        public static bool IsValid(int cap, bool isMobile) => Array.IndexOf(isMobile ? MobileOptions : DesktopOptions, cap) >= 0;

        /// <summary>非法值收敛到"最接近的合法档"，都不接近则回默认（不发明平台不支持的帧率）。</summary>
        public static int Snap(int cap, bool isMobile)
        {
            IReadOnlyList<int> options = For(isMobile);
            if (IsValid(cap, isMobile)) return cap;
            int best = options[0];
            int bestDistance = int.MaxValue;
            for (int i = 0; i < options.Count; i++)
            {
                int distance = Math.Abs(options[i] - cap);
                if (distance < bestDistance) { best = options[i]; bestDistance = distance; }
            }
            return best;
        }

        /// <summary>设置值 → 引擎目标帧率（0/负数 → -1＝不设上限；与 <c>Application.targetFrameRate</c> 语义对齐）。</summary>
        public static int ToAppTarget(int cap) => StartupFrameRate.ToAppTarget(cap);
    }

    /// <summary>
    /// 图形覆盖档（图形设置）：渲染缩放 / 抗锯齿 / 阴影三组允许值 + 阴影档参数，单源。
    /// </summary>
    public static class GraphicsOptions
    {
        /// <summary>跟随画质预设（不做任何覆盖）。</summary>
        public const int FollowPreset = -1;

        private static readonly int[] RenderScaleValues = { FollowPreset, 70, 85, 100 };
        private static readonly int[] AntiAliasingValues = { FollowPreset, 0, 2, 4 };
        private static readonly int[] ShadowValues = { FollowPreset, 0, 1, 2 };

        /// <summary>阴影档参数（索引 0/1/2＝低/中/高）：距离与级联数。</summary>
        private static readonly float[] ShadowDistances = { 25f, 50f, 80f };
        private static readonly int[] ShadowCascadeCounts = { 1, 2, 4 };

        public static IReadOnlyList<int> RenderScaleOptions => RenderScaleValues;
        public static IReadOnlyList<int> AntiAliasingOptions => AntiAliasingValues;
        public static IReadOnlyList<int> ShadowOptions => ShadowValues;

        public static bool IsRenderScale(int value) => Array.IndexOf(RenderScaleValues, value) >= 0;
        public static bool IsAntiAliasing(int value) => Array.IndexOf(AntiAliasingValues, value) >= 0;
        public static bool IsShadow(int value) => Array.IndexOf(ShadowValues, value) >= 0;

        /// <summary>非法值一律回"跟随预设"（覆盖项不做猜档：猜错会改画面观感）。</summary>
        public static int SnapRenderScale(int value) => IsRenderScale(value) ? value : FollowPreset;
        public static int SnapAntiAliasing(int value) => IsAntiAliasing(value) ? value : FollowPreset;
        public static int SnapShadow(int value) => IsShadow(value) ? value : FollowPreset;

        /// <summary>阴影档 → 阴影距离（米）；非阴影档返回 0（调用方只在生效时取）。</summary>
        public static float ShadowDistanceOf(int level)
            => level >= 0 && level < ShadowDistances.Length ? ShadowDistances[level] : 0f;

        /// <summary>阴影档 → 级联数；非阴影档返回 1。</summary>
        public static int ShadowCascadeCountOf(int level)
            => level >= 0 && level < ShadowCascadeCounts.Length ? ShadowCascadeCounts[level] : 1;
    }

    /// <summary>
    /// 把 GameSettings 的三项视角偏好读成**缓存值**；订阅 <see cref="LookPreferencesChangedEvent"/> 领域事件同步刷新。
    /// </summary>
    public sealed class LookPreferences : IBattleLookPreferences, IDisposable
    {
        private readonly GameSettings _settings;
        private readonly IEventSubscription _changedSub;

        public LookPreferences(GameSettings settings, IEventBus events = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Refresh();
            _changedSub = events?.Subscribe<LookPreferencesChangedEvent>(OnChanged);
        }

        public float SensitivityMultiplier { get; private set; }
        public float AdsScaleMultiplier { get; private set; }
        public bool InvertY { get; private set; }
        public bool ToggleAds { get; private set; }
        public bool LeftShoulder { get; private set; }

        /// <summary>重新读取设置（改值/恢复默认后调用；对局中即时生效，无需重开）。</summary>
        public void Refresh()
        {
            SensitivityMultiplier = _settings.LookSensitivity.Get();
            AdsScaleMultiplier = _settings.AdsSensitivity.Get();
            InvertY = _settings.InvertLookY.Get();
            ToggleAds = _settings.AdsMode.Get() == ControlOptions.AdsModeToggle;
            LeftShoulder = _settings.ShoulderSide.Get() == ControlOptions.ShoulderLeft;
        }

        public void Dispose() => _changedSub?.Dispose();

        private void OnChanged(LookPreferencesChangedEvent evt)
        {
            if (evt == null) return;
            SensitivityMultiplier = evt.LookSensitivity;
            AdsScaleMultiplier = evt.AdsSensitivity;
            InvertY = evt.InvertLookY;
            ToggleAds = evt.ToggleAds;
            LeftShoulder = evt.LeftShoulder;
        }
    }
}
