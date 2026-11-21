namespace LiteFramework.Services.UI.Anim
{
    /// <summary>
    /// UI 动效和按压反馈的默认参数。
    /// </summary>
    public static class UIFxDefaults
    {
        /// <summary>Pulse 强度：呼吸到原透明度的比例（0.2 = 呼吸到 20%）。</summary>
        public const float PulseStrength = 0.2f;

        /// <summary>Pulse 单程时长（秒；Yoyo 双程即两次呼吸）。</summary>
        public const float PulseDuration = 0.16f;

        /// <summary>Flash 高亮回落时长（秒）。</summary>
        public const float FlashDuration = 0.3f;

        /// <summary>Slide 入场时长（秒）。</summary>
        public const float SlideDuration = 0.25f;

        public const float PageSlideOffset = 40f;
        public const float PageFadeOutDuration = 0.2f;

        /// <summary>气泡展示时长（秒；UIBubble 与页面逻辑缺省共用）。</summary>
        public const float BubbleDuration = 1.5f;
    }
}
