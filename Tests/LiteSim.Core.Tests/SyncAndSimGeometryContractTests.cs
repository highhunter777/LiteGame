using LiteSim.Combat.Config;
using LiteSim.Combat;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using LiteSim;
using Xunit;
using LiteSim.Match;


namespace LiteSim.Tests
{
    /// <summary>
    /// 同步层拆分与判定参数化（批 7 · LiteSim 参数装载）的红测：UT-04~UT-12。
    /// </summary>
    public sealed class SyncAndSimGeometryContractTests
    {
        /// <summary>Ut-08 覆盖的旧几何成员（13 个常量 + MuzzleOrigin 出口）。</summary>
        private static readonly string[] OldGeometryMembers =
        {
            "HitscanRadius", "BodyRadius", "HitscanHeight", "HeadHitLine", "HeadshotRadius",
            "MuzzleOffsetForward", "MuzzleOffsetRight", "MuzzleOffsetHeight",
            "HeadshotDamageShift", "HipSpreadFactor", "CorpseFrames", "HardMaxSpeed", "FaceTurnRadPerSec",
        };

        // ---- UT-04：LiteNet 不得再反向依赖判定内核 ----

        // ---- UT-05：CombatConfig 新增 Geometry 字段与 9 参构造 ----

        // ---- UT-06：发布闸门——未 Publish 读 Loaded 必须抛 ----

        [Fact]
        public void UT06_CombatConfig_Loaded_ThrowsBeforePublish()
        {
            ResetCombatConfigForTest();
            try
            {
                Assert.Throws<InvalidOperationException>(() => { _ = CombatConfigPort.Loaded; });

                CombatConfig published = CombatConfig.Default;
                CombatConfigPort.Publish(published);
                Assert.Equal(published.MoveSpeed, CombatConfigPort.Loaded.MoveSpeed);
            }
            finally
            {
                ResetCombatConfigForTest();
            }
        }

        // ---- UT-07：CombatConfigPort.Geometry 非判定投影存在 ----

        // ---- UT-08：旧几何常量与 MuzzleOrigin 必须从 CombatConfigPort 退役 ----

        // ---- UT-09：MatchTestRules 只删几何覆写，保留非几何 dev 覆写 ----

        // ---- UT-10：TableLayout.Files 接入 Combat/tbcombatgeom ----

        // ---- UT-11：SimConfigMapper.BuildCombatValues 接收 tbcombatgeom ----

        // ---- UT-12：判定面零静态几何读 ----

        [Fact]
        public void UT21_CombatConfig_PublishGateAndGeometryFallback()
        {
            ResetCombatConfigForTest();
            try
            {
                Assert.False(CombatConfigPort.HasPublished);
                Assert.False(CombatConfigPort.TryGetLoaded(out _));
                Assert.Equal(CombatConfig.Default.Geometry.BodyRadius, CombatConfigPort.Geometry.BodyRadius);

                var values = new CombatConfig(5f, -9.8f, 100f, 25, 1, 100, 2.5f, 60, CombatGeometry.Default);
                CombatConfigPort.Publish(values);
                Assert.True(CombatConfigPort.HasPublished);
                Assert.True(CombatConfigPort.TryGetLoaded(out CombatConfig loaded));
                Assert.Equal(values.MoveSpeed, loaded.MoveSpeed);
                Assert.Equal(values.Geometry.HitscanRadius, CombatConfigPort.Geometry.HitscanRadius);
            }
            finally
            {
                ResetCombatConfigForTest();
            }
        }

        // ---- 辅助 ----

        private static void ResetCombatConfigForTest()
        {
            // 施工后应为 internal static ResetForTests()（InternalsVisibleTo）；基线没有 → 反射为 null，跳过。
            MethodInfo reset = typeof(CombatConfigPort).GetMethod("ResetForTests",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            reset?.Invoke(null, null);
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Tests", "Tests.slnx")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }

        private static string RepoPath(string relative)
            => Path.Combine(RepoRoot(), relative.Replace('/', Path.DirectorySeparatorChar));

        private static string ReadRepoText(string relative)
        {
            string path = RepoPath(relative);
            Assert.True(File.Exists(path), "缺少文件：" + relative);
            return File.ReadAllText(path);
        }

        private static string Relative(string absolute)
            => Path.GetRelativePath(RepoRoot(), absolute).Replace('\\', '/');

        /// <summary>排除构建产物目录（obj/bin/.dotnet 等）——它们不是源集，也不是守卫面。</summary>
        private static bool IsBuildArtifact(string path)
        {
            foreach (string segment in path.Replace('\\', '/').Split('/'))
            {
                if (segment == "obj" || segment == "bin" || segment == ".dotnet"
                    || segment == "Library" || segment == "Temp" || segment == "Logs")
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 去注释/去字符串字面量——守卫按**代码标识符**扫描（B10 明确排除注释与字符串），
        /// 保留换行以便报告位置；不改变行数。
        /// </summary>
        private static string StripCommentsAndStrings(string text)
        {
            var sb = new StringBuilder(text.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inChar = false;
            bool verbatim = false;
            bool escaped = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                char next = i + 1 < text.Length ? text[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') { inLineComment = false; sb.Append(c); }
                    else sb.Append(' ');
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; sb.Append("  "); i++; }
                    else sb.Append(c == '\n' ? '\n' : ' ');
                    continue;
                }

                if (inString)
                {
                    if (verbatim)
                    {
                        if (c == '"' && next == '"') { sb.Append("  "); i++; }
                        else if (c == '"') { inString = false; sb.Append(c); }
                        else sb.Append(c == '\n' ? '\n' : ' ');
                    }
                    else if (escaped) { escaped = false; sb.Append(' '); }
                    else if (c == '\\') { escaped = true; sb.Append(' '); }
                    else if (c == '"') { inString = false; sb.Append(c); }
                    else sb.Append(c == '\n' ? '\n' : ' ');
                    continue;
                }

                if (inChar)
                {
                    if (escaped) { escaped = false; sb.Append(' '); }
                    else if (c == '\\') { escaped = true; sb.Append(' '); }
                    else if (c == '\'') { inChar = false; sb.Append(c); }
                    else sb.Append(c == '\n' ? '\n' : ' ');
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; sb.Append("  "); i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; sb.Append("  "); i++; continue; }
                if (c == '"')
                {
                    inString = true;
                    verbatim = i > 0 && text[i - 1] == '@';
                    sb.Append(c);
                    continue;
                }
                if (c == '\'') { inChar = true; sb.Append(c); continue; }

                sb.Append(c);
            }

            return sb.ToString();
        }
    }
}
