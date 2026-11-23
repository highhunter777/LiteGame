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
        private const string BattleLifecycleDirectory = "Assets/LiteGame/App/Contracts/BattleLifecycle";
        private const string AppContractsAssembly = "LiteGame.App.Contracts";

        [Theory]
        [InlineData("Assets/LiteGame/Battle/Session/Online/Logic/Contracts/IBattleRun.cs", "LiteGame.Logic.Battle")]
        [InlineData("Assets/LiteGame/Battle/Combat/Input/Logic/IIntentSource.cs", "LiteGame.Logic.Battle")]
        [InlineData("Assets/LiteFramework/Core/Command/ICommand.cs", "LiteFramework.Core")]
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
                Write(root, "Assets/LiteGame/App/LiteGame.App.asmdef", "{\"name\":\"LiteGame.App\"}");
                Write(root, "Assets/LiteGame/Battle/Hud/Presentation/LiteGame.Presentation.Battle.asmref", "{\"reference\":\"LiteGame.Presentation.Battle\"}");
                Write(root, "Assets/LiteGame/Battle/Hud/Presentation/IPanel.cs", "namespace LiteGame.Battle.Hud.Presentation { public interface IPanel {} }");
                Write(root, "Assets/LiteGame/Battle/Hud/Presentation/Abstractions/IReadModel.cs", "namespace LiteGame.Battle.Hud.Presentation.Abstractions { public interface IReadModel {} }");
                Write(root, "Assets/LiteGame/Battle/Hud/Logic/LiteGame.Logic.Battle.asmref", "{\"reference\":\"LiteGame.Logic.Battle\"}");
                Write(root, "Assets/LiteGame/Battle/Hud/Logic/Services/IBadge.cs", "namespace LiteGame.Battle.Hud.Logic.Services { public interface IBadge {} }");
                const string waitingPort = BattleLifecycleDirectory + "/IRoomWaitingSession.cs";
                Write(root, waitingPort, "namespace LiteGame.App.Contracts.BattleLifecycle { public interface IRoomWaitingSession {} }");
                Assert.Equal($"{waitingPort}: LiteGame.App (expected {AppContractsAssembly})", Assert.Single(ProductOwnershipViolations(root)));

                Write(root, "Assets/LiteGame/App/Contracts/LiteGame.App.Contracts.asmdef", "{\"name\":\"LiteGame.App.Contracts\"}");
                Assert.Empty(ProductOwnershipViolations(root));
                const string unrelatedPort = "Assets/LiteGame/App/BattleLifecycleExtra/IOther.cs";
                Write(root, unrelatedPort, "namespace LiteGame.App.BattleLifecycleExtra { public interface IOther {} }");
                Assert.Empty(ProductOwnershipViolations(root));

                Write(root, "Assets/LiteGame/Services/Battle/IPanel.cs", "namespace LiteGame.Services.Battle { public interface IPanel {} }");
                Write(root, "Assets/LiteGame/Battle/Hud/Presentation/Split.asmdef", "{\"name\":\"SplitPresentation\"}");
                string[] violations = ProductOwnershipViolations(root);
                Assert.Contains("horizontal:Services", violations);
                Assert.Contains("Assets/LiteGame/Battle/Hud/Presentation/IPanel.cs: SplitPresentation (expected LiteGame.Presentation.Battle)", violations);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        private static string[] ProductOwnershipViolations(string root)
        {
            string modules = Path.Combine(root, "Assets/LiteGame");
            var ports = Directory.EnumerateFiles(modules, "*.cs", SearchOption.AllDirectories)
                .Where(file => !new[] { "/Bootstrap/", "/Editor/", "/Dev/", "/Services/" }.Any(part => file.Replace('\\', '/').Contains(part, StringComparison.Ordinal)))
                .Where(file => Regex.IsMatch(File.ReadAllText(file), @"\bpublic\s+interface\s+\w")).ToArray();
            Assert.NotEmpty(ports);
            var offenders = ports.Select(port =>
                {
                    string relative = Path.GetRelativePath(root, port).Replace('\\', '/');
                    string expected = ExpectedProductAssembly(relative);
                    return new { Path = relative, Owner = DeclaredAssemblyOwner(port), Expected = expected };
                })
                .Where(port => port.Owner != port.Expected)
                .Select(port => $"{port.Path}: {port.Owner} (expected {port.Expected})").ToList();
            foreach (string horizontal in new[] { "View", "Presentation", "Interfaces", "Services", "Abstractions" })
                if (Directory.Exists(Path.Combine(modules, horizontal))) offenders.Add("horizontal:" + horizontal);
            return offenders.ToArray();
        }

        private static string ExpectedProductAssembly(string relative)
        {
            if (relative.StartsWith("Assets/LiteGame/App/Contracts/", StringComparison.Ordinal))
                return AppContractsAssembly;
            if (relative.StartsWith("Assets/LiteGame/App/", StringComparison.Ordinal))
                return "LiteGame.App";
            if (relative.StartsWith("Assets/LiteGame/HotFramework/", StringComparison.Ordinal))
                return "LiteGame.HotFramework";
            if (relative.StartsWith("Assets/LiteGame/Battle/", StringComparison.Ordinal))
                return relative.Contains("/Presentation/", StringComparison.Ordinal)
                    ? "LiteGame.Presentation.Battle"
                    : "LiteGame.Logic.Battle";
            if (relative.StartsWith("Assets/LiteGame/Business/", StringComparison.Ordinal))
                return relative.Contains("/Presentation/", StringComparison.Ordinal)
                    ? "LiteGame.Presentation.Business"
                    : "LiteGame.Logic.Business";
            return "LiteGame.App";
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
            string runtime = Path.Combine(RepoRoot(), "Assets/LiteFramework");
            var ports = Directory.EnumerateFiles(runtime, "*.cs", SearchOption.AllDirectories)
                .Where(file => Regex.IsMatch(File.ReadAllText(file), @"(?m)^\s*public\s+interface\s+\w")).ToArray();
            Assert.NotEmpty(ports);
            foreach (string port in ports)
            {
                string relative = Path.GetRelativePath(RepoRoot(), port).Replace('\\', '/');
                string expected = relative.StartsWith("Assets/LiteFramework/Core/", StringComparison.Ordinal)
                    ? "LiteFramework.Core"
                    : "LiteFramework";
                Assert.Equal(expected, DeclaredAssemblyOwner(port));
            }
        }

        private static string DeclaredAssemblyOwner(string file)
        {
            for (var dir = new DirectoryInfo(Path.GetDirectoryName(file)); dir != null; dir = dir.Parent)
            {
                string[] definitions = Directory.GetFiles(dir.FullName, "*.asmdef");
                if (definitions.Length > 0)
                {
                    Assert.Single(definitions);
                    using var json = JsonDocument.Parse(File.ReadAllText(definitions[0]));
                    return json.RootElement.GetProperty("name").GetString();
                }
                string[] refs = Directory.GetFiles(dir.FullName, "*.asmref");
                if (refs.Length > 0)
                {
                    Assert.Single(refs);
                    using var json = JsonDocument.Parse(File.ReadAllText(refs[0]));
                    string reference = json.RootElement.GetProperty("reference").GetString();
                    return ResolveAssemblyReference(dir.FullName, reference);
                }
            }
            throw new InvalidOperationException("No assembly owner: " + file);
        }

        private static string ResolveAssemblyReference(string startDir, string reference)
        {
            if (string.IsNullOrEmpty(reference) || !reference.StartsWith("GUID:", StringComparison.Ordinal))
                return reference;
            string guid = reference.Substring("GUID:".Length);
            var assetsDir = new DirectoryInfo(startDir);
            while (assetsDir != null && !string.Equals(assetsDir.Name, "Assets", StringComparison.OrdinalIgnoreCase))
                assetsDir = assetsDir.Parent;
            if (assetsDir == null) return reference;
            foreach (string meta in Directory.EnumerateFiles(assetsDir.FullName, "*.asmdef.meta", SearchOption.AllDirectories))
            {
                if (!File.ReadAllText(meta).Contains("guid: " + guid, StringComparison.Ordinal)) continue;
                string asmdef = meta.Substring(0, meta.Length - ".meta".Length);
                using var json = JsonDocument.Parse(File.ReadAllText(asmdef));
                return json.RootElement.GetProperty("name").GetString();
            }
            return reference;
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
