using LiteGame.Editor.Baking.Tooling;
using LiteGame.Editor.CodeGen;
using LiteGame.Editor.DevConfig;
using LiteGame.Editor.LocalChain;
using LiteGame.Editor.Resource;
using LiteGame.Editor.UI;
using LiteSim.Editor;
using UnityEditor;
using UnityEngine;

namespace LiteGame.Editor
{
    /// <summary>编辑器工具菜单统一入口（直连原生 MenuItem，不经平台壳）。</summary>
    internal static class EditorToolHandlers
    {
        [MenuItem("LiteGame/烘焙工具箱")]
        private static void OpenBakingToolbox() => BakingToolbox.Open();

        [MenuItem("LiteGame/本地测试与作弊配置")]
        private static void OpenLocalTestConfig() => LocalTestConfigPage.Open();

        [MenuItem("LiteGame/本地联测")]
        private static void OpenLocalChain() => LocalChainPage.Open();

        [MenuItem("LiteGame/代码生成/生成 SimTrig 查表")]
        private static void GenerateSimTrig() => Debug.Log("[SimTrig] " + SimTrigCli.Run(false));

        [MenuItem("LiteGame/内容发布/构建内置 Bundle")]
        private static void BuildBuiltinBundle() => BuiltinBundleBuildInvoker.BuildFromMenu();

        [MenuItem("LiteGame/内容发布/构建候选 Bundle")]
        private static void BuildCandidateBundle() => BuiltinBundleBuildInvoker.RunForCandidateFromMenu();

        [MenuItem("LiteGame/质量/IEEE 基线对账")]
        private static void CheckIeeeBaseline()
        {
            var result = IeeeBaselineChecker.Verify();
            if (result.ok) Debug.Log("[IEEE]\n" + result.report);
            else Debug.LogError("[IEEE]\n" + result.report);
        }
    }
}
