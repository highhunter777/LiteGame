using System;
using LiteFramework;
using LiteFramework.Core.Command;
using LiteSim;
using LiteSim.Determinism;
using UnityEngine;

namespace LiteGame.Battle.Combat.Commands.Logic
{
    /// <summary>战斗命令端口（流程 → 战斗域）：流程只表达"要做什么"，命令类型与派发策略归战斗域。
    /// 这样流程段不再认识 <c>TeleportToAimCommand</c> 之类的战斗内部件。</summary>
    public interface IBattleCommands
    {
        /// <summary>请求把本地角色传送到瞄准点（开发形态；是否生效由实现方与开发会话开关决定）。</summary>
        void RequestTeleportToAim();
    }

    /// <summary>战斗命令端口的战斗域实现：把语义请求翻成命令入队（撤销/重做/排队派发归命令总线）。</summary>
    public sealed class BattleCommands : IBattleCommands
    {
        private readonly CommandBus _commands;

        public BattleCommands(CommandBus commands)
            => _commands = commands ?? throw new ArgumentNullException(nameof(commands));

        public void RequestTeleportToAim() => _commands.SendQueued(new TeleportToAimCommand());
    }

    /// <summary>传送命令（GM/dev 专用）：T 键与 GM 面板的"传送到准心"统一经命令总线派发——
    /// 排队命令在帧边界执行（OnGUI/输入回调不直改运行态），成功入撤销栈（撤销 = 回出发位）。
    /// <see cref="Origin"/> 由处理器在 Execute 时回填（出发位在派发时刻才确定——入队方不填）。</summary>
    public sealed class TeleportToAimCommand : ICommand
    {
        /// <summary>出发位（Execute 捕获；Undo 回传——撤销即"传回传送前所在地"）。</summary>
        public SimVector3 Origin;
    }

    /// <summary>
    /// 传送处理器（dev 专用，GmOnly 注册）：Execute = 解析准心点 → 记录出发位 → 交权威侧分发 （本地服宿主钩子，见 ILocalTestHooks.TeleportDispatch）。
    /// </summary>
    public sealed class TeleportToAimHandler : IUndoableCommandHandler<TeleportToAimCommand>
    {
        private readonly Func<Vector3?> _aimOf;              // 准心点（null = 未解算）
        private readonly Func<SimVector3?> _originOf;        // 本地实体当前位置（null = 未就绪）
        private readonly Action<SimVector3> _dispatch;       // 交权威侧执行

        public TeleportToAimHandler(Func<Vector3?> aimOf, Func<SimVector3?> originOf, Action<SimVector3> dispatch)
        {
            _aimOf = aimOf ?? throw new ArgumentNullException(nameof(aimOf));
            _originOf = originOf ?? throw new ArgumentNullException(nameof(originOf));
            _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
        }

        /// <summary>派发传送请求；出发位随命令留档（撤销回传用）。目标即当前位置 = 拒绝（重入守卫）。</summary>
        public CommandResult Execute(TeleportToAimCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            SimVector3? origin = _originOf();
            if (origin == null)
                return CommandResult.Fail(CommandReject.HandlerRejected, "本地实体未就绪——无从记录出发位");

            Vector3? aim = _aimOf();
            if (aim == null)
                return CommandResult.Fail(CommandReject.HandlerRejected, "无瞄准点（准心未解算）");

            command.Origin = origin.Value;
            if (aim.Value.x == origin.Value.X && aim.Value.y == origin.Value.Y && aim.Value.z == origin.Value.Z)
                return CommandResult.Fail(CommandReject.HandlerRejected, "目标即当前位置——无需传送");

            _dispatch(new SimVector3(aim.Value.x, aim.Value.y, aim.Value.z));
            return CommandResult.Success("传送请求已交权威侧");
        }

        /// <summary>撤销 = 回出发位（同一条权威通道——一致性由同一分发闭包保证）。</summary>
        public void Undo(TeleportToAimCommand command) => _dispatch(command.Origin);
    }
}
