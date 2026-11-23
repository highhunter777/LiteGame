using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.HotFramework.UI.Form;

namespace LiteGame.HotFramework.UI.Transition.Stages
{
    public sealed class InstantTransition : ITransitionStrategy
    {
        public UniTask PlayShow(UIForm form, CancellationToken ct) => UniTask.CompletedTask;
        public UniTask PlayClose(UIForm form, CancellationToken ct) => UniTask.CompletedTask;
    }
}
