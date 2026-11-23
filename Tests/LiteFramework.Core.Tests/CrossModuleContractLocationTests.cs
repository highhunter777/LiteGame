using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace LiteFramework.Core.Tests
{
    /// <summary>产品功能命名空间与目录身份、测试源码链接完整性守卫。</summary>
    public sealed class CrossModuleContractLocationTests
    {
        [Fact]
        public void 跨模块类型保持功能命名空间身份()
        {
            string root = RepoRoot();
            string product = Path.Combine(root, "Assets/LiteGame");
            string[] files = Directory.GetFiles(product, "*.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            foreach (string file in files)
            {
                string code = StripComments(File.ReadAllText(file));
                Match declaration = Regex.Match(code, @"\bnamespace\s+([\w.]+)");
                if (!declaration.Success)
                {
                    Assert.Equal("AssemblyInfo.cs", Path.GetFileName(file));
                    continue;
                }
                string relative = Relative(root, Path.GetDirectoryName(file));
                string expected = ExpectedNamespace(relative);
                Assert.Equal(expected, declaration.Groups[1].Value);
            }
        }

        private static string ExpectedNamespace(string relative)
        {
            const string hotUiPages = "Assets/LiteGame/HotFramework/UI/Pages";
            if (relative == hotUiPages || relative.StartsWith(hotUiPages + "/", StringComparison.Ordinal))
                return "LiteGame" + relative.Substring("Assets/LiteGame".Length).Replace('/', '.');
            foreach (string area in new[] { "UI", "Audio", "Vfx", "Localization" })
            {
                string prefix = "Assets/LiteGame/HotFramework/" + area;
                if (relative == prefix || relative.StartsWith(prefix + "/", StringComparison.Ordinal))
                    return "LiteFramework.Services." + area + relative.Substring(prefix.Length).Replace('/', '.');
            }
            return "LiteGame" + relative.Substring("Assets/LiteGame".Length).Replace('/', '.');
        }

        /// <summary>
        /// B2 同步面：Tests/** 的 &lt;Compile Include&gt; 源链接逐条核销——目标文件必须仍然存在 （端口迁移/目录搬动后死链会让 L1 在“找不到源文件”处静默换路径或构建失败）。
        /// </summary>
        [Fact]
        public void 测试源码链接必须指向现存文件()
        {
            string root = RepoRoot();
            var offenders = new List<string>();
            foreach (string csproj in Directory.GetFiles(Path.Combine(root, "Tests"), "*.csproj", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(csproj);
                foreach (Match match in Regex.Matches(text, @"<Compile Include=""([^""]+)"""))
                {
                    string include = match.Groups[1].Value;
                    if (include.IndexOf("..", StringComparison.Ordinal) < 0) continue;
                    string full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(csproj)!, include.Replace('\\', Path.DirectorySeparatorChar)));
                    if (include.IndexOf('*') >= 0 || include.IndexOf('?') >= 0)
                    {
                        string dir = Path.GetDirectoryName(full);
                        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                            offenders.Add(Path.GetFileName(csproj) + " -> " + include + "（目录不存在）");
                        continue;
                    }
                    if (!File.Exists(full))
                        offenders.Add(Path.GetFileName(csproj) + " -> " + include);
                }
            }

            Assert.True(offenders.Count == 0, "测试源码链接存在死链（迁移后未同步 csproj）：" + string.Join(" | ", offenders));
        }

        private static string StripComments(string text)
        {
            text = Regex.Replace(text, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            return Regex.Replace(text, @"//.*$", string.Empty, RegexOptions.Multiline);
        }

        private static string Relative(string root, string path)
            => Path.GetRelativePath(root, path).Replace('\\', '/');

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
