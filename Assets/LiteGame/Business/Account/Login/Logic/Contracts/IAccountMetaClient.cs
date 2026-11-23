using System.Threading;
using Cysharp.Threading.Tasks;
using LiteProtocol.MetaWire.Login;
namespace LiteGame.Business.Account.Login.Logic.Contracts
{
    /// <summary>游客登录能力；账号功能不依赖大厅端点。</summary>
    public interface IAccountMetaClient
    {
        UniTask<MetaCall<GuestLoginInfo>> GuestLoginAsync(string deviceId, CancellationToken ct = default);
    }
}
