using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Server.Features.Contracts.Lobby;

namespace Server.Apps.Meta.Lobby
{
    // Commands are transferred to the receiver. Cancellation can win only before handling starts.
    internal interface ILobbyRequests
    {
        // Returns NoCapacity if the mailbox is not accepting the request.
        Task<JoinTicketIssueUseCase.Result> IssueAsync(string accountId, JoinTicketCommand command,
            CancellationToken cancellationToken);

        // Returns NoCapacity if the mailbox is not accepting the request.
        Task<JoinTicketIssueUseCase.Result> CreateAsync(string accountId, CreateRoomCommand command,
            CancellationToken cancellationToken);

        // Returns null if the mailbox is not accepting the request.
        Task<List<LiteProtocol.MetaWire.Lobby.LobbyInstanceView>> ProjectRoomsAsync(CancellationToken cancellationToken);
    }
}
