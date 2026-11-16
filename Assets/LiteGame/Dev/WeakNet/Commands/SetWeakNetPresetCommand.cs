#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using LiteFramework;
using LiteFramework.Core.Command;


namespace LiteGame.Dev.WeakNet.Commands
{
    /// <summary>切换弱网预设（低频动作，走命令总线审计）。</summary>
    public sealed class SetWeakNetPresetCommand : ICommand
    {
        public string Preset;
    }
}
#endif
