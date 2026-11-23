using System;
using System.Threading;
using System.Threading.Tasks;

namespace LiteFramework.Core.Command
{
    /// <summary>命令标记接口（《命令总线专项设计》§2）：类型即命令、零字段命令合法——
    /// 命令对象生命周期归调用方（Send 同步返回后可复用/池化，中心不持有引用）。</summary>
    public interface ICommand { }

    /// <summary>同步命令处理器（《命令总线专项设计》§2）：单处理器、可拒绝（返回失败结果而非抛）。
    /// Execute 抛异常 = 处理器作者代码缺陷——中心隔离为 Failed 结果（记日志 + 审计留痕，不炸调用方）。</summary>
    public interface ICommandHandler<in TCommand> where TCommand : ICommand
    {
        CommandResult Execute(TCommand command);
    }

    /// <summary>异步命令处理器（《命令总线专项设计》§4）：RegisterAsync 单独注册——同步/异步注册互斥
    /// （同键同桶，类型错配 = 编程错误 fail-fast）。Core 零第三方依赖：ValueTask（BCL）不引 UniTask。</summary>
    public interface IAsyncCommandHandler<in TCommand> where TCommand : ICommand
    {
        ValueTask<CommandResult> ExecuteAsync(TCommand command, CancellationToken ct);
    }

    /// <summary>可撤销处理器（《命令总线专项设计》§4 opt-in 能力件）：追加 Undo(TCommand)。
    /// 同步及排队执行成功进入历史栈（容量 64）；异步命令不记录历史；
    /// 重做 = 重新 Execute。**入栈即移交撤销所有权**——调用方此后不得复用/回收该命令对象
    /// （Undo/Redo 持其引用；注销注册时释放该注册的全部历史）。</summary>
    public interface IUndoableCommandHandler<in TCommand> : ICommandHandler<TCommand> where TCommand : ICommand
    {
        /// <summary>撤销（成功执行后的回滚动作）。抛异常 = 隔离（记日志，该条撤销半途即弃——不回塞防死循环）。</summary>
        void Undo(TCommand command);
    }

    /// <summary>命令注册时的权限与发现描述；注册后不再变化。</summary>
    public sealed class CommandOptions
    {
        public bool GmOnly { get; }
        public string Description { get; }

        public CommandOptions(bool gmOnly = false, string description = null)
        {
            GmOnly = gmOnly;
            Description = description;
        }
    }

    /// <summary>命令拒绝原因（《命令总线专项设计》§2）：审计与诊断的归因面。</summary>
    public enum CommandReject
    {
        /// <summary>成功/无拒绝。</summary>
        None = 0,
        /// <summary>GM 权限门拦截（§3：三宏之外 release 的运行态拒绝——能力隔离，不抛）。</summary>
        GmBlocked,
        /// <summary>处理器主动拒绝（Execute 返回失败）。</summary>
        HandlerRejected,
        /// <summary>处理器异常（作者代码缺陷——隔离为 Failed 结果，不炸调用方）。</summary>
        HandlerFault,
    }

    /// <summary>
    /// 命令执行结果（《命令总线专项设计》§2）：校验/执行失败 = Ok false + Reason/Detail，
    /// 失败走结果不走异常（GmBlocked 是 release 正常路径；无处理器才是编程错误直接抛）。
    /// </summary>
    public readonly struct CommandResult
    {
        public readonly bool Ok;
        public readonly CommandReject Reason;
        public readonly string Detail;

        /// <summary>成功结果（Detail 可选描述——审计与 GM 面板回显用）。</summary>
        public static CommandResult Success(string detail = null)
            => new CommandResult(true, CommandReject.None, detail);

        /// <summary>失败结果（处理器主动拒绝/权限门拦截）。</summary>
        public static CommandResult Fail(CommandReject reason, string detail = null)
            => new CommandResult(false, reason, detail);

        public CommandResult(bool ok, CommandReject reason, string detail)
        {
            Ok = ok; Reason = reason; Detail = detail;
        }
    }
}
