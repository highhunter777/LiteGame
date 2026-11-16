using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace LiteFramework.Core.Tests
{
    /// <summary>接口随功能与真实程序集所有权组织；技术子目录不改变编译边界。</summary>
    public sealed class ModuleInterfaceOwnershipTests
    {
        [Theory]
        [InlineData("Assets/LiteGame/Battle/Session/Runtime/IBattleRun.cs", "LiteGame")]
        [InlineData("Assets/LiteGame/Battle/Input/IIntentSource.cs", "LiteGame")]
        [InlineData("Packages/com.litegame.framework/Runtime/Core/Command/ICommand.cs", "LiteFramework")]
        public void ExistingPublicPortsResolveToDeclaredAssembly(string relative, string owner)
        {
            string root = RepoRoot();
            string file = Path.Combine(root, relative);
            Assert.True(File.Exists(file), relative);
            Assert.Matches(@"\bpublic\s+interface\s+\w", File.ReadAllText(file));
            Assert.Equal(owner, DeclaredAssemblyOwner(file));
        }

        [Fact]
        public void ProductFeatureInterfaceSourceScanKeepsDeclaredAssemblyAndRejectsHorizontalContainers()
        {
            Assert.Empty(ProductOwnershipViolations(RepoRoot()));
        }

        [Fact]
        public void SameSourceScannerAcceptsInternalTechnicalLayersAndRejectsSplitOwnership()
        {
            string root = Path.Combine(Path.GetTempPath(), "litegame-ports-" + Guid.NewGuid().ToString("N"));
            try
            {
                Write(root, "Assets/LiteGame/LiteGame.asmdef", "{\"name\":\"LiteGame\"}");
                Write(root, "Assets/LiteGame/Battle/Hud/Presentation/IPanel.cs", "namespace LiteGame.Battle.Hud.Presentation { public interface IPanel {} }");
                Write(root, "Assets/LiteGame/Battle/Hud/Abstractions/IReadModel.cs", "namespace LiteGame.Battle.Hud.Abstractions { public interface IReadModel {} }");
                Write(root, "Assets/LiteGame/Battle/Hud/Services/IBadge.cs", "namespace LiteGame.Battle.Hud.Services { public interface IBadge {} }");
                Assert.Empty(ProductOwnershipViolations(root));
                Write(root, "Assets/LiteGame/Services/Battle/IPanel.cs", "namespace LiteGame.Services.Battle { public interface IPanel {} }");
                Assert.Contains(ProductOwnershipViolations(root), item => item.Contains("horizontal:Services"));
                Write(root, "Assets/LiteGame/Battle/Hud/Presentation/Split.asmdef", "{\"name\":\"SplitPresentation\"}");
                Assert.Contains(ProductOwnershipViolations(root), item => item.Contains("SplitPresentation"));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        private static string[] ProductOwnershipViolations(string root)
        {
            string modules = Path.Combine(root, "Assets/LiteGame");
            var ports = Directory.EnumerateFiles(modules, "*.cs", SearchOption.AllDirectories)
                .Where(file => !new[] { "/Bootstrap/", "/Editor/", "/Dev/" }.Any(part => file.Replace('\\', '/').Contains(part, StringComparison.Ordinal)))
                .Where(file => Regex.IsMatch(File.ReadAllText(file), @"\bpublic\s+interface\s+\w")).ToArray();
            Assert.NotEmpty(ports);
            var offenders = ports.Select(port => new { File = port, Owner = DeclaredAssemblyOwner(port) })
                .Where(port => port.Owner != "LiteGame").Select(port => port.File + ":" + port.Owner).ToList();
            foreach (string horizontal in new[] { "View", "Presentation", "Interfaces", "Services", "Abstractions" })
                if (Directory.Exists(Path.Combine(modules, horizontal))) offenders.Add("horizontal:" + horizontal);
            return offenders.ToArray();
        }

        private static void Write(string root, string relative, string text)
        {
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        [Fact]
        public void FrameworkPortsUseFrameworkAssemblyWithOrWithoutAbstractionsDirectory()
        {
            string runtime = Path.Combine(RepoRoot(), "Packages/com.litegame.framework/Runtime");
            var ports = Directory.EnumerateFiles(runtime, "*.cs", SearchOption.AllDirectories)
                .Where(file => Regex.IsMatch(File.ReadAllText(file), @"(?m)^\s*public\s+interface\s+\w")).ToArray();
            Assert.NotEmpty(ports);
            foreach (string port in ports) Assert.Equal("LiteFramework", DeclaredAssemblyOwner(port));
        }

        private static string DeclaredAssemblyOwner(string file)
        {
            for (var dir = new DirectoryInfo(Path.GetDirectoryName(file)); dir != null; dir = dir.Parent)
            {
                string[] definitions = Directory.GetFiles(dir.FullName, "*.asmdef");
                if (definitions.Length == 0) continue;
                Assert.Single(definitions);
                using var json = JsonDocument.Parse(File.ReadAllText(definitions[0]));
                return json.RootElement.GetProperty("name").GetString();
            }
            throw new InvalidOperationException("No assembly owner: " + file);
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Tests/Tests.slnx"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }
    }
}
