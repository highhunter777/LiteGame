using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using HybridCLR;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Loading;
using UnityEngine;

namespace LiteGame.Bootstrap
{
    /// <summary>
    /// 热更代码装载器：优先从已更新的 YooAsset 内容包加载最新热更 DLL（实现代码/资源/配置三合一热更），
    /// 缺失时回落本地 StreamingAssets/HybridCLR 内置槽。
    /// </summary>
    public static class HotUpdateLoader
    {
        public const string ManifestFileName = "load-order.json";
        public const string AotMetadataSlot = "HybridCLR/aot";
        public const string ContentHotDir = "Assets/GameData/HotUpdate";
        public const string ContentManifestLocation = ContentHotDir + "/" + ManifestFileName;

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

        /// <summary>优先从已就绪的 YooAsset 内容包装载热更 DLL，未包含代码包时回落本地内置槽。</summary>
        public static async UniTask<bool> TryEnsureLoadedAsync(IContentService content, CancellationToken ct = default)
        {
            if (ActiveSlot != null) return true;
            if (_loadStarted) throw new InvalidOperationException("Hot assembly loading already failed in this process.");

            if (content is { IsInitialized: true } && content is IContentLocationCatalog catalog
                && catalog.IsLocationValid(ContentManifestLocation))
            {
                try
                {
                    if (await TryLoadFromContentAsync(content, ct))
                        return true;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (!_loadStarted)
                {
                    Log.Warning($"[HotUpdate] YooAsset 代码包预检未通过，回落本地内置槽：{ex.Message}", LogTag.Bootstrap);
                }
            }

            return TryEnsureLoaded();
        }

        /// <summary>从本地 StreamingAssets/HybridCLR 槽位装载（内置包或回落路径）。</summary>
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
                    staged = PreflightDisk(dir, manifest);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    Log.Warning($"[HotUpdate] preflight rejected {slot}: {e.Message}", LogTag.Bootstrap);
                    continue;
                }

                CommitLoad(slot, manifest, staged);
                return true;
            }

            Log.Warning("[HotUpdate] no slot passed preflight", LogTag.Bootstrap);
            return false;
        }

        private static async UniTask<bool> TryLoadFromContentAsync(IContentService content, CancellationToken ct)
        {
            string manifestJson;
            using (AssetLease<TextAsset> lease = await content.AcquireAsync<TextAsset>(ContentManifestLocation, ct: ct))
                manifestJson = lease.Asset != null ? lease.Asset.text : null;

            SlotManifest manifest = !string.IsNullOrWhiteSpace(manifestJson)
                ? JsonUtility.FromJson<SlotManifest>(manifestJson)
                : null;
            SlotManifest.Entry[] entries = manifest?.Assemblies;
            if (entries == null || entries.Length == 0)
                throw new IOException($"Empty YooAsset hot manifest: {ContentManifestLocation}");

            var staged = new byte[entries.Length][];
            using (var hasher = new ContentHash.Hasher())
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    SlotManifest.Entry entry = entries[i];
                    if (string.IsNullOrEmpty(entry?.FileName))
                        throw new IOException($"Invalid entry at index {i} in {ContentManifestLocation}");

                    string assetLocation = $"{ContentHotDir}/{entry.FileName}";
                    byte[] bytes;
                    using (AssetLease<TextAsset> dllLease = await content.AcquireAsync<TextAsset>(assetLocation, ct: ct))
                        bytes = dllLease.Asset != null ? dllLease.Asset.bytes : null;

                    if (bytes == null || bytes.Length == 0 || !ContentHash.HexEquals(hasher.ComputeHex(bytes), entry.Sha256))
                        throw new IOException($"Assembly digest mismatch in YooAsset: {entry.FileName}");

                    staged[i] = bytes;
                }
            }

            CommitLoad("yooasset", manifest, staged);
            return true;
        }

        private static void CommitLoad(string source, SlotManifest manifest, byte[][] staged)
        {
#if ENABLE_IL2CPP
            string metadataDir = Path.Combine(Application.streamingAssetsPath, AotMetadataSlot);
            SlotManifest metadata = JsonUtility.FromJson<SlotManifest>(File.ReadAllText(Path.Combine(metadataDir, ManifestFileName)));
            byte[][] metadataImages = PreflightDisk(metadataDir, metadata, allowEmpty: true);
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
                    string message = $"[HotUpdate] load failed in {source}: {manifest.Assemblies[i].FileName}";
                    Log.Error(e, message, LogTag.Bootstrap);
                    throw new InvalidOperationException(message, e);
                }
            }

            Count = staged.Length;
            ActiveSlot = source;
            Log.Info($"[HotUpdate] loaded {Count} assembly(ies) from {source}", LogTag.Bootstrap);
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

        private static byte[][] PreflightDisk(string dir, SlotManifest manifest, bool allowEmpty = false)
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
