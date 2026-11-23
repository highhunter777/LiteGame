using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using Server.Features.Actor;
using Server.Features.Contracts.Profile;
using MetaOps = Server.Apps.Meta.Ops.Ops;
using ApplyResult = Server.Apps.Meta.Profile.ApplyMatchResultUseCase.Result;

namespace Server.Apps.Meta.Profile
{
    internal sealed class SettlementMailbox : IHostedLifecycleService, IDisposable
    {
        internal const int DefaultCapacity = 64;
        private const int SubmissionLane = 0;

        private readonly ApplyMatchResultUseCase _apply;
        private readonly MetaOps _ops;
        private readonly SerialActorMailbox _mailbox;

        public SettlementMailbox(ApplyMatchResultUseCase apply, MetaOps ops, int capacity = DefaultCapacity)
        {
            _apply = apply ?? throw new ArgumentNullException(nameof(apply));
            _ops = ops ?? throw new ArgumentNullException(nameof(ops));
            _mailbox = new SerialActorMailbox(capacity);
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

        public Task<SettlementSubmissionReply> SubmitAsync(LiteProtocol.MetaWire.Match.MatchResultSubmission submission,
            CancellationToken cancellationToken) => _mailbox.AskAsync(
                SubmissionLane, submission, HandleAsync, RejectSubmission, cancellationToken);

        private static SettlementSubmissionReply RejectSubmission(ActorRejection rejection) =>
            Unavailable(rejection == ActorRejection.Full ? "settlement-mailbox-full" : "settlement-mailbox-not-running");

        private async ValueTask<SettlementSubmissionReply> HandleAsync(LiteProtocol.MetaWire.Match.MatchResultSubmission submission,
            CancellationToken cancellationToken)
        {
            try
            {
                ApplyResult result = await _apply.ExecuteAsync(submission, cancellationToken).ConfigureAwait(false);
                return ToReply(result);
            }
            catch (Exception error) when (error is MongoException or TimeoutException)
            {
                // Driver errors can escape the stores' idempotency reads. Do not expose their contents.
                return Unavailable("settlement-storage-unconfirmed");
            }
        }

        private SettlementSubmissionReply ToReply(ApplyResult result)
        {
            switch (result)
            {
                case ApplyResult.Processed processed:
                    if (processed.Duplicate) _ops.CountMatchResultDuplicate();
                    else _ops.CountMatchResultStore();
                    return new SettlementSubmissionReply(processed.HasConflict
                        ? SettlementSubmissionStatus.Conflict
                        : SettlementSubmissionStatus.Accepted, new MatchSettlementResponse
                    {
                        MatchId = processed.MatchId,
                        Duplicate = processed.Duplicate,
                        Results = processed.Outcomes,
                    });
                case ApplyResult.Rejected rejected:
                    return new SettlementSubmissionReply(SettlementSubmissionStatus.Invalid, errors: rejected.Errors);
                case ApplyResult.Unconfirmed unconfirmed:
                    return Unavailable(unconfirmed.Reason);
                default:
                    throw new InvalidOperationException("Unexpected settlement result.");
            }
        }

        private static SettlementSubmissionReply Unavailable(string failure) =>
            new SettlementSubmissionReply(SettlementSubmissionStatus.Unavailable, failure: failure);
    }
}
