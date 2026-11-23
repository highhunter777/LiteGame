using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HybridCLR;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Version;
using UnityEngine;

namespace LiteGame.Bootstrap
{
    /// <summary>Preflight slots in priority order before loading any hot assembly.</summary>
    public static class HotUpdateLoader
    {
        public const string ManifestFileName = "load-order.json";
        public const string AotMetadataSlot = "HybridCLR/aot";

        [Serializable]
        public sealed class SlotManifest
        {
            public Entry[] Assemblies;

            [Serializable]
            public sealed class Entry
            {
                public string FileName;
                public string Sha256;
            }
        }

        private static readonly string[] Slots = { "HybridCLR/hot", "HybridCLR/hot.previous", "HybridCLR/hot.builtin" };
        private static bool _loadStarted;

        public static int Count { get; private set; }
        public static string ActiveSlot { get; private set; }

        /// <summary>Returns false if no slot passes preflight. Load failures terminate this boot attempt.</summary>
        public static bool TryEnsureLoaded()
        {
            if (ActiveSlot != null) return true;
            if (_loadStarted) throw new InvalidOperationException("Hot assembly loading already failed in this process.");

            foreach (string slot in Slots)
            {
                string dir = Path.Combine(Application.streamingAssetsPath, slot);
                if (!Directory.Exists(dir)) continue;

                SlotManifest manifest;
                byte[][] staged;
                try
                {
                    manifest = JsonUtility.FromJson<SlotManifest>(File.ReadAllText(Path.Combine(dir, ManifestFileName)));
                    staged = Preflight(dir, manifest);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    Log.Warning($"[HotUpdate] preflight rejected {slot}: {e.Message}", LogTag.Bootstrap);
                    continue;
                }

#if ENABLE_IL2CPP
                string metadataDir = Path.Combine(Application.streamingAssetsPath, AotMetadataSlot);
                SlotManifest metadata = JsonUtility.FromJson<SlotManifest>(File.ReadAllText(Path.Combine(metadataDir, ManifestFileName)));
                byte[][] metadataImages = Preflight(metadataDir, metadata, allowEmpty: true);
#endif
                _loadStarted = true;
#if ENABLE_IL2CPP
                RegisterMetadata(metadata, metadataImages);
#endif
                for (int i = 0; i < staged.Length; i++)
                {
                    try
                    {
                        Assembly.Load(staged[i]);
                    }
                    catch (Exception e)
                    {
                        string message = $"[HotUpdate] load failed in {slot}: {manifest.Assemblies[i].FileName}";
                        Log.Error(e, message, LogTag.Bootstrap);
                        throw new InvalidOperationException(message, e);
                    }
                }

                Count = staged.Length;
                ActiveSlot = slot;
                Log.Info($"[HotUpdate] loaded {Count} assembly(ies) from {slot}", LogTag.Bootstrap);
                return true;
            }

            Log.Warning("[HotUpdate] no slot passed preflight", LogTag.Bootstrap);
            return false;
        }

#if ENABLE_IL2CPP
        private static void RegisterMetadata(SlotManifest manifest, byte[][] images)
        {
            for (int i = 0; i < images.Length; i++)
            {
                var result = RuntimeApi.LoadMetadataForAOTAssembly(images[i], HomologousImageMode.SuperSet);
                if (result != LoadImageErrorCode.OK)
                    throw new InvalidOperationException($"[HotUpdate] AOT metadata registration failed: {manifest.Assemblies[i].FileName} ({result})");
            }
            Log.Info($"[HotUpdate] registered {images.Length} AOT metadata image(s)", LogTag.Bootstrap);
        }
#endif

        private static byte[][] Preflight(string dir, SlotManifest manifest, bool allowEmpty = false)
        {
            SlotManifest.Entry[] entries = manifest?.Assemblies;
            if (entries == null || (entries.Length == 0 && !allowEmpty))
                throw new IOException($"Empty assembly manifest: {dir}");

            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string path in Directory.GetFiles(dir, "*.dll.bytes")) files.Add(Path.GetFileName(path), path);
            var bytes = new byte[entries.Length][];
            using var hasher = new ContentHash.Hasher();
            for (int i = 0; i < entries.Length; i++)
            {
                SlotManifest.Entry entry = entries[i];
                if (string.IsNullOrEmpty(entry?.FileName) || !files.Remove(entry.FileName, out string path))
                    throw new IOException($"Missing or duplicate assembly: {entry?.FileName}");

                bytes[i] = File.ReadAllBytes(path);
                if (bytes[i].Length == 0 || !ContentHash.HexEquals(hasher.ComputeHex(bytes[i]), entry.Sha256))
                    throw new IOException($"Assembly digest mismatch: {entry.FileName}");
            }
            if (files.Count != 0) throw new IOException($"Slot contains unlisted assemblies: {dir}");
            return bytes;
        }
    }
}
