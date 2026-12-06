using LiteMath;
using System.Linq;
using LiteSim.Determinism;
using LiteSim.Editor;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;

namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// Unity 侧 IEEE 基线对账（《测试开发方案》§7.2 缺口 b / §9 验收②③；《M7 实施指导》§2.6）。
    /// </summary>
    public sealed class IeeeBaselineEditModeTests : UnityTestBase
    {
        [Test]
        [Category(TestCategory.Contract)]
        public void IEEE基线_Unity侧与NET侧逐位一致()
        {
            var (ok, report) = IeeeBaselineChecker.Verify();
            Assert.IsTrue(ok, report);
        }

        /// <summary>
        /// 运算链（10k 步）跨运行时**必须逐位一致**——B 方案（自研 software sqrt， 纯整数/位运算 + 正确舍入）的兑现点。
        /// </summary>
        [Test]
        [Category(TestCategory.Contract)]
        public void IEEE运算链_跨运行时逐位一致()
        {
            var (expected, unity, same) = IeeeBaselineChecker.ChainComparison();
            Assert.IsTrue(same,
                $"运算链跨运行时不一致：.NET={expected} / Unity={unity}——" +
                "检查是否有人绕过 SimMath.Sqrt 用了 BCL Math.Sqrt（B 方案红线）");
        }
        [Test]
        [Category(TestCategory.Contract)]
        public void Determinism类型_限定名与运行时程序集唯一归属一致()
        {
            var types = new[] { typeof(SimMath), typeof(SimVector3), typeof(SimRng), typeof(SimChecksum), typeof(IeeeProbe), typeof(SimTrig), typeof(SimTrigTables) };
            foreach (var type in types)
            {
                Assert.AreEqual("LiteSim.Determinism." + type.Name, type.FullName);
                Assert.AreEqual("LiteSim", type.Assembly.GetName().Name);
                var owners = System.AppDomain.CurrentDomain.GetAssemblies()
                    .Count(assembly => assembly.GetType(type.FullName, false) != null);
                Assert.AreEqual(1, owners, type.FullName);
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    Assert.IsNull(assembly.GetType("LiteSim." + type.Name, false), assembly.FullName);
            }
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void Determinism资产_原GUID双向解析与真实编译归属一致()
        {
            const string root = "Packages/com.litegame.shared/Runtime/Sim/Determinism";
            var identities = new[]
            {
                ("SimMath", "3f47db08b4ff4ac9994075c244591f56"),
                ("SimVector3", "f782df6d46224d50aae59ac2077b8ce7"),
                ("SimRng", "7e54f69c964d407eaa2c48a6eb233310"),
                ("SimChecksum", "7997da3910e8f4b52fb79682bf27c9d1"),
                ("IeeeProbe", "d3b6e4735768a574bbeeefb8eb4d71f9"),
                ("SimTrig", "7cb6d1b58e0047c1a6e739078b6d6da5"),
                ("SimTrigTables", "8389f9ffdbeb4d8ebfd30f611d8d1f37"),
            };
            foreach (var identity in identities)
            {
                string path = root + "/" + identity.Item1 + ".cs";
                Assert.AreEqual(identity.Item2, UnityEditor.AssetDatabase.AssetPathToGUID(path), path);
                Assert.AreEqual(path, UnityEditor.AssetDatabase.GUIDToAssetPath(identity.Item2));
                Assert.AreEqual("LiteSim.dll", UnityEditor.Compilation.CompilationPipeline.GetAssemblyNameFromScriptPath(path));
                var owners = UnityEditor.Compilation.CompilationPipeline.GetAssemblies()
                    .Where(assembly => assembly.sourceFiles.Any(source => source.Replace('\\', '/').EndsWith(path)))
                    .Select(assembly => assembly.name).ToArray();
                CollectionAssert.AreEqual(new[] { "LiteSim" }, owners, path);
            }
            const string directoryGuid = "27813082691bce542816daa67db0e4a2";
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(root));
            Assert.AreEqual(directoryGuid, UnityEditor.AssetDatabase.AssetPathToGUID(root));
            Assert.AreEqual(root, UnityEditor.AssetDatabase.GUIDToAssetPath(directoryGuid));
            Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder("Packages/com.litegame.shared/Runtime/Sim/Scripts/Kernel"));
            Assert.IsFalse(System.IO.Directory.Exists("Packages/com.litegame.shared/Runtime/Sim/Scripts/Kernel"));
            Assert.IsFalse(System.IO.File.Exists("Packages/com.litegame.shared/Runtime/Sim/Scripts/Kernel.meta"));
            Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder("Packages/com.litegame.shared/Runtime/Sim/Scripts/Map/Trig"));
            Assert.IsFalse(System.IO.Directory.Exists("Packages/com.litegame.shared/Runtime/Sim/Scripts/Map/Trig"));
            Assert.IsFalse(System.IO.File.Exists("Packages/com.litegame.shared/Runtime/Sim/Scripts/Map/Trig.meta"));
        }

    }
}
