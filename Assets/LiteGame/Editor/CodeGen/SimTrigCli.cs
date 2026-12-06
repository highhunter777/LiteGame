using System;
using System.IO;
using System.Text;
using LiteGame.Editor.Baking.Targets;
using LiteSim.Editor;
using UnityEditor;

namespace LiteGame.Editor.CodeGen
{
    /// <summary>SimTrig 查表的 public CLI 入口（toolbox trig）。</summary>
    public static class SimTrigCli
    {
        /// <summary>生成（dryRun=false）或预览（dryRun=true）；报告为单行文本。</summary>
        public static string Run(bool dryRun)
        {
            try
            {
                string content = SimTrigTableGenerator.BuildContent();
                string outputPath = SimTrigTableGenerator.OutputPath;
                if (dryRun)
                {
                    bool upToDate = SimTrigTableGenerator.IsUpToDate();
                    return "OK: " + (upToDate ? "up to date：" : "planned：") + outputPath;
                }

                string resultLine = BakeTargets.WriteArtifact(outputPath, content);
                if (resultLine.StartsWith("written：", StringComparison.Ordinal))
                    AssetDatabase.ImportAsset(outputPath);
                return "OK: " + resultLine
                    + "（在 BuildHash 源集，需重跑 python scripts/codegen/toolbox.py build-hash）。";
            }
            catch (Exception ex)
            {
                return "FAILED: " + ex.GetType().Name + ": " + ex.Message;
            }
        }

        /// <summary>只读新鲜度判定（toolbox trig --check）：不写盘。</summary>
        public static bool IsUpToDate() => SimTrigTableGenerator.IsUpToDate();
    }
}
