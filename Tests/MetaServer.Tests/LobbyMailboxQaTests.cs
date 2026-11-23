using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LiteNet.Security.Crypto;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Server.Apps.Meta.Auth;
using Server.Apps.Meta.Lobby.Http;
using Server.Apps.Meta.Lobby;
using Server.Features.Contracts.Lobby;
using Xunit;
using MetaOps = Server.Apps.Meta.Ops.Ops;
using Result = Server.Apps.Meta.Lobby.JoinTicketIssueUseCase.Result;

namespace Server.Apps.Meta.Tests
{
    public sealed class LobbyMailboxQaTests
    {
        private const string Build = "qa-build";
        private const string Account = "qa-local";
        private const string Full = "meta_lobby_instance_registration_mailbox_full_total";
        private const string Rejected = "meta_lobby_request_mailbox_rejected_total";
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task SharedFifoObservesRegistrationAndDrainBeforeJoinCreateAndList()
        {
            await using var f = new Fixture(8);
            await f.Box.StartAsync(default);
            f.Pause();
            var first = f.Reg("first");
            await f.Paused();
            var join = f.Issue();
            var drain = f.Reg("first", true);
            var noCapacity = f.Create();
            var second = f.Reg("second");
            var create = f.Create();
            var views = f.Box.ProjectRoomsAsync(default);
            Assert.False(views.IsCompleted);
            f.Release();
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await first.WaitAsync(Limit)).Status);
            Assert.Equal("first", Assert.IsType<Result.Accepted>(await join.WaitAsync(Limit)).InstanceId);
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await drain.WaitAsync(Limit)).Status);
            Assert.IsType<Result.NoCapacity>(await noCapacity.WaitAsync(Limit));
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await second.WaitAsync(Limit)).Status);
            Assert.Equal("second", Assert.IsType<Result.Accepted>(await create.WaitAsync(Limit)).InstanceId);
            Assert.Collection(await views.WaitAsync(Limit), a => Assert.True(a.Draining),
                b => Assert.Equal("second", b.InstanceId));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task OneSlotAndRejectionMetricsPerCategory(bool registrationFirst)
        {
            await using var f = new Fixture(1);
            await f.Box.StartAsync(default);
            f.Pause();
            var active = f.Reg("active");
            await f.Paused();
            if (registrationFirst)
            {
                var reg = f.Reg("pending");
                Assert.Equal(InstanceRegistrationStatus.Unavailable, (await f.Reg("rejected").WaitAsync(Limit)).Status);
                f.Metric(Full, 1);
                f.Metric(Rejected, 0);
                var view = f.Box.ProjectRoomsAsync(default);
                Assert.False(view.IsCompleted);
                f.Release();
                Assert.Equal(InstanceRegistrationStatus.Accepted, (await reg.WaitAsync(Limit)).Status);
                Assert.Equal(2, (await view.WaitAsync(Limit)).Count);
            }
            else
            {
                var view = f.Box.ProjectRoomsAsync(default);
                Assert.IsType<Result.NoCapacity>(await f.Issue().WaitAsync(Limit));
                Assert.IsType<Result.NoCapacity>(await f.Create().WaitAsync(Limit));
                Assert.Null(await f.Box.ProjectRoomsAsync(default).WaitAsync(Limit));
                f.Metric(Rejected, 3);
                f.Metric(Full, 0);
                var reg = f.Reg("pending");
                Assert.False(reg.IsCompleted);
                f.Release();
                Assert.Single(await view.WaitAsync(Limit));
                Assert.Equal(InstanceRegistrationStatus.Accepted, (await reg.WaitAsync(Limit)).Status);
            }
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await active.WaitAsync(Limit)).Status);
            Assert.Equal(2, f.Ops.LobbyInstanceRegisters);
            Assert.Equal(0, f.Ops.TicketsIssued);
            Assert.Equal(0, f.Ops.RoomsCreated);
        }

        [Fact]
        public async Task OnlyQueuedCancellationWins()
        {
            await using var f = new Fixture(2);
            await f.Box.StartAsync(default);
            using var activeToken = new CancellationTokenSource();
            using var queuedToken = new CancellationTokenSource();
            f.Pause();
            var active = f.Reg("active", token: activeToken.Token);
            await f.Paused();
            var skipRegistration = f.Reg("skip", token: queuedToken.Token);
            var skipCreate = f.Create(queuedToken.Token);
            queuedToken.Cancel();
            activeToken.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => skipRegistration.WaitAsync(Limit));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => skipCreate.WaitAsync(Limit));
            Assert.False(active.IsCompleted);
            f.Release();
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await active.WaitAsync(Limit)).Status);
            Assert.Equal("active", Assert.Single(await f.Box.ProjectRoomsAsync(default).WaitAsync(Limit)).InstanceId);
            Assert.Equal(0, f.CreatedIds);
            Assert.Equal(1, f.Ops.LobbyInstanceRegisters);

            using var ticketToken = new CancellationTokenSource();
            f.Pause();
            var ticket = f.Issue(ticketToken.Token);
            await f.Paused();
            ticketToken.Cancel();
            Assert.False(ticket.IsCompleted);
            f.Release();
            Assert.IsType<Result.Accepted>(await ticket.WaitAsync(Limit));
        }

        [Fact]
        public async Task ShutdownStillDrainsAfterStopWaitIsCancelledAndDisposeIsCalled()
        {
            await using var f = new Fixture(1);
            await f.Box.StartAsync(default);
            f.Pause();
            var active = f.Reg("active");
            await f.Paused();
            var reg = f.Reg("pending");
            var view = f.Box.ProjectRoomsAsync(default);
            await f.Box.StoppingAsync(default);
            using var stopToken = new CancellationTokenSource();
            var stopped = f.Box.StopAsync(stopToken.Token);
            Assert.False(stopped.IsCompleted);
            stopToken.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stopped.WaitAsync(Limit));
            Assert.Equal(InstanceRegistrationStatus.Unavailable, (await f.Reg("rejected").WaitAsync(Limit)).Status);
            Assert.IsType<Result.NoCapacity>(await f.Issue().WaitAsync(Limit));
            Assert.Null(await f.Box.ProjectRoomsAsync(default).WaitAsync(Limit));
            f.Metric(Full, 0);
            f.Metric(Rejected, 2);
            f.Box.Dispose();
            f.Box.Dispose();
            Assert.Throws<ObjectDisposedException>(() => { _ = f.Reg("late"); });
            Assert.Throws<ObjectDisposedException>(() => { _ = f.Issue(); });
            Assert.Throws<ObjectDisposedException>(() => { _ = f.Create(); });
            Assert.Throws<ObjectDisposedException>(() => { _ = f.Box.ProjectRoomsAsync(default); });
            Assert.Throws<ObjectDisposedException>(() => { _ = f.Box.StartAsync(default); });
            f.Release();
            await f.Box.StopAsync(default).WaitAsync(Limit);
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await active.WaitAsync(Limit)).Status);
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await reg.WaitAsync(Limit)).Status);
            Assert.Equal(2, (await view.WaitAsync(Limit)).Count);
        }

        [Fact]
        public async Task ProjectionDeepCopiesEachReportAndNestedReply()
        {
            await using var f = new Fixture(1);
            await f.Box.StartAsync(default);
            var report = Registration("active");
            var room = new RoomReport { RoomId = "room-1", Phase = 0, Players = 1, ExpectedPlayers = 4 };
            report.RoomCount = 1;
            report.Rooms = new List<RoomReport> { room };
            Assert.Equal(InstanceRegistrationStatus.Accepted, (await f.Box.RegisterAsync(report, default).WaitAsync(Limit)).Status);
            room.Players = 2;
            report.Rooms.Clear();
            var first = await f.Box.ProjectRoomsAsync(default).WaitAsync(Limit);
            var firstView = Assert.Single(first);
            var firstRoom = Assert.Single(firstView.Rooms);
            Assert.Equal(1, firstRoom.Players);
            firstRoom.RoomId = "mutated";
            firstView.Rooms.Clear();
            firstView.InstanceId = "mutated";
            first.Clear();
            var next = Assert.Single(await f.Box.ProjectRoomsAsync(default).WaitAsync(Limit));
            Assert.Equal("active", next.InstanceId);
            var nextRoom = Assert.Single(next.Rooms);
            Assert.Equal("room-1", nextRoom.RoomId);
            Assert.Equal(1, nextRoom.Players);
        }

        [Fact]
        public async Task RealHttpAuthenticatesBeforeReturning503FromActuallyFullMailbox()
        {
            await using var f = new Fixture(1);
            string instance = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            var tokens = new AccessTokenService(RandomNumberGenerator.GetBytes(32), "qa", "qa", 60, () => 10000);
            string player = tokens.Issue(Account, out _);
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddSingleton<ILobbyRequests>(f.Box);
            builder.Services.AddSingleton<IInstanceRegistration>(f.Box);
            builder.Services.AddSingleton(f.Ops);
            builder.Services.AddSingleton(tokens);
            builder.Services.Configure<MetaConfig>(cfg => cfg.LobbyInstanceKeyBase64 = instance);
            await using var app = builder.Build();
            app.Urls.Add("http://127.0.0.1:0");
            LobbyEndpoints.Map(app);
            await app.StartAsync();
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()), Timeout = Limit };
            await f.Box.StartAsync(default);
            f.Pause();
            var active = f.Reg("active");
            try
            {
                await f.Paused();
                var reg = f.Reg("pending");
                var view = f.Box.ProjectRoomsAsync(default);
                const string register = "/lobby/instances/register";
                const string join = "/lobby/join-ticket";
                const string create = "/lobby/create-room";
                const string all = "/lobby/rooms";
                const string publicRooms = "/lobby/rooms/public";
                var registration = Registration("rejected");
                await Check(register, player, registration, HttpStatusCode.Unauthorized, LobbyErrorCodes.InstanceUnauthorized);
                await Check(join, instance, Join(), HttpStatusCode.Unauthorized);
                await Check(create, null, CreateCommand(), HttpStatusCode.Unauthorized);
                await Check(all, player, null, HttpStatusCode.Unauthorized);
                await Check(publicRooms, instance, null, HttpStatusCode.Unauthorized);
                await Check(join, player, new StringContent("{", Encoding.UTF8, "application/json"),
                    HttpStatusCode.BadRequest, LobbyErrorCodes.InvalidRequest);
                f.Metric(Full, 0);
                f.Metric(Rejected, 0);
                await Check(register, instance, registration, HttpStatusCode.ServiceUnavailable, LobbyErrorCodes.NoCapacity);
                await Check(join, player, Join(), HttpStatusCode.ServiceUnavailable, LobbyErrorCodes.NoCapacity);
                await Check(create, player, CreateCommand(), HttpStatusCode.ServiceUnavailable, LobbyErrorCodes.NoCapacity);
                await Check(all, instance, null, HttpStatusCode.ServiceUnavailable, LobbyErrorCodes.NoCapacity);
                await Check(publicRooms, player, null, HttpStatusCode.ServiceUnavailable, LobbyErrorCodes.NoCapacity);
                f.Metric(Full, 1);
                f.Metric(Rejected, 4);
                f.Release();
                Assert.Equal(InstanceRegistrationStatus.Accepted, (await active.WaitAsync(Limit)).Status);
                Assert.Equal(InstanceRegistrationStatus.Accepted, (await reg.WaitAsync(Limit)).Status);
                Assert.Equal(2, (await view.WaitAsync(Limit)).Count);
                await Check(join, player, Join(), HttpStatusCode.OK);
                await Check(create, player, CreateCommand(), HttpStatusCode.OK);
                await Check(all, instance, null, HttpStatusCode.OK);
                await Check(publicRooms, player, null, HttpStatusCode.OK);
                Assert.Equal(1, f.Ops.TicketsIssued);
                Assert.Equal(1, f.Ops.RoomsCreated);
            }
            finally
            {
                f.Release();
                await app.StopAsync();
            }

            async Task Check(string path, string bearer, object body, HttpStatusCode status, string code = null)
            {
                using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, path);
                if (bearer != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
                if (body != null) request.Content = body as HttpContent ?? JsonContent.Create(body);
                using var reply = await http.SendAsync(request);
                Assert.Equal(status, reply.StatusCode);
                if (code != null) Assert.Contains(code, await reply.Content.ReadAsStringAsync());
            }
        }

        private static InstanceRegisterCommand Registration(string id, bool draining = false) => new InstanceRegisterCommand
        {
            InstanceId = id, BuildHash = Build, Address = "127.0.0.1:17777",
            MaxRooms = 8, MaxPlayers = 64, Draining = draining,
        };

        private static JoinTicketCommand Join() => new JoinTicketCommand { RequestId = "join-1", RoomId = "room-1", BuildHash = Build };
        private static CreateRoomCommand CreateCommand() => new CreateRoomCommand { RequestId = "create-1", BuildHash = Build };

        private sealed class Fixture : IAsyncDisposable
        {
            private readonly ManualResetEventSlim _release = new ManualResetEventSlim(true);
            private TaskCompletionSource<bool> _paused;
            private int _hold;
            private int _createdIds;
            public int CreatedIds => Volatile.Read(ref _createdIds);
            public LobbyMailbox Box { get; }
            public MetaOps Ops { get; } = new MetaOps(() => DateTime.UtcNow);

            public Fixture(int capacity)
            {
                var registry = new InstanceRegistry(8, 30000, Now);
                var signer = new LobbyTicketSigner("qa", RandomNumberGenerator.GetBytes(32), "qa");
                var ticket = new JoinTicketIssueUseCase(registry, signer, "room-1", 60000, Now);
                var create = new CreateRoomUseCase(ticket, registry, Now,
                    idSegment: () => Interlocked.Increment(ref _createdIds).ToString("D6"));
                Box = new LobbyMailbox(registry, ticket, create, Ops, capacity);
            }

            private long Now()
            {
                if (Interlocked.Exchange(ref _hold, 0) != 0)
                {
                    _paused.SetResult(true);
                    if (!_release.Wait(Limit)) throw new TimeoutException("The test did not release the consumer.");
                }
                return 10000;
            }

            public void Pause()
            {
                _release.Reset();
                _paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Volatile.Write(ref _hold, 1);
            }

            public Task Paused() => _paused.Task.WaitAsync(Limit);
            public void Release() => _release.Set();
            public void Metric(string key, int count) => Assert.Contains($"\n{key} {count}\n", Ops.FormatMetrics());
            public Task<InstanceRegistrationReply> Reg(string id, bool drain = false, CancellationToken token = default) =>
                Box.RegisterAsync(Registration(id, drain), token);
            public Task<Result> Issue(CancellationToken token = default) => Box.IssueAsync(Account, Join(), token);
            public Task<Result> Create(CancellationToken token = default) => Box.CreateAsync(Account, CreateCommand(), token);

            public async ValueTask DisposeAsync()
            {
                Release();
                await Box.StopAsync(default).WaitAsync(Limit);
                Box.Dispose();
                _release.Dispose();
            }
        }
    }
}
