namespace LiteGame.App.Pages
{
    /// <summary>主题链共享路径单源：生成器（编辑器侧写入）与运行期装载（内容服务 Acquire）引用同一常量。</summary>
    public static class UIThemePaths
    {
        /// <summary>生成物 SO 路径（随 `Assets/GameData/Config` 收集组进包；编辑器侧另有 JSON 设计态源路径，见 Editor 程序集）。</summary>
        public const string DefaultAssetPath = "Assets/GameData/Config/UI/UITheme.asset";
    }

}
