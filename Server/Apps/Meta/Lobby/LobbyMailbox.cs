using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Server.Apps.Meta.Loadout;
using Server.Features.Actor;
using Server.Features.Contracts.Lobby;
using MetaOps = Server.Apps.Meta.Ops.Ops;
using TicketResult = Server.Apps.Meta.Lobby.JoinTicketIssueUseCase.Result;

namespace Server.Apps.Meta.Lobby
{
    internal sealed class LobbyMailbox : IInstanceRegistration, ILobbyRequests, IHostedLifecycleService, IDisposable
    {
        private const int RegistrationLane = 0;
        private const int RequestLane = 1;

        private static readonly TicketResult NoCapacity = new TicketResult.NoCapacity();

        private readonly InstanceRegistry _registry;
        private readonly JoinTicketIssueUseCase _ticket;
        private readonly CreateRoomUseCase _create;
        private readonly MetaOps _ops;
        private readonly LoadoutUseCase _loadout;
        private readonly SerialActorMailbox _mailbox;

        public LobbyMailbox(InstanceRegistry registry, JoinTicketIssueUseCase ticket, CreateRoomUseCase create,
            MetaOps ops, int capacity, LoadoutUseCase loadout = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _ticket = ticket ?? throw new ArgumentNullException(nameof(ticket));
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _ops = ops ?? throw new ArgumentNullException(nameof(ops));
            _loadout = loadout;
            if (capacity <= 0 || capacity > int.MaxValue / 2)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            _mailbox = new SerialActorMailbox(capacity, capacity);
        }

        public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StartAsync(CancellationToken cancellationToken) => _mailbox.StartAsync(cancellationToken);
        public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StoppingAsync(CancellationToken cancellationToken)
        {
            _mailbox.Complete();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => _mailbox.StopAsync(cancellationToken);
        public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public void Dispose() => _mailbox.Dispose();

        public Task<InstanceRegistrationReply> RegisterAsync(InstanceRegisterCommand command,
            CancellationToken cancellationToken) => _mailbox.AskAsync(
                RegistrationLane, command,
                (request, _) => new ValueTask<InstanceRegistrationReply>(HandleRegistration(request)),
                RejectRegistration, cancellationToken);

        public Task<TicketResult> IssueAsync(string accountId, JoinTicketCommand command,
            CancellationToken cancellationToken) => _mailbox.AskAsync(
                RequestLane, (AccountId: accountId, Command: command),
                async (request, ct) =>
                {
                    (int primary, int secondary) = await ResolveActiveLoadoutAsync(request.AccountId, ct);
                    return _ticket.Issue(request.AccountId, request.Command,
                        primaryWeaponId: primary, secondaryWeaponId: secondary);
                },
                RejectTicketRequest, cancellationToken);

        public Task<TicketResult> CreateAsync(string accountId, CreateRoomCommand command,
            CancellationToken cancellationToken) => _mailbox.AskAsync(
                RequestLane, (AccountId: accountId, Command: command),
                async (request, ct) =>
                {
                    (int primary, int secondary) = await ResolveActiveLoadoutAsync(request.AccountId, ct);
                    return _create.Create(request.AccountId, request.Command, primary, secondary);
                },
                RejectTicketRequest, cancellationToken);

        private async ValueTask<(int primary, int secondary)> ResolveActiveLoadoutAsync(string accountId, CancellationToken ct)
        {
            if (_loadout == null || string.IsNullOrWhiteSpace(accountId)) return (-1, -1);
            try { return await _loadout.GetActiveWeaponsAsync(accountId, ct); }
            catch { return (-1, -1); }
        }

        public Task<List<LiteProtocol.MetaWire.Lobby.LobbyInstanceView>> ProjectRoomsAsync(CancellationToken cancellationToken) =>
            _mailbox.AskAsync(RequestLane, default(RoomProjectionRequest),
                (_, _) => new ValueTask<List<LiteProtocol.MetaWire.Lobby.LobbyInstanceView>>(_registry.ProjectRooms()),
                _ => RejectRequest<List<LiteProtocol.MetaWire.Lobby.LobbyInstanceView>>(null), cancellationToken);

        private InstanceRegistrationReply RejectRegistration(ActorRejection rejection)
        {
            if (rejection == ActorRejection.Full) _ops.CountInstanceRegistrationMailboxFull();
            return new InstanceRegistrationReply(InstanceRegistrationStatus.Unavailable);
        }

        private TicketResult RejectTicketRequest(ActorRejection _) => RejectRequest(NoCapacity);

        private TReply RejectRequest<TReply>(TReply unavailable)
        {
            _ops.CountLobbyRequestMailboxRejected();
            return unavailable;
        }

        private InstanceRegistrationReply HandleRegistration(InstanceRegisterCommand command)
        {
            switch (_registry.Register(command, out string reason))
            {
                case InstanceRegistry.RegisterResult.Accepted:
                    _ops.CountInstanceRegister();
                    return new InstanceRegistrationReply(InstanceRegistrationStatus.Accepted, _registry.HeartbeatTtlMs);
                case InstanceRegistry.RegisterResult.InvalidFields:
                    return new InstanceRegistrationReply(InstanceRegistrationStatus.Invalid, reason: reason);
                case InstanceRegistry.RegisterResult.RegistryFull:
                    return new InstanceRegistrationReply(InstanceRegistrationStatus.RegistryFull, reason: reason);
                default:
                    throw new InvalidOperationException("Unexpected instance registration result.");
            }
        }

        private readonly struct RoomProjectionRequest { }
    }
}
