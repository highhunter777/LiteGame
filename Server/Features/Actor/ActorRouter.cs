using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Server.Features.Actor
{
    public sealed class ActorRouter
    {
        private readonly Dictionary<string, IBinding> _routes;

        private ActorRouter(Dictionary<string, IBinding> routes) => _routes = routes;

        internal interface IBinding { }

        // Match the closed generic contract, not a variant delegate conversion.
        private sealed class Binding<TMessage, TReply> : IBinding
        {
            public Binding(Func<TMessage, CancellationToken, Task<TReply>> enqueue) => Enqueue = enqueue;
            public Func<TMessage, CancellationToken, Task<TReply>> Enqueue { get; }
        }

        public static ActorRouter Build(Action<Builder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            var builder = new Builder();
            configure(builder);
            return new ActorRouter(new Dictionary<string, IBinding>(builder.Routes, StringComparer.Ordinal));
        }

        public bool CanRoute<TMessage, TReply>(ActorRoute<TMessage, TReply> route)
        {
            ArgumentNullException.ThrowIfNull(route);
            return _routes.TryGetValue(route.Address, out IBinding entry)
                && entry is Binding<TMessage, TReply>;
        }

        public Task<TReply> AskAsync<TMessage, TReply>(ActorRoute<TMessage, TReply> route, TMessage message,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(route);
            if (!_routes.TryGetValue(route.Address, out IBinding entry)
                || entry is not Binding<TMessage, TReply> binding)
                throw new InvalidOperationException($"Actor route '{route.Address}' is missing or has a different contract.");

            return binding.Enqueue(message, cancellationToken);
        }

        public sealed class Builder
        {
            internal Dictionary<string, IBinding> Routes { get; } = new Dictionary<string, IBinding>(StringComparer.Ordinal);

            internal Builder() { }

            // Bind the ownership boundary (mailbox admission), never the business handler itself.
            public void Register<TMessage, TReply>(ActorRoute<TMessage, TReply> route,
                Func<TMessage, CancellationToken, Task<TReply>> enqueue)
            {
                ArgumentNullException.ThrowIfNull(route);
                ArgumentNullException.ThrowIfNull(enqueue);
                if (!Routes.TryAdd(route.Address, new Binding<TMessage, TReply>(enqueue)))
                    throw new InvalidOperationException($"Actor route '{route.Address}' is already registered.");
            }
        }
    }
}
