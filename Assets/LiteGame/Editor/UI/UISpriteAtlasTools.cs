using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace LiteGame.Editor.UI
{
    /// <summary>
    /// 轻量 UI SpriteAtlas 图集基建工具：按 Common + 模块分拆生成/同步图集资产并触发打包验证。
    /// 独立全屏大图（如 Assets/ShareResource/UI/Maps）与 Shader 噪声纹理（Widgets/Textures）不进图集。
    /// </summary>
    internal static class UISpriteAtlasTools
    {
        public const string AtlasDirectory = "Assets/ShareResource/UI/Atlases";

        private readonly struct AtlasSpec
        {
            public readonly string FileName;
            public readonly string[] SourceFolders;

            public AtlasSpec(string fileName, params string[] sourceFolders)
            {
                FileName = fileName;
                SourceFolders = sourceFolders;
            }
        }

        private static readonly AtlasSpec[] Specs =
        {
            new AtlasSpec(
                "Atlas_UI_Common.spriteatlas",
                "Assets/ShareResource/UI/Techwear/Sprites",
                "Assets/ShareResource/UI/Backport/Sprites",
                "Assets/ShareResource/UI/Icons/Loading",
                "Assets/ShareResource/UI/Icons/Hud",
                "Assets/ShareResource/UI/Icons/Crosshair"),
            new AtlasSpec(
                "Atlas_UI_Weapons.spriteatlas",
                "Assets/ShareResource/UI/Icons/Weapons"),
            new AtlasSpec(
                "Atlas_UI_BattleScope.spriteatlas",
                "Assets/LiteGame/Battle/Content/Hud/Scope"),
        };

        [MenuItem("LiteGame/UI/重建 UI 图集")]
        private static void RebuildFromMenu()
        {
            UiToolResult result = RebuildAll(packNow: true);
            EditorUtility.DisplayDialog(result.Summary, result.Details, "确定");
        }

        internal static UiToolResult RebuildAll(bool packNow = true)
        {
            if (EditorSettings.spritePackerMode == SpritePackerMode.Disabled)
                EditorSettings.spritePackerMode = SpritePackerMode.AlwaysOnAtlas;

            EnsureFolder(AtlasDirectory);

            var lines = new List<string>();
            for (int i = 0; i < Specs.Length; i++)
            {
                AtlasSpec spec = Specs[i];
                string atlasPath = $"{AtlasDirectory}/{spec.FileName}";
                SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                bool created = false;
                if (atlas == null)
                {
                    atlas = new SpriteAtlas();
                    AssetDatabase.CreateAsset(atlas, atlasPath);
                    created = true;
                }

                ConfigureAtlas(atlas);

                UnityEngine.Object[] existing = atlas.GetPackables();
                if (existing != null && existing.Length > 0)
                    atlas.Remove(existing);

                var packables = new List<UnityEngine.Object>();
                for (int j = 0; j < spec.SourceFolders.Length; j++)
                {
                    string folder = spec.SourceFolders[j];
                    if (!AssetDatabase.IsValidFolder(folder)) continue;
                    DefaultAsset folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);
                    if (folderAsset != null) packables.Add(folderAsset);
                }

                if (packables.Count > 0)
                    atlas.Add(packables.ToArray());

                EditorUtility.SetDirty(atlas);
                lines.Add($"{(created ? "[新建]" : "[同步]")} {atlasPath}（收录 {packables.Count} 个目录）");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (packNow)
                SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);

            return UiToolResult.Success(
                $"UI 图集已重建（{Specs.Length} 张）",
                string.Join("\n", lines));
        }

        private static void ConfigureAtlas(SpriteAtlas atlas)
        {
            atlas.SetIncludeInBuild(true);

            var packing = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                enableRotation = false,
                enableTightPacking = false,
                enableAlphaDilation = true,
                padding = 4,
            };
            atlas.SetPackingSettings(packing);

            var texture = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear,
            };
            atlas.SetTextureSettings(texture);

            var platform = atlas.GetPlatformSettings("DefaultTexturePlatform");
            platform.maxTextureSize = 2048;
            platform.textureCompression = TextureImporterCompression.Compressed;
            platform.crunchedCompression = false;
            atlas.SetPlatformSettings(platform);
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
