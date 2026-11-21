using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.UI.Form;

namespace LiteFramework.Services.UI.Transition.Stages
{
    public sealed class InstantTransition : ITransitionStrategy
    {
        public UniTask PlayShow(UIForm form, CancellationToken ct) => UniTask.CompletedTask;
        public UniTask PlayClose(UIForm form, CancellationToken ct) => UniTask.CompletedTask;
    }
}
