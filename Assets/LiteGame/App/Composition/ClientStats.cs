using System;
using System.Collections.Generic;
using System.Threading;
using LiteFramework.Core.Diagnostics;

namespace LiteGame.App.Composition
{
    /// <summary>Keeps the published statistics view stable and clears it when the client scope closes.</summary>
    internal sealed class ClientStats : IDisposable
    {
        private readonly List<IModuleStats> _sources = new List<IModuleStats>();
        private CancellationTokenRegistration _cancellation;

        internal ClientStats() => View = _sources.AsReadOnly();

        internal IReadOnlyList<IModuleStats> View { get; }

        internal void Capture(CancellationToken ct, params IModuleStats[] sources)
        {
            foreach (var source in sources)
            {
                if (source == null || _sources.Exists(existing => ReferenceEquals(existing, source))) continue;
                _sources.Add(source);
            }
            _cancellation = ct.Register(_sources.Clear);
        }

        public void Dispose()
        {
            _cancellation.Dispose();
            _sources.Clear();
        }
    }
}
