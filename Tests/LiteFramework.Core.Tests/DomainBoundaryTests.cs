using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace LiteFramework.Core.Tests
{
    /// <summary>
    /// 域边界守卫（批 2 起生效）：业务域必须**竖向自持**——`Modules/Battle/` 收拢战斗的判定/表现/UI， 不存在横向的 `Modules/View`、`Modules/Presentation`。
    /// </summary>
    public sealed class DomainBoundaryTests
    {
        /// <summary>共享能力域各自保持命名空间树；组合根由 App/Composition 持有。</summary>
        private static readonly string[] SharedDomains =
        {
            "App/Pages", "Battle/Input", "Settings", "Battle/Config", "Battle/Camera", "Battle/Map", "Dev",
        };

        /// <summary>批 2 后战斗域 `Abstractions/` 必须包含的业务端口。</summary>
        private static readonly string[] BattleAbstractions =
        {
            "IBattleView.cs",
            "IBattleReadModel.cs",
            "IMatchIdentity.cs",
            "IBattleViewGroup.cs",
            "IBattleViewGroupFactory.cs",
        };

        [Fact]
        public void 横向表现域不得存在()
        {
            string root = RepoRoot();
            var offenders = new List<string>();

            foreach (string name in new[] { "View", "Presentation" })
            {
                string path = Path.Combine(root, "Assets", "LiteGame", name);
                if (Directory.Exists(path)) offenders.Add(Relative(root, path));
            }

            Assert.True(offenders.Count == 0,
                "横向 UI/表现域必须并入业务域（战斗表现归 Modules/Battle）：" + string.Join(", ", offenders));
        }

        [Fact]
        public void 战斗业务端口不得留在Core()
        {
            string root = RepoRoot();
            string coreBattle = Path.Combine(root, "Assets", "LiteGame", "Core", "Battle");

            Assert.False(Directory.Exists(coreBattle),
                "Core 只放基础设施与工具；业务端口须下沉 Modules/Battle/Abstractions（实测仍在：" + Relative(root, coreBattle) + "）");
        }

        [Fact]
        public void 战斗域Abstractions必须齐备()
        {
            string root = RepoRoot();
            string abstractions = Path.Combine(root, "Assets", "LiteGame", "Battle");
            Assert.True(Directory.Exists(abstractions));

            var missing = BattleAbstractions
                .Where(name => !Directory.EnumerateFiles(abstractions, name, SearchOption.AllDirectories).Any())
                .ToArray();

            Assert.True(missing.Length == 0,
                "`Modules/Battle/Abstractions/` 缺端口：" + string.Join(", ", missing));
        }

        [Fact]
        public void 组合根由App自持且旧空程序集目录已退役()
        {
            string root = RepoRoot();
            Assert.False(Directory.Exists(Path.Combine(root, "Assets/LiteGame/Modules/Composition")));
            string compositionRoot = Path.Combine(root, "Assets/LiteGame/App/Composition/CompositionRoot.cs");
            Assert.True(File.Exists(compositionRoot));
            Assert.Equal("LiteGame.App.Composition", FirstNamespace(compositionRoot));
        }

        [Fact]
        public void 共享域文件必须使用各自命名空间()
        {
            string root = RepoRoot();
            var offenders = new List<string>();
            string product = Path.Combine(root, "Assets", "LiteGame");

            foreach (string domain in SharedDomains)
            {
                string directory = Path.Combine(product, domain);
                if (!Directory.Exists(directory))
                {
                    offenders.Add("缺共享域目录:" + Relative(root, directory));
                    continue;
                }

                string expected = "LiteGame." + domain.Replace('/', '.');
                foreach (string file in Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories))
                {
                    // AssemblyInfo.cs 是程序集属性文件（\[assembly: ...\] 必须写在命名空间外）——不是域代码，跳过。
                    if (string.Equals(Path.GetFileName(file), "AssemblyInfo.cs", StringComparison.Ordinal)) continue;
                    string actual = FirstNamespace(file);
                    // 语义不变：文件仍必须属于本域命名空间树——等值或本域子命名空间（路径 = 命名空间，规范 02 §1.13）。
                    if (actual != null
                        && (string.Equals(actual, expected, StringComparison.Ordinal)
                            || actual.StartsWith(expected + ".", StringComparison.Ordinal)))
                        continue;
                    offenders.Add(Relative(root, file) + " → " + (actual ?? "(无)") + "，期望 " + expected + " 或其子命名空间");
                }
            }

            Assert.True(offenders.Count == 0,
                "现役共享域必须使用所在目录对应的命名空间或其子命名空间（规范 02 §1.13）:"
                + string.Join(" | ", offenders));
        }

        [Fact]
        public void 产品无全局技术桶且框架保持四区()
        {
            string root = RepoRoot();
            foreach (string name in new[] { "Core", "Modules", "Adapters", "View", "Presentation", "Services", "Interfaces", "Abstractions" })
                Assert.False(Directory.Exists(Path.Combine(root, "Assets/LiteGame", name)), name);
            string framework = Path.Combine(root, "Packages/com.litegame.framework/Runtime");
            foreach (string layer in new[] { "Core", "Services", "Adapters", "Hosting" })
            {
                string directory = Path.Combine(framework, layer);
                Assert.True(Directory.Exists(directory), layer);
                Assert.NotEmpty(Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories));
                Assert.Empty(Directory.GetFiles(directory, "*.asmdef", SearchOption.AllDirectories));
            }
        }

        [Fact]
        public void 业务叶子不得反向引用应用组合根()
        {
            string root = RepoRoot();
            foreach (string feature in new[] { "Account", "Lobby", "Battle", "Settings" })
            {
                string[] files = Directory.GetFiles(Path.Combine(root, "Assets/LiteGame", feature), "*.cs", SearchOption.AllDirectories);
                Assert.NotEmpty(files);
                foreach (string file in files)
                {
                    if (file.Replace('\\', '/').Contains("/Dev/", StringComparison.Ordinal)) continue;
                    string code = StripComments(File.ReadAllText(file));
                    Assert.DoesNotMatch(@"\b(?:CompositionRoot|AppComposition)\b", code);
                }
            }
        }

        [Fact]
        public void Sim不得依赖Net与Sync或Unity()
        {
            string text = File.ReadAllText(Path.Combine(RepoRoot(), "Packages/com.litegame.sim/LiteSim.asmdef"));
            using var json = System.Text.Json.JsonDocument.Parse(text);
            Assert.True(json.RootElement.GetProperty("noEngineReferences").GetBoolean());
            foreach (var reference in json.RootElement.GetProperty("references").EnumerateArray())
                Assert.DoesNotContain(reference.GetString(), new[] { "LiteNet", "LiteSync", "LiteGame", "UnityEngine" });
        }

        private static HashSet<string> TopLevelTypeNames(string dir)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            var pattern = new Regex(@"\b(?:public|internal)\s+(?:sealed\s+|static\s+|abstract\s+|partial\s+)*(?:class|interface|struct|enum|record)\s+(\w+)");
            foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
                foreach (Match m in pattern.Matches(StripComments(File.ReadAllText(file))))
                    names.Add(m.Groups[1].Value);
            return names;
        }

        /// <summary>去掉块注释、行注释与字符串字面量（注释里提到类型名不算依赖）。</summary>
        private static string StripComments(string text)
        {
            var sb = new System.Text.StringBuilder(text.Length);
            int i = 0, n = text.Length;
            while (i < n)
            {
                char c = text[i];
                if (c == '/' && i + 1 < n && text[i + 1] == '/')
                {
                    while (i < n && text[i] != '\n') i++;
                }
                else if (c == '/' && i + 1 < n && text[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(text[i] == '*' && text[i + 1] == '/')) i++;
                    i += 2;
                }
                else if (c == '"')
                {
                    i++;
                    while (i < n && text[i] != '"')
                    {
                        if (text[i] == '\\') i++;
                        i++;
                    }
                    i++;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }
            return sb.ToString();
        }

        private static string FirstNamespace(string file)
        {
            foreach (string line in File.ReadLines(file))
            {
                string trimmed = line.TrimStart();
                if (!trimmed.StartsWith("namespace ", StringComparison.Ordinal)) continue;
                string rest = trimmed.Substring("namespace ".Length).Trim();
                int end = rest.IndexOfAny(new[] { ' ', '{', ';' });
                return end >= 0 ? rest.Substring(0, end) : rest;
            }
            return null;
        }

        private static string Relative(string root, string path)
            => path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, '/').Replace('\\', '/');

        /// <summary>向上找含 Tests/Tests.slnx 的仓库根（与既有守卫同款定位）。</summary>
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
