using System;

namespace Server.Features.Actor
{
    public sealed class ActorRoute<TMessage, TReply>
    {
        public ActorRoute(string address)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(address);
            Address = address;
        }

        public string Address { get; }
    }
}
