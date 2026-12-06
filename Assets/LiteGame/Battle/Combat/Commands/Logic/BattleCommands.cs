using LiteMath;
using System;
using LiteFramework;
using LiteFramework.Services.Command;
using LiteSim;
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

        public void RequestTeleportToAim() => _commands.Send(new TeleportToAimCommand());
    }

    /// <summary>传送命令（GM/dev 专用）：把本地角色传送到准心落点。</summary>
    public sealed class TeleportToAimCommand : ICommand { }

    /// <summary>传送处理器（dev 专用，GmOnly 注册）。</summary>
    public sealed class TeleportToAimHandler : ICommandHandler<TeleportToAimCommand>
    {
        private readonly Func<Vector3?> _aimOf;
        private readonly Func<SimVector3?> _originOf;
        private readonly Action<SimVector3> _dispatch;

        public TeleportToAimHandler(Func<Vector3?> aimOf, Func<SimVector3?> originOf, Action<SimVector3> dispatch)
        {
            _aimOf = aimOf ?? throw new ArgumentNullException(nameof(aimOf));
            _originOf = originOf ?? throw new ArgumentNullException(nameof(originOf));
            _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
        }

        public CommandResult Execute(TeleportToAimCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            SimVector3? origin = _originOf();
            if (origin == null)
                return CommandResult.Fail(CommandReject.HandlerRejected, "本地实体未就绪");

            Vector3? aim = _aimOf();
            if (aim == null)
                return CommandResult.Fail(CommandReject.HandlerRejected, "无瞄准点（准心未解算）");

            if (aim.Value.x == origin.Value.X && aim.Value.y == origin.Value.Y && aim.Value.z == origin.Value.Z)
                return CommandResult.Fail(CommandReject.HandlerRejected, "目标即当前位置——无需传送");

            _dispatch(new SimVector3(aim.Value.x, aim.Value.y, aim.Value.z));
            return CommandResult.Success("传送请求已交权威侧");
        }
    }
}
