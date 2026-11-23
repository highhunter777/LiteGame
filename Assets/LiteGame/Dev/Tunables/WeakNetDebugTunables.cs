#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using LiteGame.Dev.WeakNet.Profile;

namespace LiteGame.Dev.Tunables
{
    /// <summary>弱网运行实例的调参投影适配器（解耦 LiteGame.Dev.WeakNet 与 Dev 面板/调参体系）。</summary>
    public sealed class WeakNetDebugTunables : IDebugTunableProvider
    {
        private readonly WeakNetRuntime _runtime;

        public WeakNetDebugTunables(WeakNetRuntime runtime)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        public void CollectDebugTunables(ICollection<DebugTunable> into)
        {
            Add(into, "net.latency", "网络延迟", "ms", 0, 1000, () => _runtime.Profile.LatencyMs, v => _runtime.TrySetNumeric("latency", v, out _));
            Add(into, "net.jitter", "网络抖动", "ms", 0, 500, () => _runtime.Profile.JitterMs, v => _runtime.TrySetNumeric("jitter", v, out _));
            Add(into, "net.loss", "丢包率", "‰", 0, 1000, () => _runtime.Profile.LossPermille, v => _runtime.TrySetNumeric("loss", v, out _));
            Add(into, "net.dup", "重复率", "‰", 0, 1000, () => _runtime.Profile.DuplicatePermille, v => _runtime.TrySetNumeric("dup", v, out _));
            Add(into, "net.reorder", "乱序率", "‰", 0, 1000, () => _runtime.Profile.ReorderPermille, v => _runtime.TrySetNumeric("reorder", v, out _));
        }

        private static void Add(ICollection<DebugTunable> into, string id, string label, string unit,
            float min, float max, Func<float> get, Action<float> set)
        {
            into.Add(new DebugTunable
            {
                Id = id,
                Group = "弱网",
                Label = $"{label}（{unit}）",
                Tags = "net weak",
                Kind = DebugTunableKind.Float,
                Scope = DebugTunableScope.Sandbox,
                Default = get(),
                Min = min,
                Max = max,
                Decimals = 0,
                RuntimeVisible = true,
                Get = get,
                Set = set,
            });
        }
    }
}
#endif
