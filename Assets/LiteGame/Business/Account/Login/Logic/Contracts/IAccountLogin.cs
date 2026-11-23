using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.Business.Account.Login.Logic.Contracts
{
    public interface IAccountLogin
    {
        bool IsConfigured { get; }
        string AccountId { get; }
        string ServerUrl { get; }
        string Version { get; }

        UniTask<MetaResult<bool>> GuestLoginAsync(CancellationToken ct = default);
    }
}
