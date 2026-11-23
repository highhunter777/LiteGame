using System;
using LiteFramework;
using LiteFramework.Core.Command;


namespace LiteGame.Battle.Combat.Commands.Logic
{
    /// <summary>战斗命令端口的战斗域实现：把语义请求翻成命令入队（撤销/重做/排队派发归命令总线）。</summary>
    public sealed class BattleCommands : IBattleCommands
    {
        private readonly CommandBus _commands;

        public BattleCommands(CommandBus commands)
            => _commands = commands ?? throw new ArgumentNullException(nameof(commands));

        public void RequestTeleportToAim() => _commands.SendQueued(new TeleportToAimCommand());
    }
}
