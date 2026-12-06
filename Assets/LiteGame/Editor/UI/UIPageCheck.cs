using LiteGame.HotFramework.UI.Mvp;
using System;
using System.Collections.Generic;
using LiteGame.App.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Editor.UI
{
    internal readonly struct UiToolResult
    {
        public readonly bool Ok;
        public readonly string Summary;
        public readonly string Details;
        private UiToolResult(bool ok, string summary, string details) { Ok = ok; Summary = summary; Details = details; }
        public static UiToolResult Success(string summary, string details = "") => new UiToolResult(true, summary, details);
        public static UiToolResult Warning(string summary, string details = "") => new UiToolResult(true, summary, details);
        public static UiToolResult Failed(string summary, string details = "") => new UiToolResult(false, summary, details);
    }

    internal static class UIPageCheck
    {
        [MenuItem("LiteGame/UI/检查 UI 页面")]
        private static void CheckFromMenu()
        {
            UiToolResult result = Run();
            EditorUtility.DisplayDialog(result.Summary, result.Details, "确定");
        }

        internal static UiToolResult Run()
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            var ids = new HashSet<int>();
            var layersByPrefab = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
            var pages = UIPageDirectory.Instance.All;

            foreach (var page in pages)
            {
                if (page == null)
                {
                    errors.Add("页面目录含空条目。");
                    continue;
                }

                string label = $"页面 {page.Id} ({page.Location})";
                if (page.Id <= 0 || !ids.Add(page.Id))
                    errors.Add($"{label} 的 ID 无效或重复。");
                if (string.IsNullOrWhiteSpace(page.Location))
                {
                    errors.Add($"{label} 缺少 Prefab 路径。");
                    continue;
                }

                if (!layersByPrefab.TryGetValue(page.Location, out var layers))
                {
                    layers = new HashSet<int>();
                    layersByPrefab.Add(page.Location, layers);
                }
                if (!layers.Add(page.Layer))
                    errors.Add($"{label} 在同一层重复登记。");

                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(page.Location);
                if (root == null || PrefabUtility.GetPrefabAssetType(root) == PrefabAssetType.NotAPrefab)
                {
                    errors.Add($"{label} 未找到已保存的 Prefab。");
                    continue;
                }
                if (root.GetComponent<Canvas>() == null)
                    errors.Add($"{label} 的根节点缺少 Canvas。");
                if (root.GetComponent<CanvasGroup>() == null)
                    errors.Add($"{label} 的根节点缺少 CanvasGroup。");

                PageViewBase[] views = root.GetComponentsInChildren<PageViewBase>(true);
                if (root.name.StartsWith("Page_", StringComparison.Ordinal) && views.Length == 0)
                    errors.Add($"{label} 缺少页面视图组件（PageViewBase）。");
                if (views.Length > 1)
                    errors.Add($"{label} 有多个页面视图组件。");
                foreach (PageViewBase component in views)
                    component.ValidateBindings(field => errors.Add($"{label} 缺少 {component.GetType().Name}.{field} 引用。"));

                foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                {
                    string path = node == root.transform
                        ? root.name
                        : AnimationUtility.CalculateTransformPath(node, root.transform);

                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) > 0)
                        errors.Add($"{label} 的节点「{path}」存在丢失脚本。");

                    if (node is RectTransform rt && Mathf.Abs(rt.anchoredPosition3D.z) > 0.001f)
                        warnings.Add($"{label} 的节点「{path}」Z 值非 0（{rt.anchoredPosition3D.z:F2}），可能打断合批。");

                    if (node.TryGetComponent<Image>(out var img) && img.raycastTarget && img.color.a <= 0.001f && img.sprite == null)
                        warnings.Add($"{label} 的节点「{path}」使用全透明 Image 接射线，建议改用 NonDrawingGraphic 消除 Overdraw。");

                    if (node.TryGetComponent<Mask>(out _))
                        warnings.Add($"{label} 的节点「{path}」使用 Stencil Mask，矩形裁剪建议改用 RectMask2D。");

                    if (node is RectTransform && node.TryGetComponent<Animator>(out _))
                        warnings.Add($"{label} 的节点「{path}」挂有 Animator，可能每帧触发 Canvas 重建，建议改用 UIFx/UIMotionPlayer。");
                }
            }

            if (errors.Count > 0)
                return UiToolResult.Failed($"UI 页面检查失败，共 {errors.Count} 项错误", string.Join("\n", errors));

            if (warnings.Count > 0)
                return UiToolResult.Warning($"UI 页面检查通过（含 {warnings.Count} 条性能提示）",
                    $"共检查 {pages.Count} 个页面。\n" + string.Join("\n", warnings));

            return UiToolResult.Success("UI 页面检查通过", $"共检查 {pages.Count} 个页面，无性能告警。");
        }
    }
}
