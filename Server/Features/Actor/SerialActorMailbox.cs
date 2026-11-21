using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Server.Features.Actor
{
    // Lanes reserve admission capacity, but all accepted messages share one FIFO.
    public sealed class SerialActorMailbox : IDisposable
    {
        private readonly object _gate = new object();
        private readonly Channel<Pending> _channel;
        private readonly int[] _capacities;
        private readonly int[] _queued;
        private Task _consumer;
        private bool _closed;
        private bool _disposed;

        public SerialActorMailbox(params int[] capacities)
        {
            ArgumentNullException.ThrowIfNull(capacities);
            if (capacities.Length == 0) throw new ArgumentOutOfRangeException(nameof(capacities));
            _capacities = (int[])capacities.Clone();
            _queued = new int[_capacities.Length];
            int total = 0;
            foreach (int capacity in _capacities)
            {
                if (capacity <= 0 || capacity > int.MaxValue - total)
                    throw new ArgumentOutOfRangeException(nameof(capacities));
                total += capacity;
            }
            _channel = Channel.CreateBounded<Pending>(new BoundedChannelOptions(total)
            {
                SingleReader = true,
                FullMode = BoundedChannelFullMode.Wait,
                AllowSynchronousContinuations = false,
            });
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_closed) throw new InvalidOperationException("An actor mailbox cannot restart.");
                cancellationToken.ThrowIfCancellationRequested();
                _consumer ??= Task.Run(ConsumeAsync);
                return Task.CompletedTask;
            }
        }

        public Task<TReply> AskAsync<TMessage, TReply>(int lane, TMessage message,
            Func<TMessage, CancellationToken, ValueTask<TReply>> handle, Func<ActorRejection, TReply> reject,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(handle);
            ArgumentNullException.ThrowIfNull(reject);
            if ((uint)lane >= (uint)_capacities.Length) throw new ArgumentOutOfRangeException(nameof(lane));

            ActorRejection rejection;
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_consumer == null || _closed)
                    rejection = ActorRejection.NotRunning;
                else if (cancellationToken.IsCancellationRequested)
                    return Task.FromCanceled<TReply>(cancellationToken);
                else if (_queued[lane] == _capacities[lane])
                    rejection = ActorRejection.Full;
                else
                {
                    var pending = new Request<TMessage, TReply>(lane, message, handle, cancellationToken);
                    if (!_channel.Writer.TryWrite(pending))
                        throw new InvalidOperationException("Actor mailbox capacity accounting disagrees with its queue.");
                    _queued[lane]++;
                    return pending.WaitForReplyAsync();
                }
            }
            if (rejection == ActorRejection.Full && cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<TReply>(cancellationToken);
            return Task.FromResult(reject(rejection));
        }

        public void Complete()
        {
            lock (_gate) CompleteUnderLock();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                CompleteUnderLock();
                // The shutdown deadline bounds the wait, not the lifetime of accepted messages.
                return _consumer?.WaitAsync(cancellationToken) ?? Task.CompletedTask;
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _disposed = true;
                CompleteUnderLock();
            }
        }

        private void CompleteUnderLock()
        {
            if (_closed) return;
            _closed = true;
            _channel.Writer.TryComplete();
        }

        private async Task ConsumeAsync()
        {
            while (await _channel.Reader.WaitToReadAsync().ConfigureAwait(false))
            {
                while (TryDequeue(out Pending pending))
                    await pending.DispatchAsync().ConfigureAwait(false);
            }
        }

        private bool TryDequeue(out Pending pending)
        {
            lock (_gate)
            {
                if (!_channel.Reader.TryRead(out pending)) return false;
                _queued[pending.Lane]--;
                return true;
            }
        }

        private abstract class Pending
        {
            protected Pending(int lane) => Lane = lane;
            public int Lane { get; }
            public abstract ValueTask DispatchAsync();
        }

        private sealed class Request<TMessage, TReply> : Pending
        {
            private readonly TMessage _message;
            private readonly Func<TMessage, CancellationToken, ValueTask<TReply>> _handle;
            private readonly CancellationToken _cancellationToken;
            private readonly TaskCompletionSource<TReply> _reply =
                new TaskCompletionSource<TReply>(TaskCreationOptions.RunContinuationsAsynchronously);
            private int _claimed;

            public Request(int lane, TMessage message, Func<TMessage, CancellationToken, ValueTask<TReply>> handle,
                CancellationToken cancellationToken) : base(lane)
            {
                _message = message;
                _handle = handle;
                _cancellationToken = cancellationToken;
            }

            public async Task<TReply> WaitForReplyAsync()
            {
                using CancellationTokenRegistration registration = _cancellationToken.UnsafeRegister(
                    static state => ((Request<TMessage, TReply>)state).CancelIfQueued(), this);
                return await _reply.Task.ConfigureAwait(false);
            }

            public override async ValueTask DispatchAsync()
            {
                // Once claimed, the handler controls cancellation of its work and reply.
                if (!TryClaim()) return;
                try
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    _reply.SetResult(await _handle(_message, _cancellationToken).ConfigureAwait(false));
                }
                catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
                {
                    _reply.SetCanceled(_cancellationToken);
                }
                catch (Exception error)
                {
                    _reply.SetException(error);
                }
            }

            private void CancelIfQueued()
            {
                if (TryClaim()) _reply.SetCanceled(_cancellationToken);
            }

            private bool TryClaim() => Interlocked.CompareExchange(ref _claimed, 1, 0) == 0;
        }
    }
}
