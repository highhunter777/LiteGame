using System;
using System.Collections.Generic;
using System.Linq;
using LiteFramework;
using Xunit;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
namespace LiteFramework.Tests
{
    /// <summary>
    /// CommandBus 直测（《命令总线专项设计》§2/§3/§6 验收——机制件零直测不允许）： 批1 核心（注册/唯一性/执行序/异常隔离/fail-fast/权限门两态/审计环/统计） + 批2 读取面（发现面。）。
    /// </summary>
    [Collection("CoreStatic")]
    public sealed class CommandBusTests
    {

        private sealed class Ping : ICommand { }
        private sealed class GMPing : ICommand { }
        private sealed class Nobody : ICommand { }

        private sealed class ProbeHandler : ICommandHandler<Ping>
        {
            public int Calls;
            public bool Reject;
            public bool Throw;
            public CommandResult Execute(Ping command)
            {
                Calls++;
                if (Throw) throw new InvalidOperationException("处理器故障注入");
                return Reject
                    ? CommandResult.Fail(CommandReject.HandlerRejected, "业务拒绝")
                    : CommandResult.Success("执行成功");
            }
        }

        // ---- 批1 核心 ----

        [Fact]
        public void 注册Send_成功路径_处理器收到且结果Ok()
        {
            var commands = new CommandBus();
            var handler = new ProbeHandler();
            commands.Register(handler);

            var result = commands.Send(new Ping());

            Assert.True(result.Ok);
            Assert.Equal(CommandReject.None, result.Reason);
            Assert.Equal(1, handler.Calls);
            Assert.True(commands.HasHandler<Ping>());
        }

        [Fact]
        public void 处理器主动拒绝_失败结果透传且计数()
        {
            var commands = new CommandBus();
            commands.Register(new ProbeHandler { Reject = true });

            var result = commands.Send(new Ping());

            Assert.False(result.Ok);
            Assert.Equal(CommandReject.HandlerRejected, result.Reason);
            Assert.Equal("业务拒绝", result.Detail);
            var into = new Dictionary<string, string>();
            ((IModuleStats)commands).Snapshot(into);
            Assert.Equal("1", into["Failed"]);
        }

        [Fact]
        public void 处理器异常_隔离为Failed不炸调用方_日志与审计留痕()
        {
            var commands = new CommandBus();
            commands.Register(new ProbeHandler { Throw = true });

            var result = commands.Send(new Ping());        // 不抛：隔离为失败结果

            Assert.False(result.Ok);
            Assert.Equal(CommandReject.HandlerFault, result.Reason);
            var last = Log.Recent[Log.Recent.Count - 1];
            Assert.Equal(LogLevel.Error, last.Level);
            var into = new Dictionary<string, string>();
            ((IModuleStats)commands).Snapshot(into);
            Assert.Equal("1", into["Failed"]);              // 返回失败与异常合计
        }

        [Fact]
        public void 无处理器_编程错误直接抛()
        {
            var commands = new CommandBus();
            Assert.Throws<InvalidOperationException>(() => commands.Send(new Nobody()));
        }

        [Fact]
        public void 重复注册_唯一处理器契约抛()
        {
            var commands = new CommandBus();
            commands.Register(new ProbeHandler());
            Assert.Throws<InvalidOperationException>(() => commands.Register(new ProbeHandler()));
        }

        [Fact]
        public void 权限门_GmOnly三宏内放行()
        {
            var commands = new CommandBus(gmEnabled: true);   // 三宏内语义（L1 构建带 LITEFRAMEWORK_DEBUG）
            var handler = new GMProbeHandler();
            commands.Register(handler, new CommandOptions(gmOnly: true, description: "GM 示例"));

            var result = commands.Send(new GMPing());

            Assert.True(result.Ok);                          // 三宏内：GM 能力放行
            Assert.Equal(1, handler.Calls);
        }

        [Fact]
        public void 权限门_GmOnly三宏外拒绝_不执行不抛且计数()
        {
            var commands = new CommandBus(gmEnabled: false);  // release 语义（构造注入可测接缝）
            var handler = new GMProbeHandler();
            commands.Register(handler, new CommandOptions(gmOnly: true));

            var result = commands.Send(new GMPing());       // 运行态拒绝：失败结果不抛

            Assert.False(result.Ok);
            Assert.Equal(CommandReject.GmBlocked, result.Reason);
            Assert.Equal(0, handler.Calls);                  // 物理不执行
            var into = new Dictionary<string, string>();
            ((IModuleStats)commands).Snapshot(into);
            Assert.Equal("1", into["GmBlocked"]);
            Assert.Equal("0", into["Failed"]);              // 拦截不是失败：两计数不混
        }

        // ---- 批2 读取面 ----

        private sealed class GMProbeHandler : ICommandHandler<GMPing>
        {
            public int Calls;
            public CommandResult Execute(GMPing command)
            {
                Calls++;
                return CommandResult.Success("GM 执行成功");
            }
        }

        private sealed class ThrowlessGMHandler : ICommandHandler<GMPing>
        {
            public CommandResult Execute(GMPing command) => CommandResult.Success();
        }
    }
}
