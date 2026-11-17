using Cysharp.Threading.Tasks;
using LiteFramework.Core.Scope;
using LiteFramework.Services.UI.Anim;
using LiteFramework.Services.UI.Form;

namespace LiteFramework.Services.UI.Transition
{
    /// <summary>转场事件的页面身份与执行期资源；结果由 Runner 单写。</summary>
    public sealed class TransitionContext
    {
        public TransitionMode Mode { get; }
        public UIForm Outgoing { get; }
        public UIForm Incoming { get; }
        public float MaxDuration { get; }

        internal OperationScope Scope { get; }
        internal MotionPlayback Playback { get; }
        internal TransitionResultKind? Result { get; set; }
        internal UniTaskCompletionSource<TransitionOutcome> Completion { get; } = new UniTaskCompletionSource<TransitionOutcome>();

        internal TransitionContext(TransitionMode mode, UIForm outgoing, UIForm incoming, float maxDuration)
        {
            Mode = mode;
            Outgoing = outgoing;
            Incoming = incoming;
            MaxDuration = maxDuration;
            Scope = OperationScope.Start("ui.transition", $"transition:{mode}:{outgoing?.Id ?? 0}->{incoming?.Id ?? 0}");
            Playback = new MotionPlayback(Scope.Token);
        }
    }
}
