using System;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Composition.Development;
using LiteGame.Battle.Dev.Session;
using LiteGame.Dev.Assembly;
using LiteSim.Config;
using Luban;
using UnityEditor;
using UnityEngine;

namespace LiteGame.Editor.Gm
{
    internal sealed class GMLocalTestConfigEditor
    {
        private DevStartupConfig _editHost;
        private cfg.Tbmap _maps;
        private string _mapError;
        private bool _mapsLoaded;

        public bool Draw()
        {
            if (!_mapsLoaded) RefreshMaps();

            DevStartupConfig host;
            if (Application.isPlaying)
            {
                host = (DevHooks.Current as ClientDevAssembly)?.StartupConfig;
            }
            else
            {
                if (_editHost == null && Selection.activeGameObject != null)
                    _editHost = Selection.activeGameObject.GetComponent<DevStartupConfig>();
                _editHost = (DevStartupConfig)EditorGUILayout.ObjectField(
                    "Boot 宿主", _editHost, typeof(DevStartupConfig), true);
                host = _editHost;
            }

            if (host == null)
            {
                EditorGUILayout.HelpBox("请指定 Boot 场景中 GameEntry 上的 DevStartupConfig。", MessageType.Warning);
                return false;
            }

            using (var settings = new SerializedObject(host))
            {
                EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevStartupConfig.DirectToTraining)),
                    new GUIContent("启动时进入本地测试"));
                EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevStartupConfig.LocalTest)),
                    new GUIContent("地图、规则、种子"));
                EditorGUILayout.PropertyField(settings.FindProperty(nameof(DevStartupConfig.LocalCheats)),
                    new GUIContent("作弊初参（可选）"));
                settings.ApplyModifiedProperties();
            }

            if (GUILayout.Button("刷新地图表")) RefreshMaps();
            if (host.LocalTest != null) DrawLocalTest(host.LocalTest);
            if (host.LocalCheats != null) DrawCheats(host.LocalCheats);

            if (!host.TryBuildLocalRequest(out _, out string error))
            {
                EditorGUILayout.HelpBox(error, MessageType.Warning);
                return false;
            }

            cfg.map row = _maps?.GetOrDefault(host.LocalTest.MapId);
            if (row == null || string.IsNullOrEmpty(row.Scene)
                || AssetDatabase.GetMainAssetTypeAtPath(row.Scene) != typeof(SceneAsset))
            {
                EditorGUILayout.HelpBox(_mapError ?? "地图表中缺少所选地图或场景资产。", MessageType.Warning);
                return false;
            }
            return true;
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
                _maps = new cfg.Tbmap(new ByteBuf(asset.bytes));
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
            var seed = settings.FindProperty(nameof(DevLocalTestConfig.Seed));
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
