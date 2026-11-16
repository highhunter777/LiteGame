using System;
using System.Collections.Generic;
using System.IO;
using UnityEditorInternal;
using HybridCLR.Commands;
using HybridCLR.Installer;
using HybridCLR.Settings;
using UnityEditor;
using UnityEngine;

namespace LiteGame.Editor
{
    /// <summary>HybridCLR 安装/状态/生成入口；构建机与 CI 以 -executeMethod 调用。</summary>
    public static class HybridCLRTool
    {
        private const string RetiredTablesAssembly = "Luban.Tables";
        private const string HotRoot = "Assets/StreamingAssets/HybridCLR";
        private static readonly string[] RequiredHotAssemblies = { "LiteSim", "LiteSync", "LiteGame" };
        private static readonly string[] DevelopmentHotAssemblies =
        {
            "LiteGame.Adapters.Dev", "RoomServer.Runtime", "RoomServer.Application.Runtime",
        };

        [Serializable]
        private sealed class AssemblyDefinitionName
        {
            public string name;
        }

        [MenuItem("LiteGame/HybridCLR/Mark Hot Assemblies")]
        public static void MarkHotAssemblies()
        {
            string[] names = ConfigureHotAssemblies(EditorUserBuildSettings.development);
            Debug.Log($"[hclr] hot assemblies: {string.Join(", ", names)}");
            ExitIfBatch(0);
        }

        private static bool IncludeAssembly(string name, bool development)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0 || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"[hclr] invalid assembly name: {name}");
            return name != RetiredTablesAssembly
                && (development || Array.IndexOf(DevelopmentHotAssemblies, name) < 0);
        }

        /// <summary>按构建通道同步清单，保留有效 asmdef 引用；表读码由 LiteGame 同编。</summary>
        public static string[] ConfigureHotAssemblies(bool development)
        {
            HybridCLRSettings settings = HybridCLRSettings.instance;
            var definitions = new List<AssemblyDefinitionAsset>();
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (AssemblyDefinitionAsset definition in settings.hotUpdateAssemblyDefinitions ?? Array.Empty<AssemblyDefinitionAsset>())
            {
                if (definition == null)
                    throw new InvalidOperationException("[hclr] unresolved hot assembly definition reference");
                string name = JsonUtility.FromJson<AssemblyDefinitionName>(definition.text)?.name;
                if (IncludeAssembly(name, development) && seen.Add(name))
                    definitions.Add(definition);
            }
            foreach (string name in settings.hotUpdateAssemblies ?? Array.Empty<string>())
                if (IncludeAssembly(name, development) && seen.Add(name)) names.Add(name);
            foreach (string name in RequiredHotAssemblies)
                if (seen.Add(name)) names.Add(name);
            if (development)
                foreach (string name in DevelopmentHotAssemblies)
                    if (seen.Add(name)) names.Add(name);
            var preserved = new List<string>();
            foreach (string name in settings.preserveHotUpdateAssemblies ?? Array.Empty<string>())
            {
                if (!IncludeAssembly(name, development)) continue;
                if (!seen.Add(name))
                    throw new InvalidOperationException($"[hclr] duplicate preserved hot assembly: {name}");
                preserved.Add(name);
            }
            settings.enable = true;
            settings.hotUpdateAssemblyDefinitions = definitions.ToArray();
            settings.hotUpdateAssemblies = names.ToArray();
            settings.preserveHotUpdateAssemblies = preserved.ToArray();
            HybridCLRSettings.Save();
            return HybridCLR.SettingsUtil.HotUpdateAssemblyNamesExcludePreserved.ToArray();
        }

        /// <summary>生成并精确发布本通道热更件；previous 槽保留用于回滚。</summary>
        public static string GenerateAndPublish(BuildTarget target, bool development)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new InvalidOperationException("[hclr] active build target differs from profile");
            if (!new InstallerController().HasInstalledHybridCLR())
                throw new InvalidOperationException("[hclr] not installed; run: python scripts/build/hybridclr.py install");
            EditorUserBuildSettings.development = development;
            string[] names = ConfigureHotAssemblies(development);
            string output = HybridCLR.SettingsUtil.GetHotUpdateDllsOutputDirByTarget(target);
            if (Directory.Exists(output))
                foreach (string dll in Directory.GetFiles(output, "*.dll")) File.Delete(dll);
            PrebuildCommand.GenerateAll();
            foreach (string name in names)
                if (!File.Exists(Path.Combine(output, name + ".dll")))
                    throw new FileNotFoundException($"[hclr] required hot DLL missing: {name}", Path.Combine(output, name + ".dll"));
            PublishSlot(output, HotRoot + "/hot", names);
            PublishSlot(output, HotRoot + "/hot.builtin", names);
            return "published:" + string.Join(",", names);
        }

        private static void EnsureAssetFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureAssetFolder(parent);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(path))))
                throw new IOException($"[hclr] could not create asset folder: {path}");
        }

        private static void PublishSlot(string output, string destination, string[] names)
        {
            EnsureAssetFolder(destination);
            var expected = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in names) expected.Add(name + ".dll.bytes");
            foreach (string stale in Directory.GetFiles(destination, "*.dll.bytes"))
            {
                if (expected.Contains(Path.GetFileName(stale))) continue;
                string asset = stale.Replace('\\', '/');
                if (!AssetDatabase.DeleteAsset(asset))
                    throw new IOException($"[hclr] could not delete stale asset: {asset}");
            }
            foreach (string name in names)
            {
                string asset = destination + "/" + name + ".dll.bytes";
                File.Copy(Path.Combine(output, name + ".dll"), asset, true);
                AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        [MenuItem("LiteGame/HybridCLR/Generate For Commit")]
        public static void GenerateForCommit()
        {
            InstallerController installer = new InstallerController();
            if (!installer.HasInstalledHybridCLR())
            {
                Debug.LogError("[hclr] not installed; run: python scripts/build/hybridclr.py install");
                ExitIfBatch(2);
                return;
            }
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            ConfigureHotAssemblies(EditorUserBuildSettings.development);
            CompileDllCommand.CompileDll(target, EditorUserBuildSettings.development);
            Il2CppDefGeneratorCommand.GenerateIl2CppDef();
            LinkGeneratorCommand.GenerateLinkXml(target);
            Debug.Log("[hclr] link/def generated for commit");
            ExitIfBatch(0);
        }

        [MenuItem("LiteGame/HybridCLR/Status")]
        public static void Status()
        {
            InstallerController installer = new InstallerController();
            Debug.Log($"[hclr] pkg={installer.PackageVersion} hclr={installer.HybridclrLocalVersion} "
                      + $"il2cppPlus={installer.Il2cppPlusLocalVersion} installed={installer.HasInstalledHybridCLR()}");
            ExitIfBatch(installer.HasInstalledHybridCLR() ? 0 : 1);
        }

        [MenuItem("LiteGame/HybridCLR/Install")]
        public static void Install()
        {
            InstallerController installer = new InstallerController();
            if (!installer.HasInstalledHybridCLR())
            {
                installer.InstallDefaultHybridCLR();
            }
            Debug.Log($"[hclr] installed={installer.HasInstalledHybridCLR()}");
            ExitIfBatch(installer.HasInstalledHybridCLR() ? 0 : 2);
        }

        public static void GenerateAll()
        {
            InstallerController installer = new InstallerController();
            if (!installer.HasInstalledHybridCLR())
            {
                throw new InvalidOperationException("[hclr] not installed; run: python scripts/build/hybridclr.py install");
            }
            ConfigureHotAssemblies(EditorUserBuildSettings.development);
            PrebuildCommand.GenerateAll();
            Debug.Log("[hclr] generate all ok");
            ExitIfBatch(0);
        }

        private static void ExitIfBatch(int code)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }
    }
}
