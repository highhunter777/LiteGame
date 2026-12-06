using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LiteGame.HotFramework.UI.Mvp;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LiteGame.Editor.UI
{
    /// <summary>
    /// 极简 UI 页面 MVP 脚手架与 partial 绑定代码生成器：
    /// 扫描选中 <c>Page_&lt;Name&gt;.prefab</c> 的规范命名节点，
    /// 每次覆写 <c>Page_&lt;Name&gt;View.Bindings.g.cs</c>（控件引用与必填校验），
    /// 首次生成 <c>Page_&lt;Name&gt;View.cs</c> 与 <c>&lt;Name&gt;Presenter.cs</c>（后续永不覆写），
    /// 并在域重载完成后自动挂载 View 脚本与回填 Prefab 序列化引用。
    /// </summary>
    [InitializeOnLoad]
    internal static class UIPageCodeGenerator
    {
        private const string MenuPath = "LiteGame/UI/生成页面脚本与绑定";
        private const string FailureTitle = "页面脚本与绑定生成失败";
        private const string PendingPrefabKey = "LiteGame.Editor.UI.PendingBindPrefab";
        private const string PendingViewTypeKey = "LiteGame.Editor.UI.PendingBindViewType";

        private readonly struct BoundEntry
        {
            public readonly string NodeName;
            public readonly string FieldName;
            public readonly UIControlRule Rule;
            public readonly bool Optional;

            public BoundEntry(string nodeName, string fieldName, UIControlRule rule, bool optional)
            {
                NodeName = nodeName;
                FieldName = fieldName;
                Rule = rule;
                Optional = optional;
            }
        }

        static UIPageCodeGenerator()
        {
            EditorApplication.delayCall += ResumePendingBind;
        }

        [MenuItem(MenuPath)]
        private static void GenerateFromMenu()
        {
            string prefabPath = UIBindingGenerator.GetSelectedPrefabPath();
            UiToolResult result = Generate(prefabPath, interactive: true);
            EditorUtility.DisplayDialog(result.Summary, result.Details, "确定");
        }

        [MenuItem(MenuPath, true)]
        private static bool CanGenerateFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
            string path = UIBindingGenerator.GetSelectedPrefabPath();
            if (string.IsNullOrEmpty(path)) return false;
            return Path.GetFileNameWithoutExtension(path).StartsWith("Page_", StringComparison.Ordinal);
        }

        internal static UiToolResult Generate(string prefabPath, bool interactive, string explicitPresentationDir = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return UiToolResult.Failed(FailureTitle, "请在编辑态运行。");

            GameObject asset = string.IsNullOrEmpty(prefabPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (asset == null || PrefabUtility.GetPrefabAssetType(asset) != PrefabAssetType.Regular ||
                PrefabUtility.IsPartOfImmutablePrefab(asset))
                return UiToolResult.Failed(FailureTitle, "请在 Project 面板选择单个已保存的 Page_*.prefab。");

            prefabPath = AssetDatabase.GetAssetPath(asset).Replace('\\', '/');
            string pageName = Path.GetFileNameWithoutExtension(prefabPath);
            if (!pageName.StartsWith("Page_", StringComparison.Ordinal) || pageName.Length <= 5)
                return UiToolResult.Failed(FailureTitle, $"Prefab 文件名须以 Page_ 开头：{pageName}");

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == prefabPath && stage.scene.isDirty)
                return UiToolResult.Failed(FailureTitle, "请先保存 Prefab Mode 中的修改。");

            string semantic = pageName.Substring(5);
            string viewClassName = $"Page_{semantic}View";
            string presenterClassName = $"{semantic}Presenter";

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
                return UiToolResult.Failed(FailureTitle, $"无法加载 {prefabPath}。");

            List<BoundEntry> entries;
            string existingScriptDir = null;
            try
            {
                if (root.GetComponent<Canvas>() == null || root.GetComponent<CanvasGroup>() == null)
                    return UiToolResult.Failed(FailureTitle, "页面根节点必须有 Canvas 和 CanvasGroup。");

                PageViewBase existingView = root.GetComponent<PageViewBase>();
                if (existingView != null)
                {
                    MonoScript script = MonoScript.FromMonoBehaviour(existingView);
                    string scriptPath = script != null ? AssetDatabase.GetAssetPath(script) : null;
                    if (!string.IsNullOrEmpty(scriptPath))
                        existingScriptDir = Path.GetDirectoryName(scriptPath)?.Replace('\\', '/');
                }

                if (!TryScanEntries(root, out entries, out string scanError))
                    return UiToolResult.Failed(FailureTitle, scanError);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            string targetDir = ResolveTargetDirectory(prefabPath, existingScriptDir, explicitPresentationDir, interactive);
            if (string.IsNullOrEmpty(targetDir))
                return UiToolResult.Failed(FailureTitle, "未选择有效的 Assets/LiteGame/.../Presentation 目录。");

            if (!TryDeriveNamespace(targetDir, out string ns))
                return UiToolResult.Failed(FailureTitle, $"目标目录须位于 Assets/LiteGame/ 下：{targetDir}");

            Directory.CreateDirectory(targetDir);
            string bindingsPath = $"{targetDir}/{viewClassName}.Bindings.g.cs";
            string viewPath = $"{targetDir}/{viewClassName}.cs";
            string presenterPath = $"{targetDir}/{presenterClassName}.cs";

            var utf8NoBom = new UTF8Encoding(false);
            File.WriteAllText(bindingsPath, BuildBindingsCode(ns, viewClassName, entries), utf8NoBom);

            bool createdView = false;
            if (!File.Exists(viewPath))
            {
                File.WriteAllText(viewPath, BuildViewSkeleton(ns, semantic, viewClassName), utf8NoBom);
                createdView = true;
            }

            bool createdPresenter = false;
            if (!File.Exists(presenterPath))
            {
                File.WriteAllText(presenterPath, BuildPresenterSkeleton(ns, semantic, pageName), utf8NoBom);
                createdPresenter = true;
            }

            string fullViewTypeName = $"{ns}.{viewClassName}";
            SessionState.SetString(PendingPrefabKey, prefabPath);
            SessionState.SetString(PendingViewTypeKey, fullViewTypeName);
            AssetDatabase.Refresh();

            var sb = new StringBuilder();
            sb.AppendLine($"已生成绑定文件：{bindingsPath}（{entries.Count} 个控件）");
            if (createdView) sb.AppendLine($"已生成视图骨架：{viewPath}");
            if (createdPresenter) sb.AppendLine($"已生成 Presenter 骨架：{presenterPath}");
            sb.AppendLine();
            sb.AppendLine("编译完成后将自动挂载脚本并回填 Prefab 引用。");
            if (createdView || createdPresenter)
            {
                sb.AppendLine();
                sb.AppendLine("【请手动补齐 3 处登记】");
                sb.AppendLine($"1) PageIds.cs:          public const int {pageName} = <ID>;");
                sb.AppendLine($"2) UIPageDirectory.cs:  Page(PageIds.{pageName}, \"{prefabPath}\", layer: 1, fullScreen: true, UICachePolicy.Destroy),");
                sb.AppendLine($"3) UIPageBootstrap.cs:         presenters.Register<I{semantic}PageView>(PageIds.{pageName}, _ => new {semantic}Presenter());");
            }
            return UiToolResult.Success("页面脚本与绑定已生成", sb.ToString());
        }

        private static void ResumePendingBind()
        {
            string prefabPath = SessionState.GetString(PendingPrefabKey, string.Empty);
            string viewTypeName = SessionState.GetString(PendingViewTypeKey, string.Empty);
            if (string.IsNullOrEmpty(prefabPath)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            SessionState.EraseString(PendingPrefabKey);
            SessionState.EraseString(PendingViewTypeKey);

            Type viewType = FindTypeByFullName(viewTypeName);
            if (viewType == null)
            {
                Debug.LogWarning($"[UIPageCodeGenerator] 未找到类型 {viewTypeName}，请检查编译无误后手动执行「LiteGame/UI/生成 UI 绑定」。");
                return;
            }

            UiToolResult bindResult = UIBindingGenerator.Generate(prefabPath, attachViewTypeIfMissing: viewType);
            Debug.Log($"[UIPageCodeGenerator] 自动回填结果：{bindResult.Summary}\n{bindResult.Details}");
        }

        private static bool TryScanEntries(GameObject root, out List<BoundEntry> entries, out string error)
        {
            entries = new List<BoundEntry>(16);
            error = null;
            var seenFields = new Dictionary<string, string>(StringComparer.Ordinal);
            var conflicts = new List<string>();

            foreach (GameObject node in UIBindingGenerator.EnumerateOwnNodes(root.transform))
            {
                if (node == root) continue;
                if (!UIBindingGenerator.TryMatchRule(node.name, out UIControlRule rule, out string fieldName, out bool optional))
                    continue;

                Component comp = node.GetComponent(rule.ComponentType);
                if (comp == null)
                {
                    conflicts.Add($"节点「{node.name}」前缀要求组件 {rule.TypeDisplayName}，但节点上未挂载。");
                    continue;
                }

                if (seenFields.TryGetValue(fieldName, out string existingNode))
                {
                    conflicts.Add($"字段名 {fieldName} 冲突：节点「{existingNode}」与「{node.name}」。");
                    continue;
                }

                seenFields.Add(fieldName, node.name);
                entries.Add(new BoundEntry(node.name, fieldName, rule, optional));
            }

            if (conflicts.Count > 0)
            {
                error = "扫描发现命名或组件冲突，未生成文件：\n" + string.Join("\n", conflicts);
                return false;
            }
            return true;
        }

        private static string ResolveTargetDirectory(string prefabPath, string existingScriptDir,
            string explicitPresentationDir, bool interactive)
        {
            if (!string.IsNullOrEmpty(explicitPresentationDir))
                return explicitPresentationDir.Replace('\\', '/').TrimEnd('/');

            if (!string.IsNullOrEmpty(existingScriptDir))
                return existingScriptDir;

            int contentIdx = prefabPath.IndexOf("/Content/", StringComparison.Ordinal);
            if (prefabPath.StartsWith("Assets/LiteGame/", StringComparison.Ordinal) && contentIdx > 0)
                return prefabPath.Substring(0, contentIdx) + "/Presentation";

            if (!interactive) return null;

            string defaultAbs = Path.GetFullPath("Assets/LiteGame/Business");
            string picked = EditorUtility.OpenFolderPanel("选择目标模块的 Presentation 目录", defaultAbs, string.Empty);
            if (string.IsNullOrEmpty(picked)) return null;

            string projectRoot = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
            string norm = picked.Replace('\\', '/').TrimEnd('/');
            if (!norm.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase)) return null;
            return norm.Substring(projectRoot.Length + 1);
        }

        private static bool TryDeriveNamespace(string assetDir, out string ns)
        {
            ns = null;
            string norm = assetDir.Replace('\\', '/').TrimEnd('/');
            if (!norm.StartsWith("Assets/", StringComparison.Ordinal)) return false;
            string rel = norm.Substring("Assets/".Length);
            if (!rel.StartsWith("LiteGame/", StringComparison.Ordinal)) return false;
            ns = rel.Replace('/', '.');
            return true;
        }

        private static string BuildBindingsCode(string ns, string viewClassName, List<BoundEntry> entries)
        {
            var sb = new StringBuilder(1024);
            sb.AppendLine("// <auto-generated>");
            sb.AppendLine("// 由「LiteGame/UI/生成页面脚本与绑定」自动生成，禁止手改；修改 Prefab 节点后重新生成即可。");
            sb.AppendLine("// </auto-generated>");
            sb.AppendLine("using System;");
            if (entries.Any(e => e.Rule.ComponentType == typeof(LiteGame.HotFramework.UI.Widgets.SimpleListView)))
                sb.AppendLine("using LiteGame.HotFramework.UI.Widgets;");
            if (entries.Any(e => e.Rule.TypeDisplayName.StartsWith("TMP_", StringComparison.Ordinal)))
                sb.AppendLine("using TMPro;");
            sb.AppendLine("using UnityEngine;");
            if (entries.Any(e => e.Rule.ComponentType.Namespace == "UnityEngine.UI"))
                sb.AppendLine("using UnityEngine.UI;");
            sb.AppendLine();
            sb.AppendLine($"namespace {ns}");
            sb.AppendLine("{");
            sb.AppendLine($"    public sealed partial class {viewClassName}");
            sb.AppendLine("    {");
            foreach (BoundEntry entry in entries)
                sb.AppendLine($"        [SerializeField] private {entry.Rule.TypeDisplayName} {entry.FieldName};");

            if (entries.Count > 0) sb.AppendLine();
            sb.AppendLine("        public override void ValidateBindings(Action<string> reportMissing)");
            sb.AppendLine("        {");
            foreach (BoundEntry entry in entries)
            {
                if (!entry.Optional)
                    sb.AppendLine($"            Required({entry.FieldName}, nameof({entry.FieldName}), reportMissing);");
            }
            sb.AppendLine("            ValidateExtraBindings(reportMissing);");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        partial void ValidateExtraBindings(Action<string> reportMissing);");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string BuildViewSkeleton(string ns, string semantic, string viewClassName)
        {
            var sb = new StringBuilder(512);
            sb.AppendLine("using LiteGame.HotFramework.UI.Mvp;");
            sb.AppendLine();
            sb.AppendLine($"namespace {ns}");
            sb.AppendLine("{");
            sb.AppendLine($"    /// <summary>{semantic} 页纯 View：控件交互以 C# 事件暴露并执行状态快照渲染。</summary>");
            sb.AppendLine($"    public sealed partial class {viewClassName} : PageViewBase, I{semantic}PageView");
            sb.AppendLine("    {");
            sb.AppendLine("        protected override void OnBindView()");
            sb.AppendLine("        {");
            sb.AppendLine("            // 示例：Listen(_closeButton.onClick, () => CloseClicked?.Invoke());");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine($"        public void Render(in {semantic}ViewState state)");
            sb.AppendLine("        {");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string BuildPresenterSkeleton(string ns, string semantic, string pageName)
        {
            var sb = new StringBuilder(768);
            sb.AppendLine("using System;");
            sb.AppendLine("using LiteGame.App.Contracts;");
            sb.AppendLine("using LiteGame.HotFramework.UI.Mvp;");
            sb.AppendLine("using LiteGame.HotFramework.UI.Runtime;");
            sb.AppendLine();
            sb.AppendLine($"namespace {ns}");
            sb.AppendLine("{");
            sb.AppendLine($"    public readonly struct {semantic}ViewState");
            sb.AppendLine("    {");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine($"    public interface I{semantic}PageView : IUIPageView");
            sb.AppendLine("    {");
            sb.AppendLine($"        void Render(in {semantic}ViewState state);");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine($"    /// <summary>{semantic} 页纯 C# Presenter。</summary>");
            sb.AppendLine($"    public sealed class {semantic}Presenter : PagePresenterBase<I{semantic}PageView>");
            sb.AppendLine("    {");
            sb.AppendLine("        protected override void OnShow(IUIData data)");
            sb.AppendLine("        {");
            sb.AppendLine($"            var state = new {semantic}ViewState();");
            sb.AppendLine("            View.Render(in state);");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static Type FindTypeByFullName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, throwOnError: false);
                if (t != null) return t;
            }
            return null;
        }
    }
}
