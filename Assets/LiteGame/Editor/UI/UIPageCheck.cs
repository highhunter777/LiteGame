using LiteGame.HotFramework.UI.Pages;
using System;
using System.Collections.Generic;
using LiteGame.App.Pages;
using LiteGame.Editor.Toolchain.Contracts;
using UnityEditor;
using UnityEngine;

namespace LiteGame.Editor.UI
{
    internal static class UIPageCheck
    {
        [MenuItem("LiteGame/UI/检查 UI 页面")]
        private static void CheckFromMenu()
        {
            ToolResult result = Run();
            EditorUtility.DisplayDialog(result.Summary, result.Details, "确定");
        }

        internal static ToolResult Run()
        {
            var errors = new List<string>();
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

                PageLogicBase[] logic = root.GetComponentsInChildren<PageLogicBase>(true);
                if (root.name.StartsWith("Page_", StringComparison.Ordinal) && logic.Length == 0)
                    errors.Add($"{label} 缺少页面逻辑组件。");
                if (logic.Length > 1)
                    errors.Add($"{label} 有多个页面逻辑组件。");
                foreach (PageLogicBase component in logic)
                    component.ValidateBindings(field => errors.Add($"{label} 缺少 {component.GetType().Name}.{field} 引用。"));

                foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                {
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) > 0)
                    {
                        string path = node == root.transform
                            ? root.name
                            : AnimationUtility.CalculateTransformPath(node, root.transform);
                        errors.Add($"{label} 的节点「{path}」存在丢失脚本。");
                    }
                }
            }

            return errors.Count == 0
                ? ToolResult.Success("UI 页面检查通过", $"共检查 {pages.Count} 个页面。")
                : ToolResult.Failed($"UI 页面检查失败，共 {errors.Count} 项", string.Join("\n", errors));
        }
    }
}
