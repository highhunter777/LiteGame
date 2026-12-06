#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System.Collections.Generic;
using System.Text;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteGame.App.Boot;
using LiteGame.Dev.Assembly;
using LiteGame.Dev.Diagnostics;
using LiteGame.Dev.Input;
using LiteGame.Dev.Kernel;
using LiteGame.Dev.WeakNet.Stats;
using UnityEngine;

namespace LiteGame.Dev.UI.Hud
{
    /// <summary>运行内轻量只读 HUD（F1 开关）：FPS/帧耗、网络/弱网、模块统计与最近错误数。</summary>
    public sealed class DevHud : MonoBehaviour
    {
        public bool Visible { get; set; } = true;

        private readonly Dictionary<string, string> _scratch = new Dictionary<string, string>(16);
        private readonly StringBuilder _sb = new StringBuilder(1024);
        private string _cachedText = string.Empty;
        private float _nextRefresh;
        private GUIStyle _boxStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureSpawned()
        {
            if (FindAnyObjectByType<DevHud>() != null) return;
            var go = new GameObject("[DevHUD]");
            DontDestroyOnLoad(go);
            var hud = go.AddComponent<DevHud>();
            var dev = DevHooks.Current as ClientDevAssembly;
            if (dev?.StartupConfig != null && dev.StartupConfig.DevHudStartHidden)
                hud.Visible = false;
        }

        private void Update()
        {
            if (DevHotkey.Pressed(DevKey.F1)) Visible = !Visible;
            DebugKernel kernel = DevRuntime.Kernel;
            if (kernel != null) kernel.SampleFrame(Time.unscaledDeltaTime);

            if (!Visible || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.25f;
            RebuildText(kernel);
        }

        private void RebuildText(DebugKernel kernel)
        {
            _sb.Clear();
            _sb.AppendLine("[DevHUD] F1 隐藏 | F2 调试面板");
            if (kernel == null)
            {
                _sb.AppendLine("Kernel 未装配");
                _cachedText = _sb.ToString();
                return;
            }

            if (kernel.TryTakePerf(out PerfReading perf))
                _sb.AppendLine($"FPS: {perf.Frames.Fps} (p95 {perf.Frames.P95Ms:F1}ms)  Err: {kernel.ErrorCount}");

            WeakNetSnapshot wn = kernel.WeakNet;
            if (wn.Enabled)
            {
                wn.AppendLines(_sb);
                _sb.AppendLine();
            }

            if (BattleDiagnostics.TryTake(BattleDiagnostics.Current, out BattleDiagnostics.Snapshot snap))
            {
                _sb.AppendLine($"Battle: {snap.Phase} | F={snap.Frame} | Rollback={snap.RollbackCount} | Reconcile={snap.ReconcileCount}");
            }

            IReadOnlyList<IModuleStats> stats = kernel.Stats;
            for (int i = 0; i < stats.Count; i++)
            {
                _scratch.Clear();
                try { stats[i].Snapshot(_scratch); }
                catch { continue; }
                if (_scratch.Count == 0) continue;
                _sb.Append(stats[i].StatsName).Append(": ");
                bool first = true;
                foreach (var kv in _scratch)
                {
                    if (!first) _sb.Append(" | ");
                    _sb.Append(kv.Key).Append('=').Append(kv.Value);
                    first = false;
                }
                _sb.AppendLine();
            }

            _cachedText = _sb.ToString();
        }

        private void OnGUI()
        {
            if (!Visible || string.IsNullOrEmpty(_cachedText)) return;
            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 12,
                    richText = false,
                    wordWrap = true,
                };
                _boxStyle.normal.textColor = Color.white;
            }

            GUI.Box(new Rect(8f, 8f, 440f, 220f), _cachedText, _boxStyle);
        }
    }
}
#endif
