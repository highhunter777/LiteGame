using LiteGame.HotFramework.UI.Pages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LiteGame.App.UI;
using LiteGame.Editor.Toolchain.Contracts;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Editor.UI
{
    internal static class UIBindingGenerator
    {
        private const string MenuPath = "LiteGame/UI/生成 UI 绑定";
        private const string FailureTitle = "UI 绑定生成失败";

        [MenuItem(MenuPath)]
        private static void GenerateFromMenu()
        {
            ToolResult result = Generate(GetSelectedPrefabPath());
            EditorUtility.DisplayDialog(result.Summary, result.Details, "确定");
        }

        [MenuItem(MenuPath, true)]
        private static bool CanGenerateFromMenu() =>
            !EditorApplication.isPlayingOrWillChangePlaymode && GetSelectedPrefabPath() != null;

        private static string GetSelectedPrefabPath()
        {
            if (Selection.objects.Length != 1 || !(Selection.activeObject is GameObject asset) ||
                !AssetDatabase.IsMainAsset(asset) || PrefabUtility.GetPrefabAssetType(asset) != PrefabAssetType.Regular)
                return null;

            return AssetDatabase.GetAssetPath(asset);
        }

        internal static ToolResult Generate(string prefabPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return ToolResult.Failed(FailureTitle, "请在编辑态运行。");

            GameObject asset = string.IsNullOrEmpty(prefabPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (asset == null || PrefabUtility.GetPrefabAssetType(asset) != PrefabAssetType.Regular ||
                PrefabUtility.IsPartOfImmutablePrefab(asset))
                return ToolResult.Failed(FailureTitle, "请在 Project 面板选择单个已保存的普通页面 Prefab。");

            prefabPath = AssetDatabase.GetAssetPath(asset);
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == prefabPath && stage.scene.isDirty)
                return ToolResult.Failed(FailureTitle, "请先保存 Prefab Mode 中的修改。");

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
                return ToolResult.Failed(FailureTitle, $"无法加载 {prefabPath}。");

            try
            {
                return BindAndSave(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static ToolResult BindAndSave(GameObject root, string prefabPath)
        {
            if (root.GetComponent<Canvas>() == null || root.GetComponent<CanvasGroup>() == null)
                return ToolResult.Failed(FailureTitle, "页面根节点必须有 Canvas 和 CanvasGroup。");

            PageLogicBase[] logic = root.GetComponentsInChildren<PageLogicBase>(true);
            GameObject[] ownNodes = EnumerateOwnNodes(root.transform).ToArray();
            if (logic.Length != 1 || !ownNodes.Contains(logic[0].gameObject))
                return ToolResult.Failed(FailureTitle, "页面必须有且仅有一个自有的 PageLogicBase 组件。");

            var unresolved = new List<string>();
            var ambiguities = new List<string>();
            PageLogicBase pageLogic = logic[0];
            using var serialized = new SerializedObject(pageLogic);
            int bound = 0;
            foreach (FieldInfo field in BindingFields(pageLogic.GetType()))
            {
                SerializedProperty property = serialized.FindProperty(field.Name);
                if (property == null || property.propertyType != SerializedPropertyType.ObjectReference ||
                    property.objectReferenceValue != null)
                    continue;

                string targetName = GetTargetName(field);
                if (targetName == null)
                {
                    unresolved.Add($"{field.Name}（{field.FieldType.Name} 需要手工绑定）");
                    continue;
                }

                GameObject[] nodes = ownNodes.Where(node => string.Equals(node.name, targetName, StringComparison.Ordinal)).ToArray();
                if (nodes.Length > 1)
                {
                    ambiguities.Add($"{field.Name} 找到 {nodes.Length} 个同名节点「{targetName}」。");
                    continue;
                }

                Component[] targets = nodes.Length == 1 ? nodes[0].GetComponents(field.FieldType) : Array.Empty<Component>();
                if (targets.Length == 0)
                    unresolved.Add($"{field.Name}（未找到「{targetName}」上的 {field.FieldType.Name}）");
                else if (targets.Length > 1)
                    ambiguities.Add($"{field.Name} 在「{targetName}」上找到 {targets.Length} 个匹配组件。");
                else
                {
                    property.objectReferenceValue = targets[0];
                    bound++;
                }
            }

            string unboundDetails = unresolved.Count == 0 ? string.Empty : "\n仍为空的字段：\n" + string.Join("\n", unresolved);
            if (ambiguities.Count > 0)
                return ToolResult.Failed(FailureTitle, "存在歧义，未保存。\n" + string.Join("\n", ambiguities) + unboundDetails);

            if (bound > 0)
            {
                if (!serialized.ApplyModifiedPropertiesWithoutUndo())
                    return ToolResult.Failed(FailureTitle, "无法应用绑定，未保存。");

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool saved);
                if (!saved)
                    return ToolResult.Failed(FailureTitle, $"无法保存 {prefabPath}。");
            }

            string summary = bound == 0 ? "未新增 UI 绑定" : $"已生成 {bound} 项 UI 绑定";
            string details = prefabPath + unboundDetails;
            return unresolved.Count == 0 ? ToolResult.Success(summary, details) : ToolResult.Warning(summary, details);
        }

        private static IEnumerable<GameObject> EnumerateOwnNodes(Transform node)
        {
            yield return node.gameObject;
            foreach (Transform child in node)
            {
                if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
                    continue;

                foreach (GameObject descendant in EnumerateOwnNodes(child))
                    yield return descendant;
            }
        }

        private static IEnumerable<FieldInfo> BindingFields(Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (; typeof(PageLogicBase).IsAssignableFrom(type); type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(flags))
                {
                    if (!field.IsInitOnly && !field.IsNotSerialized && field.IsDefined(typeof(SerializeField), false) &&
                        (typeof(Component).IsAssignableFrom(field.FieldType) || field.FieldType == typeof(GameObject)))
                        yield return field;
                }
            }
        }

        private static string GetTargetName(FieldInfo field)
        {
            Type type = field.FieldType;
            string role;
            string suffix = type.Name;
            if (type == typeof(Button)) role = "Btn";
            else if (type == typeof(TMP_Text) || type == typeof(TextMeshProUGUI) || type == typeof(Text))
            {
                role = "Txt";
                suffix = "Text";
            }
            else if (type == typeof(Dropdown)) role = "Ddl";
            else if (type == typeof(Slider)) role = "Sld";
            else if (type == typeof(Toggle)) role = "Tgl";
            else if (type == typeof(Image)) role = "Img";
            else return null;

            string semantic = field.Name[0] == '_' ? field.Name.Substring(1) : field.Name;
            if (semantic.EndsWith(suffix, StringComparison.Ordinal))
                semantic = semantic.Substring(0, semantic.Length - suffix.Length);

            return semantic.Length == 0 ? null : $"{role}_{char.ToUpperInvariant(semantic[0])}{semantic.Substring(1)}";
        }
    }
}
