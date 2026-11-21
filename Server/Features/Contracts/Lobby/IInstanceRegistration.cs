using System.Threading;
using System.Threading.Tasks;

namespace Server.Features.Contracts.Lobby
{
    public interface IInstanceRegistration
    {
        /// <summary>Transfers ownership of the command and its room reports to the receiver.</summary>
        Task<InstanceRegistrationReply> RegisterAsync(InstanceRegisterCommand command, CancellationToken cancellationToken);
    }

    public enum InstanceRegistrationStatus
    {
        Unavailable,
        Accepted,
        Invalid,
        RegistryFull,
    }

    public readonly struct InstanceRegistrationReply
    {
        public InstanceRegistrationReply(InstanceRegistrationStatus status, long heartbeatTtlMs = 0, string reason = null)
        {
            Status = status;
            HeartbeatTtlMs = heartbeatTtlMs;
            Reason = reason;
        }

        public InstanceRegistrationStatus Status { get; }
        public long HeartbeatTtlMs { get; }
        public string Reason { get; }
    }
}
