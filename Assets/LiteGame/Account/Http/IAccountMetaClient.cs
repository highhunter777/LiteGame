using System.Threading;
using Cysharp.Threading.Tasks;
using MetaWire;
namespace LiteGame.Account.Http
{
    /// <summary>游客登录能力；账号功能不依赖大厅端点。</summary>
    public interface IAccountMetaClient
    {
        UniTask<MetaCall<GuestLoginInfo>> GuestLoginAsync(string deviceId, CancellationToken ct = default);
    }
}
