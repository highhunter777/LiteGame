using System;
using System.Threading;
using System.Threading.Tasks;
using Server.Features.Actor;

namespace Server.Features.Contracts.Lobby
{
    public sealed class ActorInstanceRegistration : IInstanceRegistration
    {
        public static readonly ActorRoute<InstanceRegisterCommand, InstanceRegistrationReply> Route =
            new ActorRoute<InstanceRegisterCommand, InstanceRegistrationReply>("meta/lobby/register-instance");

        private readonly ActorRouter _router;

        public ActorInstanceRegistration(ActorRouter router) =>
            _router = router ?? throw new ArgumentNullException(nameof(router));

        public Task<InstanceRegistrationReply> RegisterAsync(InstanceRegisterCommand command,
            CancellationToken cancellationToken) => _router.AskAsync(Route, command, cancellationToken);
    }
}
