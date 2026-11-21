using LiteGame.Editor.Baking.Tooling;
using LiteGame.Editor.Gm;
using LiteGame.Editor.Resource;
using LiteGame.Editor.Toolchain.Actions;
using LiteGame.Editor.Toolchain.Contracts;
using LiteGame.Editor.UI;
using LiteSim.Editor;
using Tools.DisciplineScan.Editor;

namespace LiteGame.Editor.Toolchain.Registry
{
    internal static partial class EditorToolHandlers
    {
        public static void RegisterAll(EditorToolRegistry registry)
        {
            RegisterBaking(registry);
            RegisterGm(registry);
            registry.RegisterAction("ui.validate", UIPageCheck.Run);
            RegisterActions(registry);
            RegisterContent(registry);
        }

        private static ToolResult Ok(string text)
        {
            return ToolResult.Success(text);
        }

        private static ToolResult Report(string text, bool ok)
        {
            return ok ? ToolResult.Success(text) : ToolResult.Failed(text);
        }

        private static void RegisterBaking(EditorToolRegistry registry)
        {
            registry.RegisterWindow("baking.toolbox", BakingToolbox.Open);
            registry.RegisterAction("baking.body", request => BakingToolActions.RunBody(request));
            registry.RegisterAction("baking.muzzle", request => BakingToolActions.RunMuzzle(request));
            registry.RegisterAction("baking.grip", request => BakingToolActions.RunGrip(request));
            registry.RegisterAction("baking.root-motion", request => BakingToolActions.RunRootMotion(request));
            registry.RegisterAction("baking.map", request => BakingToolActions.RunMap(request));
        }

        private static void RegisterGm(EditorToolRegistry registry)
        {
            registry.RegisterPage("debug.test-mode", () => new GMTestModePage());
            registry.RegisterPage("debug.tunables", () => new GMDebugTunablesPage());
            registry.RegisterPage("debug.commands", () => new GMCommandsPage());
            registry.RegisterPage("debug.scene", () => new GMScenePage());
            registry.RegisterPage("debug.config-diagnostics", () => new GMConfigDiagnosticsPage());
            registry.RegisterPage("debug.local-chain", () => new GMLocalChainPage());
            registry.RegisterPage("debug.net-diag", () => new GMNetDiagPage());
        }

        private static void RegisterActions(EditorToolRegistry registry)
        {
            registry.RegisterAction("codegen.sim-trig", request => SimTrigToolActions.Run(request));
            registry.RegisterAction("quality.discipline", () =>
            {
                var result = DisciplineScanMenu.RunForTool();
                return Report(result.report, result.violations == 0);
            });
            registry.RegisterAction("quality.ieee", () =>
            {
                var result = IeeeBaselineChecker.Verify();
                return Report(result.report, result.ok);
            });
        }

        private static void RegisterContent(EditorToolRegistry registry)
        {
            registry.RegisterAction("content.bundle-builtin", () =>
            {
                BuiltinBundleBuildInvoker.BuildFromMenu();
                return Ok("已请求构建内置 Bundle（进度见 Console/构建面板）。");
            });
            registry.RegisterAction("content.bundle-candidate", () =>
            {
                BuiltinBundleBuildInvoker.RunForCandidateFromMenu();
                return Ok("已请求构建候选 Bundle（不覆盖内置包）。");
            });
        }
    }
}
