using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace LiteFramework.Core.Tests
{
    /// <summary>产品页面由手写目录登记，运行时不读旧表、清单或契约。</summary>
    public sealed class PageDefinitionGuardTests
    {
        [Fact]
        public void 运行时页面程序集不得直读表清单契约()
        {
            string root = RepoRoot();
            var offenders = new List<string>();
            string[] roots = { "Packages/com.litegame.framework/Runtime", "Assets/LiteGame" };

            foreach (string relativeRoot in roots)
            {
                string directory = Path.Combine(root, relativeRoot.Replace('/', Path.DirectorySeparatorChar));
                if (!Directory.Exists(directory)) continue;
                foreach (string file in Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/');
                    foreach (string line in File.ReadAllLines(file))
                    {
                        string trimmed = line.TrimStart();
                        if (trimmed.StartsWith("//", StringComparison.Ordinal)) continue;
                        if (line.Contains("Tbuiform") || line.Contains("TbUIForm")
                            || line.Contains("UIPageManifest") || line.Contains("UIPageContract")
                            || line.Contains("UIContractGenerator"))
                        {
                            offenders.Add(rel + " :: " + trimmed);
                            break;
                        }
                    }
                }
            }

            Assert.True(offenders.Count == 0,
                "运行时页面程序集只能读 PageDefinition/IPageCatalog:" + string.Join(" | ", offenders));
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Tests", "Tests.slnx")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }
    }
}
