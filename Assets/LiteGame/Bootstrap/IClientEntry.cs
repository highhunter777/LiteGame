using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Hosting.Lifecycle;


namespace LiteGame.Bootstrap
{
    /// <summary>
    /// 进程壳 → 游戏装配的入口契约（B1.5）：AOT 侧只认本接口， 具体实现（LiteGame.ClientEntry）经 ClientEntryLoader 反射装载。
    /// </summary>
    public interface IClientEntry
    {
        /// <summary>当前组合根的只读统计来源；尚未装配或已取消时为空。</summary>
        IReadOnlyList<IModuleStats> Stats { get; }

        /// <summary>登记组合根（在 <c>ClientHost.InitializeAsync</c> 之前调用一次）。</summary>
        /// <param name="host">场景引导件创建的宿主。</param>
        /// <param name="hostObject">引导件所在 GameObject（开发调参件挂载点；实现方可只读保存）。</param>
        void Configure(ClientHost host, GameObject hostObject);

        /// <summary>
        /// 宿主初始化成功后的启动续体（开发调参注入、探针武装、流程机启动）。
        /// 由 <see cref="GameEntry.Start"/> 调用；异常由引导件统一转错误 UI。
        /// </summary>
        UniTask StartAsync(CancellationToken ct);
    }
}
