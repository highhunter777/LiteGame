using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.Business.Account.Login.Logic.Contracts;

namespace LiteGame.Business.Lobby.Records.Logic.Contracts
{
    public interface IRecordsQuery
    {
        UniTask<MetaResult<IReadOnlyList<MetaRecordRow>>> ListRecordsAsync(CancellationToken ct = default);
    }
}
