#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using LiteGame.Dev.Assembly;
using LiteGame.Dev.Console;
using LiteGame.Dev.Input;
using LiteGame.Dev.Kernel;
using LiteGame.Dev.Tunables;
using UnityEngine;

namespace LiteGame.Dev.UI.Panel
{
    /// <summary>运行内轻量调试面板（F2 开关）：弱网预设、运行期调参滑杆/开关与极简命令输入。</summary>
    public sealed class DebugPanel : MonoBehaviour
    {
        private static readonly string[] WeakNetPresets = { "none", "lan", "mobile", "lossy" };

        public bool Visible { get; set; }

        private Vector2 _scroll;
        private string _cmdLine = string.Empty;
        private string _lastFeedback = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureSpawned()
        {
            if (FindAnyObjectByType<DebugPanel>() != null) return;
            var go = new GameObject("[DebugPanel]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugPanel>();
        }

        private void Update()
        {
            if (DevHotkey.Pressed(DevKey.F2)) Visible = !Visible;
            if (Visible && DevHotkey.Pressed(DevKey.Escape)) Visible = false;
        }

        private void OnGUI()
        {
            if (!Visible) return;
            DebugKernel kernel = DevRuntime.Kernel;
            GUILayout.BeginArea(new Rect(Screen.width - 420f, 8f, 412f, Screen.height - 16f), "Debug Panel (F2)", GUI.skin.window);

            if (kernel == null)
            {
                GUILayout.Label("DebugKernel 未装配。");
                GUILayout.EndArea();
                return;
            }

            DrawWeakNetRow(kernel);
            DrawCommandRow(kernel);
            if (!string.IsNullOrEmpty(_lastFeedback))
                GUILayout.Label(_lastFeedback);

            _scroll = GUILayout.BeginScrollView(_scroll);
            DrawTunables(kernel);
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }

        private void DrawWeakNetRow(DebugKernel kernel)
        {
            GUILayout.Label("弱网预设：");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < WeakNetPresets.Length; i++)
            {
                string preset = WeakNetPresets[i];
                if (GUILayout.Button(preset))
                {
                    bool ok = kernel.TrySetWeakNetPreset(preset, out string err);
                    _lastFeedback = ok ? $"弱网已切换：{preset}" : $"失败：{err}";
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("强制断线"))
                _lastFeedback = kernel.TryForceDisconnect(out string err) ? "已断线" : $"失败：{err}";
            if (GUILayout.Button("强制重连"))
                _lastFeedback = kernel.TryBeginReconnect(out string err) ? "已触发重连" : $"失败：{err}";
            if (GUILayout.Button("重置假人"))
            {
                kernel.RequestBotReset();
                _lastFeedback = "已请求重置假人";
            }
            GUILayout.EndHorizontal();
        }

        private void DrawCommandRow(DebugKernel kernel)
        {
            GUILayout.BeginHorizontal();
            _cmdLine = GUILayout.TextField(_cmdLine ?? string.Empty);
            if (GUILayout.Button("执行", GUILayout.Width(54f)))
            {
                ExecuteSimpleCommand(kernel, _cmdLine);
                _cmdLine = string.Empty;
            }
            GUILayout.EndHorizontal();
        }

        private void ExecuteSimpleCommand(DebugKernel kernel, string line)
        {
            if (!DebugConsoleCommand.TryParse(line, out string verb, out string[] args))
                return;

            switch (verb)
            {
                case "help":
                    _lastFeedback = "命令: weaknet <none|lan|mobile|lossy> | disconnect | reconnect | botreset | reset <tunableId>";
                    break;
                case "weaknet":
                    if (args.Length < 1) { _lastFeedback = "用法: weaknet <preset>"; return; }
                    _lastFeedback = kernel.TrySetWeakNetPreset(args[0], out string wErr) ? $"弱网={args[0]}" : $"失败：{wErr}";
                    break;
                case "disconnect":
                    _lastFeedback = kernel.TryForceDisconnect(out string dErr) ? "已断线" : $"失败：{dErr}";
                    break;
                case "reconnect":
                    _lastFeedback = kernel.TryBeginReconnect(out string rErr) ? "已重连" : $"失败：{rErr}";
                    break;
                case "botreset":
                    kernel.RequestBotReset();
                    _lastFeedback = "已请求重置假人";
                    break;
                case "reset":
                    if (args.Length < 1) { _lastFeedback = "用法: reset <tunableId>"; return; }
                    _lastFeedback = kernel.ResetTunable(args[0], out string tErr) ? $"已重置 {args[0]}" : $"失败：{tErr}";
                    break;
                default:
                    _lastFeedback = $"未知命令: {verb}（输入 help 查看）";
                    break;
            }
        }

        private void DrawTunables(DebugKernel kernel)
        {
            IReadOnlyList<DebugTunable> list = kernel.RuntimeTunables;
            string currentGroup = null;
            for (int i = 0; i < list.Count; i++)
            {
                DebugTunable t = list[i];
                if (!string.Equals(currentGroup, t.Group, StringComparison.Ordinal))
                {
                    currentGroup = t.Group;
                    GUILayout.Space(6f);
                    GUILayout.Label($"-- {currentGroup} --");
                }

                float cur = t.Get != null ? t.Get() : t.Default;
                if (t.Kind == DebugTunableKind.Bool)
                {
                    bool next = GUILayout.Toggle(cur >= 0.5f, t.Label);
                    if (next != (cur >= 0.5f))
                        kernel.TrySetTunable(t.Id, next ? 1f : 0f, out _);
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{t.Label}: {cur:F2}", GUILayout.Width(170f));
                    float next = GUILayout.HorizontalSlider(cur, t.Min, t.Max);
                    if (Mathf.Abs(next - cur) > 1e-4f)
                        kernel.TrySetTunable(t.Id, next, out _);
                    if (GUILayout.Button("R", GUILayout.Width(24f)))
                        kernel.ResetTunable(t.Id, out _);
                    GUILayout.EndHorizontal();
                }
            }
        }
    }
}
#endif
