using System;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Dev.Cheats;
using LiteGame.Dev.LocalTest;
using LiteSim.Config;
using Luban;
using UnityEditor;
using UnityEngine;

namespace LiteGame.Editor.DevConfig
{
    /// <summary>
    /// 本地测试与作弊初参的离线配置编辑窗口：仅操作 ScriptableObject 与 Boot 启动组件资产，不读写运行态对局。
    /// </summary>
    internal sealed class LocalTestConfigPage : EditorWindow
    {
        private const string DefaultLocalTestAsset = "Assets/LiteGame/Dev/Config/DevLocalTestConfig.asset";
        private const string DefaultLocalCheatAsset = "Assets/LiteGame/Dev/Config/DevLocalCheatConfig.asset";

        public static void Open()
        {
            var window = GetWindow<LocalTestConfigPage>("本地测试与作弊配置");
            window.minSize = new Vector2(420, 320);
            window.Show();
        }

        private DevStartupConfig _editHost;
        private DevLocalTestConfig _localTestAsset;
        private DevLocalCheatConfig _localCheatAsset;
        private cfg.TbMap _maps;
        private string _mapError;
        private bool _mapsLoaded;

        private void OnEnable()
        {
            EnsureDefaultAssets();
            RefreshMaps();
        }

        private void OnGUI()
        {
            if (!_mapsLoaded) RefreshMaps();
            EnsureDefaultAssets();

            EditorGUILayout.HelpBox(
                "编辑态离线配置本地测试（地图、规则、种子）与作弊初参（免死、无限弹药）。\n"
                + "运行期实时开关与调试命令请使用游戏内 F1（DevHUD）/ F2（调试面板）/ F3（控制台）。",
                MessageType.Info);

            DrawStartupHostSection();

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("配置资产（ScriptableObject）", EditorStyles.boldLabel);
            _localTestAsset = (DevLocalTestConfig)EditorGUILayout.ObjectField(
                "本地测试配置", _localTestAsset, typeof(DevLocalTestConfig), false);
            _localCheatAsset = (DevLocalCheatConfig)EditorGUILayout.ObjectField(
                "作弊初参配置（可选）", _localCheatAsset, typeof(DevLocalCheatConfig), false);

            if (GUILayout.Button("刷新地图表")) RefreshMaps();

            if (_localTestAsset != null) DrawLocalTest(_localTestAsset);
            if (_localCheatAsset != null) DrawCheats(_localCheatAsset);

            ValidateSelection();
        }

        private void EnsureDefaultAssets()
        {
            if (_localTestAsset == null)
                _localTestAsset = AssetDatabase.LoadAssetAtPath<DevLocalTestConfig>(DefaultLocalTestAsset);
            if (_localCheatAsset == null)
                _localCheatAsset = AssetDatabase.LoadAssetAtPath<DevLocalCheatConfig>(DefaultLocalCheatAsset);
        }

        private void DrawStartupHostSection()
        {
            EditorGUILayout.LabelField("Boot 启动宿主（可选）", EditorStyles.boldLabel);
            if (!Application.isPlaying && _editHost == null && Selection.activeGameObject != null)
                _editHost = Selection.activeGameObject.GetComponent<DevStartupConfig>();

            _editHost = (DevStartupConfig)EditorGUILayout.ObjectField(
                "Boot 宿主", _editHost, typeof(DevStartupConfig), true);
            if (_editHost == null) return;

            using (var settings = new SerializedObject(_editHost))
            {
                EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevStartupConfig.DirectToTraining)),
                    new GUIContent("启动时进入本地测试"));
                EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevStartupConfig.LocalTest)),
                    new GUIContent("挂载的本地测试配置"));
                EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevStartupConfig.LocalCheats)),
                    new GUIContent("挂载的作弊初参"));
                EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevStartupConfig.DevHudStartHidden)),
                    new GUIContent("启动即隐藏 HUD"));
                settings.ApplyModifiedProperties();
            }

            if (_editHost.LocalTest != null) _localTestAsset = _editHost.LocalTest;
            if (_editHost.LocalCheats != null) _localCheatAsset = _editHost.LocalCheats;
        }

        private void ValidateSelection()
        {
            if (_localTestAsset == null)
            {
                EditorGUILayout.HelpBox("请指定本地测试配置（DevLocalTestConfig）。", MessageType.Warning);
                return;
            }

            if (_localTestAsset.MapId <= 0 || _localTestAsset.Rule != DevLocalTestConfig.DefaultRuleForMap(_localTestAsset.MapId))
            {
                EditorGUILayout.HelpBox("本地测试地图和规则不匹配。", MessageType.Warning);
                return;
            }

            if (!ulong.TryParse(_localTestAsset.Seed, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                EditorGUILayout.HelpBox("随机种子须为无符号整数。", MessageType.Warning);
                return;
            }

            cfg.Map row = _maps?.GetOrDefault(_localTestAsset.MapId);
            if (row == null || string.IsNullOrEmpty(row.Scene)
                || AssetDatabase.GetMainAssetTypeAtPath(row.Scene) != typeof(SceneAsset))
            {
                EditorGUILayout.HelpBox(_mapError ?? "地图表中缺少所选地图或场景资产。", MessageType.Warning);
                return;
            }

            EditorGUILayout.HelpBox($"配置有效：地图 #{row.MapId}（{row.Name}）· 规则 {_localTestAsset.Rule}", MessageType.None);
        }

        private void RefreshMaps()
        {
            _mapsLoaded = true;
            _maps = null;
            string path = TableLayout.TableDataPath(MapTableProjection.TableFile);
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (asset == null)
            {
                _mapError = $"缺少地图表产物。请先生成 {path}。";
                return;
            }
            try
            {
                _maps = new cfg.TbMap(new ByteBuf(asset.bytes));
                _mapError = null;
            }
            catch (Exception ex)
            {
                _mapError = $"无法读取地图表：{ex.Message}";
            }
        }

        private void DrawLocalTest(DevLocalTestConfig config)
        {
            using var settings = new SerializedObject(config);
            SerializedProperty mapId = settings.FindProperty(nameof(DevLocalTestConfig.MapId));
            SerializedProperty rule = settings.FindProperty(nameof(DevLocalTestConfig.Rule));
            var rows = _maps?.DataList;
            if (rows != null && rows.Count > 0)
            {
                var names = new string[rows.Count + 1];
                names[0] = $"未匹配地图（#{mapId.intValue}）";
                int current = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    names[i + 1] = $"{rows[i].Name} (#{rows[i].MapId})";
                    if (rows[i].MapId == mapId.intValue) current = i + 1;
                }
                int next = EditorGUILayout.Popup("本地地图", current, names);
                if (next > 0 && next != current)
                {
                    mapId.intValue = rows[next - 1].MapId;
                    rule.intValue = (int)DevLocalTestConfig.DefaultRuleForMap(mapId.intValue);
                }
            }
            EditorGUILayout.PropertyField(rule, new GUIContent("本地规则"));
            SerializedProperty seed = settings.FindProperty(nameof(DevLocalTestConfig.Seed));
            seed.stringValue = EditorGUILayout.DelayedTextField("随机种子", seed.stringValue);
            settings.ApplyModifiedProperties();
        }

        private static void DrawCheats(DevLocalCheatConfig cheats)
        {
            using var settings = new SerializedObject(cheats);
            EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevLocalCheatConfig.NoDeath)),
                new GUIContent("免死"));
            EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevLocalCheatConfig.InfiniteAmmo)),
                new GUIContent("无限弹药"));
            settings.ApplyModifiedProperties();
        }
    }
}
