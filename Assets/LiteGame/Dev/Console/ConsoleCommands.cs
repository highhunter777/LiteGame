using System;
using LiteFramework;
using LiteFramework.Services.Command;
using LiteGame.Dev.Kernel;

namespace LiteGame.Dev.Console
{
    /// <summary>
    /// 控制台命令行的纯词法解析：空白切分、verb 小写；命令名与参数均不含空格，不做引号语法。
    /// 与 UI/输入后端解耦，供 EditMode 直测。
    /// </summary>
    public static class DebugConsoleCommand
    {
        public static bool TryParse(string line, out string verb, out string[] args)
        {
            verb = null;
            args = Array.Empty<string>();
            if (string.IsNullOrWhiteSpace(line)) return false;

            string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            verb = parts[0].ToLowerInvariant();
            if (parts.Length > 1)
            {
                args = new string[parts.Length - 1];
                Array.Copy(parts, 1, args, 0, args.Length);
            }
            return true;
        }
    }

    /// <summary>GM 示范命令（《命令总线专项设计》§6/批2）：重置时钟——离散调试动作命令化的首个闭环样例；
    /// 与 <see cref="DebugRuntimeTuner"/> 连续旋钮并存不互斥（旋钮不强行命令化）。</summary>
    public sealed class GMResetClockCommand : ICommand { }

    /// <summary>处理器：把时钟落回默认（Scale=1、不暂停）——执行成功后按"命令→事实单向流"由执行方发事件（当前无事件需求，注释登记）。</summary>
    public sealed class GMResetClockHandler : ICommandHandler<GMResetClockCommand>
    {
        private readonly DebugRuntimeTuner _tuner;
        public GMResetClockHandler(DebugRuntimeTuner tuner) { _tuner = tuner; }

        public CommandResult Execute(GMResetClockCommand command)
        {
            _tuner.ResetClock();
            return CommandResult.Success("时钟已重置（Scale=1、不暂停）");
        }
    }
}
