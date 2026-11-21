#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using LiteFramework.Core.Diagnostics;
using Object = UnityEngine.Object;

namespace LiteGame.Dev.Kernel
{
    /// <summary>
    /// 从当前客户端作用域提供的统计读口生成按名称排序的只读视图。
    /// </summary>
    public sealed class DebugStatsDiscovery
    {
        private readonly List<IModuleStats> _stats = new List<IModuleStats>(32);
        private readonly IReadOnlyList<IModuleStats> _view;
        private IReadOnlyList<IModuleStats> _sources;

        public DebugStatsDiscovery(IReadOnlyList<IModuleStats> sources)
        {
            _sources = sources ?? throw new ArgumentNullException(nameof(sources));
            _view = _stats.AsReadOnly();
        }

        public IReadOnlyList<IModuleStats> Stats
        {
            get
            {
                _stats.Clear();
                for (int i = 0; i < _sources.Count; i++) Add(_sources[i]);
                _stats.Sort((a, b) => string.CompareOrdinal(a.StatsName, b.StatsName));
                return _view;
            }
        }

        internal void Clear()
        {
            _sources = Array.Empty<IModuleStats>();
            _stats.Clear();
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
