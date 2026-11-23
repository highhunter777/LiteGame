using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.App.Composition.Development;

namespace LiteGame.App.Composition.Development
{

    /// <summary>
    /// 开发装配钩子（**产品侧唯一静态缝**，M3-6b 3b）：`LiteGame.Dev` 在 `RuntimeInitializeOnLoadMethod(BeforeSceneLoad)` 绑定，早于场景引导。
    /// </summary>
    public static class DevHooks
    {
        private static IDevAssembly s_current;

        /// <summary>当前开发装配（null = 发布形态/Dev 未绑定）。</summary>
        public static IDevAssembly Current => s_current;

        /// <summary>对局诊断端口（null = 发布形态）。</summary>
        public static IBattleDevDiagnostics Diagnostics => s_current != null ? s_current.BattleDiagnostics : null;

        /// <summary>绑定实现（Dev 程序集引导期调用一次）。</summary>
        public static void Bind(IDevAssembly assembly) => s_current = assembly;

        /// <summary>解绑（编辑器域重载/测试收尾）。</summary>
        public static void Unbind() => s_current = null;
    }
}
