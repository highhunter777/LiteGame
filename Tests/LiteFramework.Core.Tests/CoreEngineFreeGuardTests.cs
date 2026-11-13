using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace LiteFramework.Core.Tests
{
    /// <summary>
    /// 内核零引擎守卫：<c>Runtime/Core</c> 目录不得出现 UnityEngine / UnityEditor 引用。
    /// 框架四件合并为单程序集 <c>LiteFramework</c> 后，<c>noEngineReferences: true</c> 的编译期保证消失
    /// （单件必须开引擎引用承载 Services/Adapters/Hosting），本用例接管该约束。
    /// 判据只看代码区：注释与字符串字面量先剥离，避免注释/文案误报。
    /// </summary>
    public sealed class CoreEngineFreeGuardTests
    {
        private const string CoreRelativeRoot = "Packages/com.litegame.framework/Runtime/Core";

        /// <summary>引擎标志串：命中即视为 Core 依赖了 Unity。</summary>
        private static readonly (string Token, Regex Pattern)[] Forbidden =
        {
            ("using UnityEngine", new Regex(@"\busing\s+UnityEngine\b", RegexOptions.Compiled)),
            ("using UnityEditor", new Regex(@"\busing\s+UnityEditor\b", RegexOptions.Compiled)),
            ("UnityEngine.", new Regex(@"\bUnityEngine\s*\.", RegexOptions.Compiled)),
            ("UnityEditor.", new Regex(@"\bUnityEditor\s*\.", RegexOptions.Compiled)),
        };

        [Fact]
        public void 内核_Core目录不得引用Unity()
        {
            string root = RepoRoot();
            string coreRoot = Path.Combine(root, CoreRelativeRoot.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(Directory.Exists(coreRoot),
                "框架内核目录不存在（搬迁后须同步更新守卫根路径）：" + CoreRelativeRoot);

            string[] files = Directory.GetFiles(coreRoot, "*.cs", SearchOption.AllDirectories);
            Assert.True(files.Length > 0, "内核目录下无 .cs 文件——扫描根失效：" + CoreRelativeRoot);

            var offenders = new List<string>();
            foreach (string file in files)
            {
                string relative = Relative(root, file);
                if (CoreEngineFreeAllowlist.Contains(relative)) continue;

                string[] lines = File.ReadAllLines(file);
                string code = StripCommentsAndStrings(string.Join("\n", lines));
                string[] codeLines = code.Split('\n');

                for (int i = 0; i < codeLines.Length; i++)
                {
                    foreach (var (token, pattern) in Forbidden)
                    {
                        if (!pattern.IsMatch(codeLines[i])) continue;
                        offenders.Add(relative + ":" + (i + 1) + " 命中 `" + token + "`");
                        break;
                    }
                }
            }

            offenders.Sort(StringComparer.Ordinal);
            Assert.True(offenders.Count == 0,
                "框架内核 Runtime/Core 必须零引擎（不得出现 using UnityEngine / using UnityEditor / "
                + "UnityEngine. / UnityEditor.）：引擎能力经 Core 内端口声明、实现落 Services/Adapters。违规："
                + string.Join(" | ", offenders));
        }

        /// <summary>
        /// 存量豁免登记（逐条写明理由；新增零例外）。空表＝当前零违规。
        /// </summary>
        private static readonly HashSet<string> CoreEngineFreeAllowlist =
            new HashSet<string>(StringComparer.Ordinal)
            {
            };

        /// <summary>
        /// 去注释与字符串字面量（轻量词法，只服务"代码区"判据；与 ProcedureBoundaryTests 同款）。
        /// 块注释按原换行数替换为等量换行——行号必须与源文件对齐，否则失败消息指错位置。
        /// </summary>
        private static string StripCommentsAndStrings(string text)
        {
            text = Regex.Replace(text, @"/\*.*?\*/",
                m => new string('\n', m.Value.Split('\n').Length - 1), RegexOptions.Singleline);
            text = Regex.Replace(text, @"//.*?$", " ", RegexOptions.Multiline);
            text = Regex.Replace(text, "\"(?:\\\\.|[^\"\\\\])*\"", "\"\"");
            text = Regex.Replace(text, @"'(?:\\\\.|[^'\\\\])'", "''");
            return text;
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
