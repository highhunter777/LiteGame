using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Services.Content.Loading;
using UnityEngine;

namespace LiteGame.Bootstrap
{
    /// <summary>AOT 引导壳与 Hot 运行时之间的唯一契约。</summary>
    public interface IGameApp
    {
        bool IsRunning { get; }
        IReadOnlyList<IModuleStats> Stats { get; }
        IReadOnlyList<string> BootSteps { get; }

        /// <summary>启动产品运行时；若 AOT 阶段已完成 YooAsset 更新，直接接管 <paramref name="preinitializedContent"/> 所有权。</summary>
        UniTask StartAsync(GameObject hostObject, IContentService preinitializedContent, IProgress<float> progress, CancellationToken ct);
        void Tick(float realDelta);
        UniTask ShutdownAsync(CancellationToken ct);
        void ForceDispose();
    }
}
