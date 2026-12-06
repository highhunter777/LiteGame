using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Widgets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Editor.UI
{
    internal readonly struct UIControlRule
    {
        public readonly string Prefix;
        public readonly Type ComponentType;
        public readonly string TypeDisplayName;
        public readonly string FieldSuffix;

        public UIControlRule(string prefix, Type componentType, string typeDisplayName, string fieldSuffix)
        {
            Prefix = prefix;
            ComponentType = componentType;
            TypeDisplayName = typeDisplayName;
            FieldSuffix = fieldSuffix;
        }
    }

    internal static class UIBindingGenerator
    {
        private const string MenuPath = "LiteGame/UI/生成 UI 绑定";
        private const string FailureTitle = "UI 绑定生成失败";

        internal static readonly UIControlRule[] ControlRules =
        {
            new UIControlRule("Btn_", typeof(Button), "Button", "Button"),
            new UIControlRule("Txt_", typeof(TMP_Text), "TMP_Text", "Text"),
            new UIControlRule("Img_", typeof(Image), "Image", "Image"),
            new UIControlRule("Cot_", typeof(RectTransform), "RectTransform", "Container"),
            new UIControlRule("Sld_", typeof(Slider), "Slider", "Slider"),
            new UIControlRule("Tgl_", typeof(Toggle), "Toggle", "Toggle"),
            new UIControlRule("Ddl_", typeof(Dropdown), "Dropdown", "Dropdown"),
            new UIControlRule("Inp_", typeof(TMP_InputField), "TMP_InputField", "InputField"),
            new UIControlRule("Lst_", typeof(SimpleListView), "SimpleListView", "List"),
        };

        [MenuItem(MenuPath)]
        private static void GenerateFromMenu()
        {
            UiToolResult result = Generate(GetSelectedPrefabPath());
            EditorUtility.DisplayDialog(result.Summary, result.Details, "确定");
        }

        [MenuItem(MenuPath, true)]
        private static bool CanGenerateFromMenu() =>
            !EditorApplication.isPlayingOrWillChangePlaymode && GetSelectedPrefabPath() != null;

        internal static string GetSelectedPrefabPath()
        {
            if (Selection.objects.Length != 1 || !(Selection.activeObject is GameObject asset) ||
                !AssetDatabase.IsMainAsset(asset) || PrefabUtility.GetPrefabAssetType(asset) != PrefabAssetType.Regular)
                return null;

            return AssetDatabase.GetAssetPath(asset);
        }

        internal static UiToolResult Generate(string prefabPath, Type attachViewTypeIfMissing = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return UiToolResult.Failed(FailureTitle, "请在编辑态运行。");

            GameObject asset = string.IsNullOrEmpty(prefabPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (asset == null || PrefabUtility.GetPrefabAssetType(asset) != PrefabAssetType.Regular ||
                PrefabUtility.IsPartOfImmutablePrefab(asset))
                return UiToolResult.Failed(FailureTitle, "请在 Project 面板选择单个已保存的普通页面 Prefab。");

            prefabPath = AssetDatabase.GetAssetPath(asset);
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == prefabPath && stage.scene.isDirty)
                return UiToolResult.Failed(FailureTitle, "请先保存 Prefab Mode 中的修改。");

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
                return UiToolResult.Failed(FailureTitle, $"无法加载 {prefabPath}。");

            try
            {
                return BindAndSave(root, prefabPath, attachViewTypeIfMissing);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static UiToolResult BindAndSave(GameObject root, string prefabPath, Type attachViewTypeIfMissing)
        {
            if (root.GetComponent<Canvas>() == null || root.GetComponent<CanvasGroup>() == null)
                return UiToolResult.Failed(FailureTitle, "页面根节点必须有 Canvas 和 CanvasGroup。");

            PageViewBase[] views = root.GetComponentsInChildren<PageViewBase>(true);
            GameObject[] ownNodes = EnumerateOwnNodes(root.transform).ToArray();
            bool attachedNew = false;
            if (views.Length == 0 && attachViewTypeIfMissing != null && typeof(PageViewBase).IsAssignableFrom(attachViewTypeIfMissing))
            {
                PageViewBase added = (PageViewBase)root.AddComponent(attachViewTypeIfMissing);
                views = new[] { added };
                attachedNew = true;
            }
            if (views.Length != 1 || !ownNodes.Contains(views[0].gameObject))
                return UiToolResult.Failed(FailureTitle, "页面必须有且仅有一个自有的 PageViewBase 组件。");

            var unresolved = new List<string>();
            var ambiguities = new List<string>();
            PageViewBase pageView = views[0];
            using var serialized = new SerializedObject(pageView);
            int bound = 0;
            foreach (FieldInfo field in BindingFields(pageView.GetType()))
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

                GameObject[] nodes = ownNodes.Where(node =>
                    string.Equals(node.name, targetName, StringComparison.Ordinal) ||
                    string.Equals(node.name, targetName + "_Opt", StringComparison.Ordinal)).ToArray();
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
                return UiToolResult.Failed(FailureTitle, "存在歧义，未保存。\n" + string.Join("\n", ambiguities) + unboundDetails);

            if (bound > 0 || attachedNew)
            {
                if (!serialized.ApplyModifiedPropertiesWithoutUndo())
                    return UiToolResult.Failed(FailureTitle, "无法应用绑定，未保存。");

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool saved);
                if (!saved)
                    return UiToolResult.Failed(FailureTitle, $"无法保存 {prefabPath}。");
            }

            string summary = bound == 0 && !attachedNew
                ? "未新增 UI 绑定"
                : $"已生成 {bound} 项 UI 绑定" + (attachedNew ? $"（已挂载 {pageView.GetType().Name}）" : string.Empty);
            string details = prefabPath + unboundDetails;
            return unresolved.Count == 0 ? UiToolResult.Success(summary, details) : UiToolResult.Warning(summary, details);
        }

        internal static IEnumerable<GameObject> EnumerateOwnNodes(Transform root)
        {
            var templateRoots = new HashSet<Transform>();
            SimpleListView[] lists = root.GetComponentsInChildren<SimpleListView>(true);
            for (int i = 0; i < lists.Length; i++)
                if (lists[i].Template != null) templateRoots.Add(lists[i].Template);

            return WalkOwnNodes(root, root, templateRoots);
        }

        private static IEnumerable<GameObject> WalkOwnNodes(Transform root, Transform node, HashSet<Transform> templateRoots)
        {
            yield return node.gameObject;
            foreach (Transform child in node)
            {
                if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
                    continue;
                if (templateRoots.Contains(child))
                    continue;
                if (child != root && (child.name.StartsWith("Clone_", StringComparison.Ordinal) ||
                    child.name.StartsWith("Tmp_", StringComparison.Ordinal)))
                    continue;

                foreach (GameObject descendant in WalkOwnNodes(root, child, templateRoots))
                    yield return descendant;
            }
        }

        internal static bool TryMatchRule(string nodeName, out UIControlRule rule, out string fieldName, out bool optional)
        {
            optional = false;
            fieldName = null;
            rule = default;
            if (string.IsNullOrEmpty(nodeName)) return false;

            for (int i = 0; i < ControlRules.Length; i++)
            {
                UIControlRule candidate = ControlRules[i];
                if (!nodeName.StartsWith(candidate.Prefix, StringComparison.Ordinal)) continue;
                string raw = nodeName.Substring(candidate.Prefix.Length);
                if (raw.EndsWith("_Opt", StringComparison.Ordinal))
                {
                    optional = true;
                    raw = raw.Substring(0, raw.Length - 4);
                }
                string pascal = ToPascalIdentifier(raw);
                if (string.IsNullOrEmpty(pascal)) return false;
                string camel = char.ToLowerInvariant(pascal[0]) + pascal.Substring(1);
                fieldName = "_" + camel + candidate.FieldSuffix;
                rule = candidate;
                return true;
            }
            return false;
        }

        private static string ToPascalIdentifier(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var chars = new List<char>(raw.Length);
            bool capNext = true;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c))
                {
                    chars.Add(capNext ? char.ToUpperInvariant(c) : c);
                    capNext = false;
                }
                else
                {
                    capNext = true;
                }
            }
            if (chars.Count == 0 || char.IsDigit(chars[0])) return string.Empty;
            return new string(chars.ToArray());
        }

        private static IEnumerable<FieldInfo> BindingFields(Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (; typeof(PageViewBase).IsAssignableFrom(type); type = type.BaseType)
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
            string prefix = null;
            string suffix = null;
            if (type == typeof(TMP_Text) || type == typeof(TextMeshProUGUI) || type == typeof(Text))
            {
                prefix = "Txt_";
                suffix = "Text";
            }
            else
            {
                for (int i = 0; i < ControlRules.Length; i++)
                {
                    if (ControlRules[i].ComponentType == type)
                    {
                        prefix = ControlRules[i].Prefix;
                        suffix = ControlRules[i].FieldSuffix;
                        break;
                    }
                }
            }
            if (prefix == null) return null;

            string semantic = field.Name[0] == '_' ? field.Name.Substring(1) : field.Name;
            if (semantic.EndsWith(suffix, StringComparison.Ordinal))
                semantic = semantic.Substring(0, semantic.Length - suffix.Length);

            return semantic.Length == 0 ? null : $"{prefix}{char.ToUpperInvariant(semantic[0])}{semantic.Substring(1)}";
        }
    }
}
