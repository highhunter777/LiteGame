#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using UnityEngine;
using LiteFramework.Core.Logging;


namespace LiteGame.Dev.Tunables
{
    /// <summary>
    /// 从显式装配的提供者收集参数描述，按 Id 去重并过滤运行期可见项。
    /// </summary>
    public sealed class DebugTunableDiscovery
    {
        private readonly List<DebugTunable> _tunables = new List<DebugTunable>(32);
        private readonly IReadOnlyList<DebugTunable> _view;
        private readonly List<IDebugTunableProvider> _providers;
        private IReadOnlyList<DebugTunable> _runtimeTunables = Array.Empty<DebugTunable>();
        private IDebugTunableProvider _hostTuner;
        private bool _initialized;

        public DebugTunableDiscovery(IEnumerable<IDebugTunableProvider> providers)
        {
            _view = _tunables.AsReadOnly();
            _providers = providers != null
                ? new List<IDebugTunableProvider>(providers)
                : new List<IDebugTunableProvider>();
        }

        public IReadOnlyList<DebugTunable> Tunables
        {
            get
            {
                if (!_initialized) Rebuild();
                Prune();
                return _view;
            }
        }

        internal IReadOnlyList<DebugTunable> RuntimeTunables
        {
            get
            {
                if (!_initialized) Rebuild();
                Prune();
                return _runtimeTunables;
            }
        }

        internal void SetHostTuner(IDebugTunableProvider tuner)
        {
            _hostTuner = tuner;
            _initialized = false;
            _tunables.Clear();
            _runtimeTunables = Array.Empty<DebugTunable>();
        }

        internal void Clear()
        {
            SetHostTuner(null);
            _providers.Clear();
        }

        public void Rebuild()
        {
            _tunables.Clear();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _providers.Count; i++)
                Collect(_providers[i], seen);
            Collect(_hostTuner, seen);

            _tunables.Sort((a, b) =>
            {
                int group = string.CompareOrdinal(a.Group, b.Group);
                if (group != 0) return group;
                int label = string.CompareOrdinal(a.Label, b.Label);
                return label != 0 ? label : string.CompareOrdinal(a.Id, b.Id);
            });
            RefreshRuntimeTunables();
            _initialized = true;
        }

        /// <summary>剔除已销毁场景组件提供的参数（局部 UI/对局件卸载后旧引用失效）。</summary>
        public void Prune()
        {
            if (_hostTuner is UnityEngine.Object host && host == null) _hostTuner = null;
            int count = _tunables.Count;
            for (int i = _tunables.Count - 1; i >= 0; i--)
                if (_tunables[i].Owner is UnityEngine.Object owner && owner == null)
                    _tunables.RemoveAt(i);
            if (_tunables.Count != count) RefreshRuntimeTunables();
        }

        private void RefreshRuntimeTunables()
        {
            var visible = new List<DebugTunable>();
            foreach (DebugTunable tunable in _tunables)
                if (tunable.RuntimeVisible && tunable.Scope != DebugTunableScope.Product)
                    visible.Add(tunable);
            _runtimeTunables = visible.Count == 0
                ? Array.Empty<DebugTunable>()
                : visible.AsReadOnly();
        }

        public bool TryGet(string id, out DebugTunable tunable)
        {
            IReadOnlyList<DebugTunable> tunables = Tunables;
            for (int i = 0; i < tunables.Count; i++)
            {
                if (!string.Equals(tunables[i].Id, id, StringComparison.Ordinal)) continue;
                tunable = tunables[i];
                return true;
            }
            tunable = null;
            return false;
        }

        public bool TrySet(string id, float value, out string error)
        {
            if (!TryGet(id, out DebugTunable tunable)) { error = "未找到调参项：" + id; return false; }
            if (value < tunable.Min || value > tunable.Max)
            {
                error = $"{id} 超出范围 [{tunable.Min}, {tunable.Max}]";
                return false;
            }
            try
            {
                tunable.Set?.Invoke(value);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = $"{id} 写入失败：{ex.Message}";
                return false;
            }
        }

        public bool Reset(string id, out string error)
        {
            if (!TryGet(id, out DebugTunable tunable)) { error = "未找到调参项：" + id; return false; }
            try
            {
                if (tunable.Reset != null) tunable.Reset();
                else tunable.Set?.Invoke(tunable.Default);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = $"{id} 复位失败：{ex.Message}";
                return false;
            }
        }

        private void Collect(IDebugTunableProvider provider, HashSet<string> seen)
        {
            if (provider == null) return;
            if (provider is UnityEngine.Object owner && owner == null) return;

            var found = new List<DebugTunable>(8);
            try { provider.CollectDebugTunables(found); }
            catch (Exception ex)
            {
                Log.Warning("调试参数收集失败（" + provider.GetType().Name + "）：" + ex.Message, LogTag.UI);
                return;
            }

            for (int i = 0; i < found.Count; i++)
            {
                DebugTunable tunable = found[i];
                if (tunable == null || string.IsNullOrEmpty(tunable.Id)
                    || tunable.Get == null || tunable.Set == null)
                {
                    Log.Warning("调试参数描述非法（Id/Get/Set 必填）", LogTag.UI);
                    continue;
                }
                if (tunable.Min > tunable.Max
                    || tunable.Default < tunable.Min || tunable.Default > tunable.Max)
                {
                    Log.Warning("调试参数范围/默认值非法：" + tunable.Id, LogTag.UI);
                    continue;
                }
                if (tunable.Kind == DebugTunableKind.Bool
                    && (tunable.Min != 0f || tunable.Max != 1f))
                {
                    Log.Warning("Bool 调参范围必须为 0..1：" + tunable.Id, LogTag.UI);
                    continue;
                }
                tunable.Decimals = Mathf.Clamp(tunable.Decimals, 0, 6);
                if (!seen.Add(tunable.Id))
                {
                    Log.Warning("调试参数 Id 重复，忽略后者：" + tunable.Id, LogTag.UI);
                    continue;
                }
                tunable.Owner ??= provider;
                _tunables.Add(tunable);
            }
        }
    }
}
#endif
