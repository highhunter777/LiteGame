using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.UI.Form;

namespace LiteFramework.Services.UI.Transition
{
    /// <summary>Page animations must stop touching the page when the token is cancelled.</summary>
    public interface ITransitionStrategy
    {
        UniTask PlayShow(UIForm form, CancellationToken ct);
        UniTask PlayClose(UIForm form, CancellationToken ct);
    }
}
