using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Scope;


namespace LiteFramework.Hosting.Lifecycle
{
    /// <summary>
    /// 线性组合根契约（《客户端目标架构总设计》§2）：产品侧一个类从上往下 new 出全部依赖，
    /// Host 只负责"何时建、何时绑定、何时拆"。
    /// 三段契约（调用方必须知道）：
    /// 1) <see cref="BuildAsync"/> 接收真实根作用域，顺序构造依赖；
    ///    任一步失败由组合根逆序释放成功部分后重抛。
    /// 2) <see cref="WireAsync"/> 在构造完成后执行一次后绑定。
    /// 3) <see cref="DisposeAsync"/> 先逆序 await 异步关闭，再逆序释放同步资源；
    ///    <see cref="ForceDispose"/> 跳过异步关闭，只释放同步资源，幂等且不抛。
    /// </summary>
    public interface IClientCompositionRoot : ITickable
    {
        /// <summary>按阅读顺序构造全部单元；失败即逆序回滚已成功部分后重抛。</summary>
        UniTask BuildAsync(ClientScope rootScope, CancellationToken ct);

        /// <summary>后绑定阶段：把"构造时还不存在"的依赖一次性接上（未接时单元自身走降级实现）。</summary>
        UniTask WireAsync(CancellationToken ct);

        /// <summary>两阶段关闭：逆序 await 异步关闭 → 逆序 Dispose 同步资源。幂等。</summary>
        UniTask DisposeAsync(CancellationToken ct);

        /// <summary>强制关闭：跳过异步关闭，只逆序 Dispose 同步资源。幂等、不抛。</summary>
        void ForceDispose();

        /// <summary>已完成的单元名（构造顺序＝启动日志顺序；诊断用，非解析入口）。</summary>
        IReadOnlyList<string> Steps { get; }
    }
}
