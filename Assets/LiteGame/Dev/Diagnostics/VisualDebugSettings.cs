#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
namespace LiteGame.Dev.Diagnostics
{
    /// <summary>
    /// 客户端纯可视化调试开关（只读本地模拟态做线框/射线渲染，不改任何规则、伤害或输入；发布包剥离）。
    /// </summary>
    public sealed class VisualDebugSettings
    {
        /// <summary>人形多胶囊受击盒线框（头红/躯干黄/四肢青）。</summary>
        public bool DrawHitboxCapsules;

        /// <summary>测试弹道射线与命中点标记。</summary>
        public bool DrawBallisticsRays;
    }
}
#endif
