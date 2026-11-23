using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.HotFramework.UI.Form;

namespace LiteGame.HotFramework.UI.Transition
{
    /// <summary>Page animations must stop touching the page when the token is cancelled.</summary>
    public interface ITransitionStrategy
    {
        UniTask PlayShow(UIForm form, CancellationToken ct);
        UniTask PlayClose(UIForm form, CancellationToken ct);
    }
}
