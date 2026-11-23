using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Server.Features.Contracts.Profile
{
    public interface ISettlementSubmission
    {
        /// <summary>Submit a freshly constructed or deserialized payload. Submission transfers ownership of the entire object graph to the receiver.</summary>
        Task<SettlementSubmissionReply> SubmitAsync(LiteProtocol.MetaWire.Match.MatchResultSubmission submission, CancellationToken cancellationToken);
    }

    public enum SettlementSubmissionStatus
    {
        Unavailable,
        Accepted,
        Invalid,
        Conflict,
    }

    // Failure is for backend diagnostics only. Never include storage exception contents or expose it on the wire.
    public readonly struct SettlementSubmissionReply
    {
        public SettlementSubmissionReply(SettlementSubmissionStatus status, MatchSettlementResponse response = null,
            IReadOnlyList<string> errors = null, string failure = null)
        {
            Status = status;
            Response = response;
            Errors = errors;
            Failure = failure;
        }

        public SettlementSubmissionStatus Status { get; }
        public MatchSettlementResponse Response { get; }
        public IReadOnlyList<string> Errors { get; }
        public string Failure { get; }
    }
}
