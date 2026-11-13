using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteFramework.Hosting.Abstractions
{
    /// <summary>
    /// 线性组合根契约（《客户端目标架构总设计》§2）：产品侧一个类从上往下 new 出全部依赖，
    /// Host 只负责"何时建、何时绑定、何时拆"。
    /// 三段契约（调用方必须知道）：
    /// 1) <see cref="BuildAsync"/> 在全部装配段初始化**之前**执行一次；它经
    ///    <see cref="ClientContext.Put{T}"/> 登记的产物对后续装配段可见。任一步抛异常即逆序释放已成功部分后重抛。
    /// 2) <see cref="WireAsync"/> 在全部装配段初始化**之后**、跨域装订与装配面密封**之前**执行一次：
    ///    构造环（"后面才有的东西被前面用"）在这里做一次性后绑定，不靠调整段顺序解决。
    /// 3) <see cref="DisposeAsync"/> 在全部装配段关闭**之后**执行一次：先逆序 await 异步关闭，
    ///    **再**逆序释放同步资源。<see cref="ForceDispose"/> 是强制路径（进程退出/超时兜底）：
    ///    跳过异步关闭、只逆序释放同步资源，幂等且不抛。
    /// </summary>
    public interface IClientCompositionRoot
    {
        /// <summary>按阅读顺序构造并登记全部单元；失败即逆序回滚已成功部分后重抛。</summary>
        UniTask BuildAsync(ClientContext context, CancellationToken ct);

        /// <summary>后绑定阶段：把"构造时还不存在"的依赖一次性接上（未接时单元自身走降级实现）。</summary>
        UniTask WireAsync(ClientContext context, CancellationToken ct);

        /// <summary>两阶段关闭：逆序 await 异步关闭 → 逆序 Dispose 同步资源。幂等。</summary>
        UniTask DisposeAsync(CancellationToken ct);

        /// <summary>强制关闭：跳过异步关闭，只逆序 Dispose 同步资源。幂等、不抛。</summary>
        void ForceDispose();

        /// <summary>已完成的单元名（构造顺序＝启动日志顺序；诊断用，非解析入口）。</summary>
        IReadOnlyList<string> Steps { get; }
    }
}
