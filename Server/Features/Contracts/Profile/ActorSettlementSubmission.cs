using System;
using System.Threading;
using System.Threading.Tasks;
using Server.Features.Actor;

namespace Server.Features.Contracts.Profile
{
    public sealed class ActorSettlementSubmission : ISettlementSubmission
    {
        public static readonly ActorRoute<LiteProtocol.MetaWire.Match.MatchResultSubmission, SettlementSubmissionReply> Route =
            new ActorRoute<LiteProtocol.MetaWire.Match.MatchResultSubmission, SettlementSubmissionReply>("meta/profile/submit-settlement");

        private readonly ActorRouter _router;

        public ActorSettlementSubmission(ActorRouter router) =>
            _router = router ?? throw new ArgumentNullException(nameof(router));

        public Task<SettlementSubmissionReply> SubmitAsync(LiteProtocol.MetaWire.Match.MatchResultSubmission submission,
            CancellationToken cancellationToken) => _router.AskAsync(Route, submission, cancellationToken);
    }
}
