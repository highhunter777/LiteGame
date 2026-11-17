using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Dispatch;
using LiteFramework.Core.Logging;

namespace LiteFramework.Core.Command
{
    /// <summary>主线程命令执行、发现与审计；排队和历史均绑定原注册实例。</summary>
    public sealed class CommandBus : IModuleStats, ITickable
    {
        private const int HistoryCapacity = 64;
        private const int AuditCapacity = DiagnosticsDefaults.AuditRingCapacity;
        private readonly Dictionary<Type, Registration> _handlers = new Dictionary<Type, Registration>(16);
        private readonly FrameDispatchQueue<Invocation> _queue;
        private readonly List<Invocation> _undo = new List<Invocation>(HistoryCapacity);
        private readonly List<Invocation> _redo = new List<Invocation>(HistoryCapacity);
        private readonly CommandAuditEntry[] _audit = new CommandAuditEntry[AuditCapacity];
        private readonly bool _gmEnabled;
        private long _registeredSeq;
        private long _sent;
        private long _gmBlocked;
        private long _failed;
        private long _queuedDropped;
        private int _auditNext;
        private long _auditSeq;

        public int MaxQueued => _queue.Capacity;
        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        public CommandBus(bool gmEnabled = true, int maxQueued = QueueLimits.DefaultCapacity)
        {
            if (maxQueued < 1) throw new ArgumentOutOfRangeException(nameof(maxQueued));
            _gmEnabled = gmEnabled;
            _queue = new FrameDispatchQueue<Invocation>(maxQueued, DispatchQueued);
        }

        public IDisposable Register<TCommand>(ICommandHandler<TCommand> handler,
            CommandOptions options = null) where TCommand : ICommand
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            return RegisterCore(typeof(TCommand), options, execute: command => handler.Execute((TCommand)command));
        }

        public IDisposable RegisterUndoable<TCommand>(IUndoableCommandHandler<TCommand> handler,
            CommandOptions options = null) where TCommand : ICommand
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            return RegisterCore(typeof(TCommand), options,
                execute: command => handler.Execute((TCommand)command), undo: command => handler.Undo((TCommand)command));
        }

        public IDisposable RegisterAsync<TCommand>(IAsyncCommandHandler<TCommand> handler,
            CommandOptions options = null) where TCommand : ICommand
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            return RegisterCore(typeof(TCommand), options,
                executeAsync: (command, ct) => handler.ExecuteAsync((TCommand)command, ct));
        }

        private Registration RegisterCore(Type type, CommandOptions options,
            Func<ICommand, CommandResult> execute = null,
            Func<ICommand, CancellationToken, ValueTask<CommandResult>> executeAsync = null,
            Action<ICommand> undo = null)
        {
            if (_handlers.ContainsKey(type))
                throw new InvalidOperationException($"命令 {type.Name} 已有处理器；替换前须注销原注册");
            var registration = new Registration(this, type, options, _registeredSeq++, execute, executeAsync, undo);
            _handlers.Add(type, registration);
            return registration;
        }

        public bool HasHandler<TCommand>() where TCommand : ICommand => _handlers.ContainsKey(typeof(TCommand));

        /// <summary>按实际命令类型同步执行；无注册或同步/异步形态不符为编程错误。</summary>
        public CommandResult Send(ICommand command)
            => Execute(Resolve(command, asynchronous: false), command, replay: false);

        /// <summary>入队时绑定当前同步注册；到期前注销即丢弃，不交给同类型的新注册。</summary>
        public void SendQueued(ICommand command, int delayFrames = 0)
        {
            Registration registration = Resolve(command, asynchronous: false);
            if (!_queue.TryEnqueue(new Invocation(registration, command), Math.Max(0, delayFrames)))
            {
                _queuedDropped++;
                Log.Error($"命令队列溢出丢弃（MaxQueued={MaxQueued}）: {registration.Type.Name}", LogTag.Command);
            }
        }

        public void Tick(float realDelta) => _queue.Tick();

        private void DispatchQueued(Invocation invocation)
        {
            if (!invocation.Registration.Active)
            {
                RecordAudit(invocation.Registration.Type, false, CommandReject.HandlerRejected, "排队命令的注册已注销");
                return;
            }
            Execute(invocation.Registration, invocation.Command, replay: false);
        }

        /// <summary>异步执行与同步执行共用权限、失败归一和审计；取消原样传播。</summary>
        public async ValueTask<CommandResult> SendAsync(ICommand command, CancellationToken ct = default)
        {
            Registration registration = Resolve(command, asynchronous: true);
            if (!TryBegin(registration, out CommandResult blocked)) return blocked;
            CommandResult result;
            try { result = await registration.ExecuteAsync(command, ct); }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                return HandlerFault(registration, failure);
            }
            if (result.Ok) _redo.Clear();
            return Complete(registration, result);
        }

        private Registration Resolve(ICommand command, bool asynchronous)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            Type type = command.GetType();
            if (!_handlers.TryGetValue(type, out Registration registration))
                throw new InvalidOperationException($"命令 {type.Name} 无处理器");
            if (asynchronous ? registration.ExecuteAsync == null : registration.Execute == null)
                throw new InvalidOperationException($"命令 {type.Name} 未注册{(asynchronous ? "异步" : "同步")}处理器");
            return registration;
        }

        private CommandResult Execute(Registration registration, ICommand command, bool replay)
        {
            if (!TryBegin(registration, out CommandResult blocked)) return blocked;
            CommandResult result;
            try { result = registration.Execute(command); }
            catch (Exception failure) { return HandlerFault(registration, failure); }
            if (result.Ok && !replay) _redo.Clear();
            if (result.Ok && registration.Active && registration.Undo != null)
            {
                _undo.Add(new Invocation(registration, command));
                if (_undo.Count > HistoryCapacity) _undo.RemoveAt(0);
            }
            return Complete(registration, result);
        }

        private bool TryBegin(Registration registration, out CommandResult blocked)
        {
            _sent++;
            blocked = default;
            if (!registration.GmOnly || _gmEnabled) return true;
            _gmBlocked++;
            blocked = CommandResult.Fail(CommandReject.GmBlocked, "GM 命令在当前构建不可用");
            RecordAudit(registration.Type, false, blocked.Reason, blocked.Detail);
            return false;
        }

        private CommandResult HandlerFault(Registration registration, Exception failure)
        {
            Log.Error(failure, $"Command.{registration.Type.Name}");
            return Complete(registration, CommandResult.Fail(CommandReject.HandlerFault, failure.Message));
        }

        private CommandResult Complete(Registration registration, CommandResult result)
        {
            if (!result.Ok)
            {
                _failed++;
                if (result.Reason == CommandReject.None)
                    result = CommandResult.Fail(CommandReject.HandlerRejected, result.Detail);
            }
            RecordAudit(registration.Type, result.Ok, result.Reason, result.Detail);
            return result;
        }

        /// <summary>撤销成功转入重做栈；失败条目丢弃，注销时清除该注册的全部历史。</summary>
        public bool Undo()
        {
            if (_undo.Count == 0) return false;
            Invocation invocation = Pop(_undo);
            try
            {
                invocation.Registration.Undo(invocation.Command);
                if (invocation.Registration.Active) _redo.Add(invocation);
                RecordAudit(invocation.Registration.Type, true, CommandReject.None, "Undo");
                return true;
            }
            catch (Exception failure)
            {
                HandlerFault(invocation.Registration, failure);
                return false;
            }
        }

        /// <summary>重放原注册的执行链；保留其他待重做项，成功重新进入撤销栈。</summary>
        public bool Redo()
        {
            if (_redo.Count == 0) return false;
            Invocation invocation = Pop(_redo);
            return Execute(invocation.Registration, invocation.Command, replay: true).Ok;
        }

        private static Invocation Pop(List<Invocation> stack)
        {
            int last = stack.Count - 1;
            Invocation invocation = stack[last];
            stack.RemoveAt(last);
            return invocation;
        }

        private void Unregister(Registration registration)
        {
            if (_handlers.TryGetValue(registration.Type, out Registration current)
                && ReferenceEquals(current, registration)) _handlers.Remove(registration.Type);
            _undo.RemoveAll(entry => ReferenceEquals(entry.Registration, registration));
            _redo.RemoveAll(entry => ReferenceEquals(entry.Registration, registration));
        }

        private void RecordAudit(Type type, bool ok, CommandReject reason, string detail)
        {
            _audit[_auditNext] = new CommandAuditEntry(++_auditSeq, type, ok, reason, detail);
            _auditNext = (_auditNext + 1) % AuditCapacity;
        }

        public IReadOnlyList<CommandInfo> GetRegisteredInfos()
        {
            var list = new List<CommandInfo>(_handlers.Count);
            foreach (Registration registration in _handlers.Values)
                list.Add(new CommandInfo(registration.Type, registration.GmOnly,
                    registration.Description, registration.RegisteredAt));
            return list;
        }

        public IReadOnlyList<CommandAuditEntry> GetAuditLog()
        {
            int count = (int)Math.Min(_auditSeq, AuditCapacity);
            var list = new List<CommandAuditEntry>(count);
            int start = (_auditNext - count + AuditCapacity) % AuditCapacity;
            for (int i = 0; i < count; i++) list.Add(_audit[(start + i) % AuditCapacity]);
            return list;
        }

        public string StatsName => "CommandBus";

        public void Snapshot(Dictionary<string, string> into)
        {
            into.Clear();
            into["Registered"] = _handlers.Count.ToString();
            into["Sent"] = _sent.ToString();
            into["GmBlocked"] = _gmBlocked.ToString();
            into["Failed"] = _failed.ToString();
            into["QueuedDropped"] = _queuedDropped.ToString();
        }

        private readonly struct Invocation
        {
            internal readonly Registration Registration;
            internal readonly ICommand Command;
            internal Invocation(Registration registration, ICommand command)
            {
                Registration = registration;
                Command = command;
            }
        }

        private sealed class Registration : IDisposable
        {
            private CommandBus _owner;
            internal readonly Type Type;
            internal readonly bool GmOnly;
            internal readonly string Description;
            internal readonly long RegisteredAt;
            internal Func<ICommand, CommandResult> Execute;
            internal Func<ICommand, CancellationToken, ValueTask<CommandResult>> ExecuteAsync;
            internal Action<ICommand> Undo;
            internal bool Active => _owner != null;

            internal Registration(CommandBus owner, Type type, CommandOptions options, long registeredAt,
                Func<ICommand, CommandResult> execute,
                Func<ICommand, CancellationToken, ValueTask<CommandResult>> executeAsync, Action<ICommand> undo)
            {
                _owner = owner;
                Type = type;
                GmOnly = options?.GmOnly ?? false;
                Description = options?.Description;
                RegisteredAt = registeredAt;
                Execute = execute;
                ExecuteAsync = executeAsync;
                Undo = undo;
            }

            public void Dispose()
            {
                CommandBus owner = _owner;
                if (owner == null) return;
                _owner = null;
                try { owner.Unregister(this); }
                finally
                {
                    Execute = null;
                    ExecuteAsync = null;
                    Undo = null;
                }
            }
        }
    }

    /// <summary>当前命令注册的发现快照。</summary>
    public readonly struct CommandInfo
    {
        public readonly Type CommandType;
        public readonly bool GmOnly;
        public readonly string Description;
        public readonly long RegisteredAt;

        public CommandInfo(Type commandType, bool gmOnly, string description, long registeredAt)
        {
            CommandType = commandType;
            GmOnly = gmOnly;
            Description = description;
            RegisteredAt = registeredAt;
        }
    }

    /// <summary>命令执行或历史操作的审计快照。</summary>
    public readonly struct CommandAuditEntry
    {
        public readonly long Seq;
        public readonly Type CommandType;
        public readonly bool Ok;
        public readonly CommandReject Reason;
        public readonly string Detail;

        internal CommandAuditEntry(long seq, Type commandType, bool ok, CommandReject reason, string detail)
        {
            Seq = seq;
            CommandType = commandType;
            Ok = ok;
            Reason = reason;
            Detail = detail;
        }
    }
}
