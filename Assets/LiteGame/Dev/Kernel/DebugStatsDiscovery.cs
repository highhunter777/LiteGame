#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System.Collections.Generic;
using LiteFramework;
using UnityEngine;
using LiteGame.Bootstrap;
using LiteFramework.Core.Diagnostics;



namespace LiteGame.Dev.Kernel
{
    /// <summary>
    /// 调试读模型的模块统计发现面：当前运行根与场景组件合并去重、剔除失效件、按名称排序。
    /// 内核持有；HUD/控制台/编辑器页只读 <see cref="Stats"/>，不各持一套扫描逻辑。
    /// </summary>
    public sealed class DebugStatsDiscovery
    {
        private readonly List<IModuleStats> _stats = new List<IModuleStats>(32);
        private readonly List<IModuleStats> _sceneStats = new List<IModuleStats>(32);
        private GameEntry _entry;
        private IReadOnlyList<IModuleStats> _rootStats = System.Array.Empty<IModuleStats>();

        public IReadOnlyList<IModuleStats> Stats
        {
            get
            {
                Prune();
                return _stats;
            }
        }

        public void Rebuild()
        {
            _entry = Object.FindAnyObjectByType<GameEntry>();
            _rootStats = _entry != null ? _entry.Stats : System.Array.Empty<IModuleStats>();
            _sceneStats.Clear();
            foreach (MonoBehaviour comp in Object.FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (comp is IModuleStats stat) _sceneStats.Add(stat);
            MergeStats();
        }

        /// <summary>根统计来源失效或更换时重采；场景组件仅剔除销毁件，不重新分配扫描数组。</summary>
        public void Prune()
        {
            if (_entry == null) _entry = Object.FindAnyObjectByType<GameEntry>();
            IReadOnlyList<IModuleStats> rootStats = _entry != null
                ? _entry.Stats : System.Array.Empty<IModuleStats>();
            bool changed = !ReferenceEquals(_rootStats, rootStats);
            _rootStats = rootStats;
            for (int i = _sceneStats.Count - 1; i >= 0; i--)
                if (_sceneStats[i] is Object o && o == null) _sceneStats.RemoveAt(i);
            if (changed)
            {
                MergeStats();
                return;
            }
            for (int i = _stats.Count - 1; i >= 0; i--)
                if (_stats[i] is Object o && o == null) _stats.RemoveAt(i);
        }

        private void MergeStats()
        {
            _stats.Clear();
            for (int i = 0; i < _rootStats.Count; i++) Add(_rootStats[i]);
            for (int i = 0; i < _sceneStats.Count; i++) Add(_sceneStats[i]);
            _stats.Sort((a, b) => string.CompareOrdinal(a.StatsName, b.StatsName));
        }

        private void Add(IModuleStats stat)
        {
            if (stat == null) return;
            if (stat is Object unityObj && unityObj == null) return;
            for (int i = 0; i < _stats.Count; i++)
                if (ReferenceEquals(_stats[i], stat)) return;
            _stats.Add(stat);
        }
    }
}
#endif
