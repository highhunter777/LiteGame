using System;
using LiteGame.App;
using LiteGame.Bootstrap;


namespace LiteGame.Editor.Gm
{
    /// <summary>GM 工具箱页件的运行态只读入口。</summary>
    internal static class GMEditorResolve
    {
        internal static ClientEntry Runtime
            => UnityEngine.Object.FindAnyObjectByType<GameEntry>()?.Entry as ClientEntry;

        internal static global::LiteGame.Dev.Kernel.DebugKernel Kernel
            => Runtime != null ? global::LiteGame.Dev.Assembly.DevRuntime.Kernel : null;

        /// <summary>剥 TargetInvocationException 外壳（反射执行命令的异常归因到处理器本体）。</summary>
        internal static Exception Unwrap(Exception ex)
            => ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null
                ? tie.InnerException
                : ex;
    }
}
