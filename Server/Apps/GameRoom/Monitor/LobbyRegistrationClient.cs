using System;
using System.Net.Http;
using System.Collections.Generic;
using System.Threading;
using Server.Apps.GameRoom.Storage;
using Server.Apps.GameRoom.Rooms;
using Server.Features.Contracts.Lobby;

namespace Server.Apps.GameRoom.Monitor
{
    /// <summary>
    /// Lobby 实例注册客户端（《Meta 服务专项设计》§7"RoomServer 实例启动后向 Lobby 注册 （实例 ID、版本、房间容量、当前占用、健康状态），并周期性上报；心跳超时即从可分配集合移除"。）。
    /// </summary>
    public sealed class LobbyRegistrationClient : HttpSubmitWorker
    {
        /// <summary>注册参数（Program 从 RoomServerConfig + 环境/命令行密钥组装；密钥经装配注入）。</summary>
        public sealed class Settings
        {
            /// <summary>注册端点完整 URL（如 <c>https://meta.example.com/lobby/instances/register</c>）。</summary>
            public string Url;

            /// <summary>实例唯一标识（重启保持稳定——同一实例的心跳是更新，不是新登记）。</summary>
            public string InstanceId;

            /// <summary>**注册**实例密钥（Bearer 原文以其 Base64 串编码——与 Meta 的
            /// <c>LobbyInstanceKeyBase64</c> 同值；结算提交另有独立凭据，P1②）。</summary>
            public byte[] InstanceKey;

            /// <summary>客户端可达 host（端口用宿主实际 <c>BoundPort</c>——不信任配置端口值）。</summary>
            public string AdvertiseHost;

            /// <summary>心跳间隔（毫秒）。</summary>
            public int HeartbeatIntervalMs;

            /// <summary>单次请求超时（毫秒）。</summary>
            public int RequestTimeoutMs;
        }

        /// <summary>心跳载荷快照（由宿主事实构造——注册表只收事实，不收估算）。</summary>
        public struct Snapshot
        {
            public string BuildHash;
            public int MaxRooms;
            public int RoomCount;
            public int MaxPlayers;
            public int PlayerCount;
            public bool Draining;

            /// <summary>宿主实际监听端口（<c>BoundPort</c>；0 配置经内核分配后回读）。</summary>
            public int Port;

            /// <summary>房间明细（房间列表批；null/空 = 不上报明细——注册表按"未上报"兼容）。</summary>
            public GameRoomHost.RoomSummary[] Rooms;
        }

        private readonly Settings _settings;
        private readonly Func<Snapshot> _snapshot;
        private readonly Action<string> _log;
        private readonly IInstanceRegistration _registration;
        private readonly int _localRequestTimeoutMs;
        private long _sent;
        private long _failed;
        private long _lastHeartbeatTtlMs;
        private int _consecutiveFailures;
        private int _ttlWarned;

        public LobbyRegistrationClient(Settings settings, Func<Snapshot> snapshot, Action<string> log,
            HttpMessageHandler handler = null, IInstanceRegistration registration = null)
            : base("LobbyHeartbeat", registration == null
                ? CreateHttpClient((settings ?? throw new ArgumentNullException(nameof(settings))).Url,
                    "Lobby 注册 URL", settings.InstanceKey, settings.RequestTimeoutMs, handler)
                : null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (string.IsNullOrWhiteSpace(settings.InstanceId))
                throw new ArgumentException("实例标识不能为空", nameof(settings));
            if (string.IsNullOrWhiteSpace(settings.AdvertiseHost))
                throw new ArgumentException("对客户端通告的 host 不能为空", nameof(settings));
            if (settings.HeartbeatIntervalMs < 1000)
                throw new ArgumentException("心跳间隔不得低于 1000ms（过密无益，且放大故障域）", nameof(settings));

            _settings = settings;
            _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _registration = registration ?? new HttpInstanceRegistration(Http, settings.Url, settings.InstanceKey);
            if (registration != null)
                _localRequestTimeoutMs = settings.RequestTimeoutMs > 0
                    ? settings.RequestTimeoutMs : HttpWorkerSupport.DefaultRequestTimeoutMs;
        }

        /// <summary>已成功送达的心跳数（诊断/测试断言）。</summary>
        public long Sent
        {
            get { return Interlocked.Read(ref _sent); }
        }

        /// <summary>失败次数（诊断；持续增长说明 Lobby 不可达或密钥/配置不符）。</summary>
        public long Failed
        {
            get { return Interlocked.Read(ref _failed); }
        }

        /// <summary>最近一次注册响应回告的心跳时限（0 = 未成功过）。客户端间隔应显著小于它。</summary>
        public long LastHeartbeatTtlMs
        {
            get { return Interlocked.Read(ref _lastHeartbeatTtlMs); }
        }

        /// <summary>心跳循环（骨架：启动/停止/释放归 <see cref="HttpSubmitWorker"/>；此处只留策略——
        /// 定间隔心跳，启动即刻首发）。</summary>
        protected override void Loop()
        {
            while (!StopRequested)
            {
                TrySendOnce(out _);
                WaitStop(_settings.HeartbeatIntervalMs);
            }
        }

        /// <summary>
        /// 单次注册/心跳（周期循环与启动首发共用；测试直调可断言载荷与失败分类）。
        /// </summary>
        public bool TrySendOnce(out string error)
        {
            CancellationToken stopToken = StopToken;
            error = null;
            try
            {
                stopToken.ThrowIfCancellationRequested();
                Snapshot snapshot = _snapshot();
                var command = new InstanceRegisterCommand
                {
                    InstanceId = _settings.InstanceId,
                    BuildHash = snapshot.BuildHash,
                    Address = _settings.AdvertiseHost + ":" + snapshot.Port,
                    MaxRooms = snapshot.MaxRooms,
                    RoomCount = snapshot.RoomCount,
                    MaxPlayers = snapshot.MaxPlayers,
                    PlayerCount = snapshot.PlayerCount,
                    Draining = snapshot.Draining,
                    Rooms = ToRoomReports(snapshot.Rooms),
                };

                InstanceRegistrationReply reply = Register(command, stopToken);
                if (reply.Status != InstanceRegistrationStatus.Accepted)
                {
                    error = string.IsNullOrWhiteSpace(reply.Reason) ? reply.Status.ToString() : reply.Reason;
                    RecordFailure(error);
                    return false;
                }

                long ttl = reply.HeartbeatTtlMs;
                if (ttl > 0)
                {
                    Interlocked.Exchange(ref _lastHeartbeatTtlMs, ttl);
                    if (_settings.HeartbeatIntervalMs * 2L > ttl && Interlocked.Exchange(ref _ttlWarned, 1) == 0)
                    {
                        _log("[Lobby] 警告：心跳间隔 " + _settings.HeartbeatIntervalMs + "ms 相对存活时限 " + ttl
                            + "ms 过大——请调小心跳间隔或调大 Meta 的 LobbyHeartbeatTtlSeconds");
                    }
                }

                Interlocked.Increment(ref _sent);
                Interlocked.Exchange(ref _consecutiveFailures, 0);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                RecordFailure(error);
                return false;
            }
        }

        private InstanceRegistrationReply Register(InstanceRegisterCommand command, CancellationToken stopToken)
        {
            if (_localRequestTimeoutMs == 0)
                return _registration.RegisterAsync(command, stopToken).GetAwaiter().GetResult();

            // HttpClient owns the remote timeout. Bound the local request and wait with the same token.
            using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
            requestCancellation.CancelAfter(_localRequestTimeoutMs);
            CancellationToken requestToken = requestCancellation.Token;
            return _registration.RegisterAsync(command, requestToken).WaitAsync(requestToken).GetAwaiter().GetResult();
        }

        private void RecordFailure(string error)
        {
            Interlocked.Increment(ref _failed);
            int consecutive = Interlocked.Increment(ref _consecutiveFailures);
            if (HttpWorkerSupport.ShouldReportFailure(consecutive))   // 节流节奏单源（P2）
            {
                _log("[Lobby] 注册心跳失败（连续 " + consecutive + " 次）：" + error
                    + "（对局服务不受影响；恢复后自动继续）");
            }
        }

        protected override void OnStopTimeout()
        {
            _log("[Lobby] 停止超时：心跳线程未在 " + HttpWorkerSupport.StopJoinTimeoutMs
                + "ms 内退出（在途请求未返回）——暂不释放线程仍在使用的资源");
        }

        /// <summary>保留 null，表示未上报房间明细。</summary>
        private static List<RoomReport> ToRoomReports(GameRoomHost.RoomSummary[] rooms)
        {
            if (rooms == null) return null;
            var result = new List<RoomReport>(rooms.Length);
            for (int i = 0; i < rooms.Length; i++)
            {
                result.Add(new RoomReport
                {
                    RoomId = rooms[i].RoomId,
                    Phase = rooms[i].Phase,
                    Players = rooms[i].Players,
                    ExpectedPlayers = rooms[i].ExpectedPlayers,
                    MapId = rooms[i].MapId,
                });
            }
            return result;
        }

    }
}
