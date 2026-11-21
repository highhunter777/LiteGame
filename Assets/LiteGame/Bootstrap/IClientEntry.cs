using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Hosting.Lifecycle;
using UnityEngine;

namespace LiteGame.Bootstrap
{
    /// <summary>AOT 壳通过 ClientEntryLoader 装载此契约的产品实现。</summary>
    public interface IClientEntry
    {
        IReadOnlyList<IModuleStats> Stats { get; }

        /// <summary>在宿主初始化前登记产品组合根。</summary>
        void Configure(ClientHost host, GameObject hostObject);

        /// <summary>宿主开始跑帧后调用。等待首屏就绪并启动运行期，失败交给引导壳处理。</summary>
        UniTask StartAsync(CancellationToken ct);
    }
}
