using LiteSim.Combat.Config;

using System;

using System.Collections.Generic;

using System.Diagnostics;

using System.Threading;

using Google.Protobuf;

using LiteNet;

using LiteProtocol.Diagnostics;

using LiteProtocol;

using LiteProtocol.Proto;

using LiteNet.Transport;

using LiteSim;

using LiteSim.Combat;

using LiteSim.Weapon;

using LiteSim.Map;

using Server.Features.Room.Hosting;

using Server.Features.Room.Kernel;

using Proto = LiteProtocol.Proto;





using LiteSim.Match;

using Server.Core.Clock;

using Server.Features.Hosting;

using Server.Features.Logging;

using Server.Apps.GameRoom;

using Server.Apps.GameRoom.Rooms.Admission;

using Server.Features.Diagnostics;

using Server.Apps.GameRoom.Monitor;

using Server.Apps.GameRoom.Storage;

using Server.Apps.GameRoom.Boot;

using Server.Features.Contracts.Persistence;



namespace Server.Apps.GameRoom.Rooms

{

    /// <summary>

    /// 服务器宿主（《状态同步实施方案》§4.5 RoomServer 结构图顶层组装 + 《商业级通用服务端框架总设计》§7/§8）。

    /// </summary>

    public sealed partial class GameRoomHost : IDisposable, IRoomWorkerHost, RoomOperatorService.IExecution

    {

        /// <summary>服务器版本锚点 = 源码内容哈希（Sim 或协议一改，握手即拒）。</summary>

        public const string ServerBuildHash = LiteProtocol.BuildHash.Value;



        /// <summary>Ops 周期行间隔**缺省值**（毫秒）——可配，见 <see cref="HostTuning.OpsIntervalMs"/>（P2 批二）。</summary>

        public const long OpsIntervalMs = HostTuning.DefaultOpsIntervalMs;



        /// <summary>入包长度上限**缺省值**（字节）：《服务端总设计》§5 P0-3——protobuf 解析**之前**的硬边界。

        /// 入站合法包 = 冗余输入（4 帧 × ~50B）或 Join/重连信令，远小于此；超限按恶意包丢弃计数。

        /// 可配，见 <see cref="HostTuning.MaxInboundPacketBytes"/>（P2 批二）。</summary>

        public const int MaxInboundPacketBytes = HostTuning.DefaultMaxInboundPacketBytes;



        /// <summary>

        /// Join 字段 UTF-8 字节上限（P0-3：所有字符串限制 UTF-8 字节数——防超长串打爆日志/内存）。

        /// </summary>

        public const int MaxRoomIdBytes = JoinAdmissionGate.MaxRoomIdBytes;

        public const int MaxTokenBytes = JoinAdmissionGate.MaxTokenBytes;

        public const int MaxBuildHashBytes = JoinAdmissionGate.MaxBuildHashBytes;



        private readonly IRoomTransport _transport;   // 窄端口（可替换性）

        private readonly SessionRegistry _sessions;

        private readonly ReconnectService _reconnects;



        /// <summary>宿主运行期调参（P2 批二）：Ops 间隔 / 入包上限 / 会话清理节拍与静默 / 重连票据 /

        /// 压实阈值。来源 = 配置的 <c>host_tuning</c> 分区（缺省 <see cref="HostTuning.Default"/>）。</summary>

        private readonly HostTuning _tuning;



        /// <summary>

        /// 分层限流：IP 维度（连接/入场）+ 账号维度（入场）+ Session 维度（包速率）。

        /// </summary>

        private readonly RateLimiter _rateLimit;



        // Ops 的构造移入构造体（批3）：容器装配口注入时采用注入实例，缺省才自建

        private readonly Ops _ops;

        private readonly Stopwatch _clock = Stopwatch.StartNew();



        /// <summary>

        /// Join 票据验证器（《服务端总设计》§P0-6；《框架先行》§5-4 必建接缝）。

        /// </summary>

        private readonly IJoinTicketValidator _tickets;



        /// <summary>本服受众标识（票据 audience 比对；空 = 不做受众校验）。由装配方传入——本层不依赖 Meta 配置。</summary>

        private readonly string _audience;



        /// <summary>

        /// 入站准入门（§P0-6 判定链：频率/字段边界/token/版本/票据/账号频率）。

        /// </summary>

        private readonly JoinAdmissionGate _admission;



        /// <summary>会话周期清理节拍**缺省值**（600 tick ≈ 10s @60Hz）——可配，见

        /// <see cref="HostTuning.SessionCleanupIntervalTicks"/>（P2 批二）。</summary>

        public const int SessionCleanupIntervalTicks = HostTuning.DefaultSessionCleanupIntervalTicks;

        private int _ticksSinceCleanup;



        // ---- 房间表（§6"一个 roomId 只能映射一个独立 RoomActor"）---- **为什么是表而不是字段**：Runtime / 快照管线 / 席位表若并列在宿主上， "每房间一份"在类型上无处表达；收成 RoomInstance 之后，多房间 = 这张表。

        private readonly RoomRegistry _registry;

        private readonly RoomControlRouter _controlRouter;



        /// <summary>

        /// 运维（GM）动作队列（《云端GM通道专项设计》§2）：生产端是 GM HTTP 线程（只入队）。

        /// </summary>

        private readonly RoomOperatorService _operators;

        private readonly RoomLifecycle _rooms;



        private readonly RoomOutputApplier _roomOutput;



        /// <summary>是否已进入排空（§12 第 1–2 步：不再接受新 Join／新房间）。</summary>

        /// <summary>排空截止时刻（单调毫秒；-1 = 未排空）。</summary>

        private long _drainDeadlineMs = -1;



        /// <summary>

        /// 结算 Outbox（§11.3"本地持久 Outbox"）。

        /// </summary>

        private readonly ISettlementOutbox _settlementOutbox;



        /// <summary>

        /// Worker Pool 生命周期接缝 + Worker 执行形态。

        /// </summary>

        private readonly RoomWorkerPool _workerPool;



        /// <summary>

        /// Worker 驱动体（P4 外提件，见 <see cref="RoomWorkerDriver"/>）：本类只保留**生产侧** （<see cref="ScheduleRoomPump"/>/<see cref="Su。）。

        /// </summary>

        private readonly RoomWorkerDriver _workerDriver;



        private long _workerFailures;

        private long _workerCommands;

        private long _workerPumps;



        /// <summary>

        /// 是否把入站命令先放入每房间 Mailbox。由执行 owner 消费；

        /// 默认关闭以保留嵌入式用例的直投语义，生产入口显式开启。

        /// </summary>

        private readonly bool _mailboxRouting;

        private readonly bool _drainMailboxesImmediately;



        /// <summary>

        /// Worker 执行形态（《商业级通用服务端框架总设计》§8.2）：房间命令与快照广播在 <c>hash(roomId) % workerCount</c> 归属的 Worker 线程上执行。

        /// </summary>

        private readonly bool _workerExecution;



        private long _mailboxRejectedFull;

        private long _mailboxClosed;

        private long _mailboxStale;



        /// <summary>

        /// Control lane 满载时暂存断线事实，待 owner 消费已有控制命令后再按 FIFO 入盒

        /// （判据切分批外提 <see cref="PendingDisconnectQueue"/>——语义与线程契约零变化，语义注释归该类）。

        /// </summary>

        private readonly PendingDisconnectQueue _pendingDisconnects;



        /// <summary>Join 入站族（票据拒绝计数随其持有；宿主公开读口转发）。</summary>

        private readonly InboundJoinHandlers _inboundJoin;



        /// <summary>入站分发与短处理器（Join/Reconnect 两族为其中协作者）。</summary>

        private readonly InboundHandlers _inbound;



        private readonly GameRoomConfig _serverConfig;



        /// <summary>房间诊断现场包（null = 关闭；配置 diagnostics 启用时装配）。</summary>

        private readonly RoomDiagnosticsService _diagnostics;



        internal RoomDiagnosticsService Diagnostics => _diagnostics;



        /// <summary>

        /// 玩法数值实例（技术债 #1：装配方显式传入——生产链 `HostAssembly`（必填）→ 本宿主 → 各房间 `RoomRuntime`。）。

        /// </summary>

        private readonly CombatConfig _combat;



        /// <summary>武器表实例（同链显式传入；缺省 = <see cref="WeaponCatalog.Default"/> 兜底）。</summary>

        private readonly WeaponCatalog _weapons;



        /// <summary>

        /// 判定地图注入（生产链 `HostAssembly.Inputs.Map` ← `ServerMapLoader` 装载产物）。

        /// </summary>

        private readonly MapData _map;



        /// <summary>

        /// 多图目录（多图批；生产链 `HostAssembly.Inputs.MapCatalog` ← Program 的 <see cref="ServerMapCatalog"/>，缺省 null = 单图形态）。

        /// </summary>

        private readonly Func<int, MapData> _mapCatalog;



        /// <summary>

        /// 判定面表字节**基摘要**（生产链 `HostAssembly.Inputs.GameplayDigestBase` ← `ServerTableLoad.Digest`； 缺省 0 = 无表身份形态。）。

        /// </summary>

        private readonly uint _gameplayDigestBase;



        /// <summary>房间容量上限（配置项；§429 范围校验在装载期完成）。</summary>

        public int MaxRooms

        {

            get { return _serverConfig?.MaxRooms ?? 1; }

        }



        /// <summary>

        /// 实际监听端口（<see cref="Start"/> 之后有效；未启动 -1）。

        /// </summary>

        public int BoundPort => _transport.BoundPort;

        /// <summary>命令输出复用缓冲（热路径零分配）。</summary>

        private readonly List<RoomOutput> _outputs = new List<RoomOutput>();



        private long _nowMs;

        private bool _disposed;



        public SessionRegistry Sessions => _sessions;



        /// <summary>首房间配置（兼容只读投影；多房间下"哪个房间"见 <see cref="Rooms"/> / <see cref="TryGetRoom"/>）。</summary>

        public RoomConfig Config { get; }



        /// <summary>首房间运行时（兼容投影；按房号取用 <see cref="TryGetRoom"/>）。

        /// 终态房间摘路由后，本投影为 null——

        /// 需要跨越终态的引用请提前持有或改用 <see cref="TryGetRoom"/>。</summary>

        internal RoomRuntime Room => _registry.First?.Runtime;



        /// <summary>首房间快照管线（兼容投影）。</summary>

        internal SnapshotPipeline Pipeline => _registry.First?.Pipeline;



        internal RoomWorkerPool WorkerPool => _workerPool;



        /// <summary>Worker Pool 是否已启动。</summary>

        public bool WorkerPoolStarted => _workerPool != null && _workerPool.IsStarted;



        /// <summary>Worker Pool 是否已停止接收并完成停止。</summary>

        public bool WorkerPoolStopped => _workerPool != null && _workerPool.IsStopped;



        /// <summary>Worker Pool 当前待执行工作项数。</summary>

        public int WorkerPoolPending => _workerPool?.PendingCount ?? 0;



        /// <summary>Worker 工作项异常数；异常由池内回调吸收，不杀死 Worker 线程。</summary>

        public long WorkerFailures => Interlocked.Read(ref _workerFailures);



        /// <summary>Worker 执行形态下已执行的房间命令数（Control + Input；观测用）。</summary>

        public long WorkerCommands => Interlocked.Read(ref _workerCommands);



        /// <summary>Worker 执行形态下已完成的房间驱动轮次（观测用）。</summary>

        public long WorkerPumps => Interlocked.Read(ref _workerPumps);



        // ---- IRoomWorkerHost（P4：向 RoomWorkerDriver 提供的**窄端口**）----

        // 显式实现：驱动体够用即可，不把"内部计数怎么加"这类细节摊到本类公共面上。



        RoomDiagnosticsService IRoomWorkerHost.Diagnostics => _diagnostics;



        Ops IRoomWorkerHost.Ops => _ops;



        string IRoomWorkerHost.BuildHash => ServerBuildHash;



        void IRoomWorkerHost.NoteWorkerCommand() => Interlocked.Increment(ref _workerCommands);



        void IRoomWorkerHost.NoteWorkerPump() => Interlocked.Increment(ref _workerPumps);



        void IRoomWorkerHost.NoteMailboxStale() => NoteMailboxStale();



        private void NoteMailboxStale() => Interlocked.Increment(ref _mailboxStale);



        /// <summary>是否启用了每房间 Mailbox 入站路由。</summary>

        public bool MailboxRoutingEnabled => _mailboxRouting;



        /// <summary>是否为 Worker 执行形态（房间命令与广播在归属 Worker 上执行）。</summary>

        public bool WorkerExecutionEnabled => _workerExecution;



        /// <summary>Mailbox 满载拒绝总数（各房间三 lane 合计）。</summary>

        public long MailboxRejectedFull => Interlocked.Read(ref _mailboxRejectedFull);



        /// <summary>Mailbox 已关闭后的入队拒绝总数。</summary>

        public long MailboxClosed => Interlocked.Read(ref _mailboxClosed);



        /// <summary>因连接会话已替换/失效而丢弃的迟到消息数。</summary>

        public long MailboxStale => Interlocked.Read(ref _mailboxStale);



        /// <summary>当前在册房间数（Ops/容量观测）。</summary>

        public int RoomCount

        {

            get { return _registry.Count; }

        }



        /// <summary>

        /// 房间明细快照（房间列表批——Lobby 心跳上报的"房间号/阶段/在座/期望"投影）。

        /// </summary>

        public RoomSummary[] RoomSummaries(bool includeHidden = false)

            => RoomSummaries(out _, out _, includeHidden);



        internal RoomSummary[] RoomSummaries(out int registeredRooms, out int occupiedSeats, bool includeHidden = false)

        {

            RoomInstance[] rooms = _registry.SnapshotArray();

            registeredRooms = rooms.Length;

            occupiedSeats = 0;



            var list = new RoomSummary[rooms.Length];

            int n = 0;

            for (int i = 0; i < rooms.Length; i++)

            {

                RoomInstance room = rooms[i];

                RoomObservation observation = room.Observation;

                if (observation.Closed) continue;

                occupiedSeats += observation.AllocatedSeats;

                if (!includeHidden && room.IsHidden) continue;

                list[n++] = new RoomSummary

                {

                    RoomId = room.RoomId,

                    Phase = (int)observation.Phase,

                    Players = observation.AllocatedSeats,

                    ExpectedPlayers = observation.ExpectedPlayers,

                    MapId = observation.MapId,

                };

            }

            if (n != list.Length) Array.Resize(ref list, n);

            return list;

        }



        /// <summary>房间明细投影单元（Lobby 房间列表——上报事实，随心跳）。</summary>

        public struct RoomSummary

        {

            public string RoomId;

            public int Phase;

            public int Players;

            public int ExpectedPlayers;

            public int MapId;

        }



        /// <summary>

        /// 当前已进房玩家席位占用数（Lobby 容量上报面——未进房的连接不计入"占用"）。

        /// </summary>

        public int OccupiedPlayerCount

        {

            get

            {

                RoomSummaries(out _, out int occupiedSeats);

                return occupiedSeats;

            }

        }



        /// <summary>当前房间号快照（诊断用；顺序 = 插入序）。</summary>

        public string[] RoomIds

        {

            get

            {

                RoomInstance[] rooms = _registry.SnapshotArray();

                var ids = new string[rooms.Length];

                for (int i = 0; i < rooms.Length; i++) ids[i] = rooms[i].RoomId;

                return ids;

            }

        }



        public Ops Ops => _ops;



        /// <summary>分层限流器（观测计数与测试断言入口）。</summary>

        public RateLimiter RateLimit => _rateLimit;



        /// <summary>入站准入门（观测/测试断言入口；批3 装配对账面：容器单例 ↔ 宿主持有同一实例）。</summary>

        public JoinAdmissionGate Admission => _admission;



        /// <summary>重连票据服务（观测/测试断言入口，同上）。</summary>

        public ReconnectService Reconnects => _reconnects;



        /// <summary>

        /// 建宿主。

        /// </summary>

        public GameRoomHost(IRoomTransport transport, GameRoomHostOptions options = null)
        {
            options ??= new GameRoomHostOptions();
            GameRoomConfig gameRoomConfig = options.GameRoomConfig;
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _serverConfig = gameRoomConfig;
            _diagnostics = gameRoomConfig?.Diagnostics?.Enabled == true
                ? new RoomDiagnosticsService(gameRoomConfig.Diagnostics, ServerBuildHash)
                : null;
            _registry = new RoomRegistry(gameRoomConfig?.MaxRooms ?? 1);
            _controlRouter = new RoomControlRouter(_registry, ScheduleRoomPump);
            _combat = options.CombatConfig ?? CombatConfig.Default;
            _weapons = options.Weapons ?? WeaponCatalog.Default;
            _map = options.Map;
            _mapCatalog = options.MapCatalog;
            _gameplayDigestBase = options.GameplayDigestBase;
            Config = options.Config ?? RoomConfig.Default();
            if (_map == null && Config.Map == null)
                throw new ArgumentException(
                    "地图必填（D22）：宿主 map 参数或 RoomConfig.Map 须注入其一——生产链经 ServerMapLoader 装载（无回退地图）",
                    nameof(options));
            _tickets = options.TicketValidator;
            _audience = ResolveAudience(options.Audience, gameRoomConfig);
            _settlementOutbox = options.SettlementOutbox;
            _tuning = ResolveTuning(gameRoomConfig);
            _ops = options.Ops ?? new Ops();
            _operators = new RoomOperatorService(_registry, _controlRouter, _ops, _tuning.GMQueueCapacity, this);
            _rateLimit = options.RateLimiter ?? CreateRateLimiter(gameRoomConfig);
            _admission = options.Admission ?? CreateAdmissionGate(_tickets, _rateLimit, transport, options.Audience, gameRoomConfig);
            _workerPool = options.WorkerPool ?? (_serverConfig != null
                ? new RoomWorkerPool(_serverConfig.WorkerCount, _serverConfig.MailboxCapacity, OnWorkerFailure)
                : null);
            _workerDriver = new RoomWorkerDriver(this);
            _pendingDisconnects = new PendingDisconnectQueue(
                (room, connectionId, session) => TrySubmitCommandTo(room, RoomCommand.Disconnect(connectionId), session));
            _mailboxRouting = options.MailboxRouting;
            _drainMailboxesImmediately = options.MailboxRouting && options.DrainMailboxesImmediately;

            if (options.WorkerExecution && !_mailboxRouting)
                throw new ArgumentException("Worker 执行形态要求 mailboxRouting: true（入站命令需经每房间 Mailbox）",
                    nameof(options));
            if (options.WorkerExecution && _workerPool == null)
                throw new ArgumentException("Worker 执行形态需要 Worker Pool（配置形态自动创建，或显式注入）",
                    nameof(options));
            if (options.WorkerExecution && _drainMailboxesImmediately)
                throw new ArgumentException("Worker 执行形态下立即排空语义不成立（执行 owner 是 Worker）——请传 drainMailboxesImmediately: false",
                    nameof(options));
            _workerExecution = options.WorkerExecution;
            _rooms = new RoomLifecycle(_registry, _serverConfig, _ops, _diagnostics, CreateRoom,
                PrepareTerminalOutput, roomId => _reconnects.RevokeRoom(roomId));

            RoomInstance first = null;
            if (options.Config != null) first = _rooms.AddRoom(options.Config);
            else if (_serverConfig == null) first = _rooms.AddRoom(RoomConfig.Default());

            _sessions = options.Sessions ?? CreateSessionRegistry(gameRoomConfig, first);
            _reconnects = options.Reconnects ?? CreateReconnectService(gameRoomConfig);

            _roomOutput = new RoomOutputApplier(_transport, _sessions, _reconnects, _rooms, _ops,

                _settlementOutbox, ApplyStaleWorkerJoin, NoteMailboxStale);



            // 入站处理面：私有适配器把宿主的房间/诊断/时钟面收窄为端口；处理器在 Start 前就位。

            var inboundHost = new InboundHostAdapter(this);

            _inboundJoin = new InboundJoinHandlers(inboundHost);

            _inbound = new InboundHandlers(inboundHost, _inboundJoin, new InboundReconnectHandlers(inboundHost));



            _transport.OnConnected += OnTransportConnected;

            _transport.OnData += _inbound.OnData;

            _transport.OnDisconnected += OnTransportDisconnected;

            try

            {

                _workerPool?.Start();

                _transport.Start(_serverConfig != null ? _serverConfig.Port : Config.Port);   // Start 必须显式调用——不调用则服务器不监听

            }

            catch

            {

                // Transport 启动失败时回收已启动的池，避免 composition root 在构造异常后遗留后台线程。

                // 保留原始启动异常；清理本身失败不得遮蔽它。

                try { _workerPool?.Stop(drain: true); } catch { }

                try { _transport.Dispose(); } catch { }

                try { (_settlementOutbox as IDisposable)?.Dispose(); } catch { }

                throw;

            }

        }



        // ---- 协作对象单源构造公式（批3，《服务端宿主装配收敛专项设计》§5）---- 宿主缺省通道（直接 new、可选口不传）与 HostAssembly 容器工厂共用同一组公式—— "工厂建的必须与宿主自建的等价"不靠注释约定，而是同一方法（修改指南 §1.2 单源红线）。



        private static HostTuning ResolveTuning(GameRoomConfig serverConfig) =>

            serverConfig?.HostTuning ?? HostTuning.Default;



        private static string ResolveAudience(string audience, GameRoomConfig serverConfig) =>

            audience ?? serverConfig?.Audience ?? string.Empty;



        /// <summary>

        /// 会话表容量按**全服潜在连接数**算（§9.2 会话容量上限）： 配了配置 → 房间上限 × 最大房间人数 ×4（按单房间算会让第二个房间的连接被会话上限拒掉）； 未配 → 首房间 ×4。

        /// </summary>

        private static int ComputeSessionCapacity(GameRoomConfig serverConfig, RoomInstance firstRoom)

        {

            return serverConfig != null

                ? 4 * serverConfig.MaxRooms * serverConfig.MaxExpectedPlayers

                : 4 * (firstRoom?.Config.ExpectedPlayers ?? 2);

        }



        /// <summary>缺省限流器：配置 <c>rate_limit</c> 分区，缺则 <see cref="RateLimitSettings.Default"/>。</summary>

        internal static RateLimiter CreateRateLimiter(GameRoomConfig serverConfig) =>

            new RateLimiter(serverConfig?.RateLimit ?? RateLimitSettings.Default);



        /// <summary>缺省会话表：容量 = <see cref="ComputeSessionCapacity"/>；断线保留/静默 TTL 走调参。</summary>

        internal static SessionRegistry CreateSessionRegistry(GameRoomConfig serverConfig, RoomInstance firstRoom)

        {

            HostTuning tuning = ResolveTuning(serverConfig);

            return new SessionRegistry(ComputeSessionCapacity(serverConfig, firstRoom),

                disconnectedTtlMs: tuning.ReconnectTicketTtlMs,

                unseatedIdleTtlMs: tuning.SessionUnseatedIdleTtlMs);

        }



        /// <summary>缺省重连票据服务：容量与 TTL 走调参（重连窗口与会话"断线保留"同源）。</summary>

        internal static ReconnectService CreateReconnectService(GameRoomConfig serverConfig)

        {

            HostTuning tuning = ResolveTuning(serverConfig);

            return new ReconnectService(tuning.ReconnectCapacity, ttlMs: tuning.ReconnectTicketTtlMs);

        }



        /// <summary>

        /// 缺省入站准入门。远端地址适配（<see cref="TransportRemoteAddress"/>）在本方法内建——

        /// 它是装配期适配件，不进容器、不落运行期状态。

        /// </summary>

        internal static JoinAdmissionGate CreateAdmissionGate(IJoinTicketValidator tickets,

            RateLimiter rateLimit, IRoomTransport transport, string audience, GameRoomConfig serverConfig)

        {

            return new JoinAdmissionGate(tickets, rateLimit, new TransportRemoteAddress(transport),

                ServerBuildHash, ResolveAudience(audience, serverConfig));

        }



        public void Dispose()

        {

            if (_disposed) return;

            _operators.DiscardPending();

            _disposed = true;



            if (_workerExecution)

            {

                // Keep workers running until their accepted work and terminal outputs are drained.

                try

                {

                    DrainWorkersOnDispose();

                }

                finally

                {

                    try

                    {

                        _transport.Dispose();

                    }

                    finally

                    {

                        (_settlementOutbox as IDisposable)?.Dispose();   // 宿主接管（同 transport 所有权约定）

                        _diagnostics?.Dispose();

                    }

                }

                return;

            }



            // Mailbox 路由阶段先停止接收并由 Host owner 排空，再按 Worker → Transport → Outbox

            // 逆序释放；这样 drain=false 的测试/嵌入式形态也不会在 Transport 已释放后残留出站。

            if (_mailboxRouting)

                CompleteAndDrainAllRooms();

            try

            {

                _workerPool?.Stop(drain: true);

            }

            finally

            {

                try

                {

                    _transport.Dispose();

                }

                finally

                {

                    (_settlementOutbox as IDisposable)?.Dispose();   // 宿主接管（同 transport 所有权约定）

                    _diagnostics?.Dispose();   // 诊断后台写线程最后收口（排干 mismatch 即时快照队列）

                }

            }

        }



        /// <summary>Complete 所有房间 Mailbox 并由宿主排空（含 Outbound 回传应用）。</summary>

        private void CompleteAndDrainAllRooms()

        {

            for (int i = 0; i < _registry.Count; i++) _registry.Order[i].Mailbox.Complete();

            for (int i = 0; i < _registry.Count; i++) DrainActorMailbox(_registry.Order[i]);

        }



        private void DrainWorkersOnDispose()

        {

            RoomInstance[] rooms = _registry.SnapshotArray();

            var timer = Stopwatch.StartNew();

            var budget = TimeSpan.FromMilliseconds(Math.Max(Features.Hosting.Pump.DefaultStopTimeoutMs,

                _tuning.DrainWatchdogExtraMs));

            bool drainFailed = false;

            try

            {

                foreach (RoomInstance room in rooms)

                {

                    while (!_workerPool.IsStopped && !room.Observation.Closed)

                    {

                        DrainRoomOutbound(room);

                        if (!room.HasPendingWork && room.PendingControlOutputs == null && room.Mailbox.ControlCount == 0

                            && room.Mailbox.InputCount == 0)

                        {

                            // Dispose can follow the watchdog rather than a completed drain.

                            var shutdown = RoomControlEnvelope.FromCommand(room.RoomId, -1, -1, 0,

                                CurrentMs, RoomCommand.Shutdown(ShutdownReason.Operator));

                            if (TryPostRoomControl(room.Address, shutdown)) break;

                        }

                        else if (!room.HasPendingWork) ScheduleRoomPump(room);

                        WaitForRoomDrain(room, timer, budget);

                    }

                    while (!_workerPool.IsStopped && (room.HasPendingWork || room.PendingControlOutputs != null

                        || room.Mailbox.ControlCount != 0 || room.Mailbox.InputCount != 0))

                    {

                        DrainRoomOutbound(room);

                        if (!room.HasPendingWork) ScheduleRoomPump(room);

                        WaitForRoomDrain(room, timer, budget);

                    }

                    DrainRoomOutbound(room);

                    if (!_rooms.TryDestroyTerminalRoom(room) && _registry.IsRegistered(room))

                    {

                        if (!_workerPool.IsStopped)

                            throw new InvalidOperationException($"房间归属 Worker 未完成终态交接：room={room.RoomId}");

                        HostLog.Error("Drain", $"Worker 池已停止，房间无法排空：room={room.RoomId}");

                    }

                }

                _transport.TickOutgoing();

            }

            catch

            {

                drainFailed = true;

                throw;

            }

            finally

            {

                TimeSpan remaining = budget - timer.Elapsed;

                try

                {

                    _workerPool.Stop(drain: true, timeout: remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);

                }

                catch (TimeoutException ex) when (drainFailed)

                {

                    HostLog.Error("Drain", ex.Message);

                }

            }

        }



        private static void WaitForRoomDrain(RoomInstance room, Stopwatch timer, TimeSpan budget)

        {

            if (timer.Elapsed >= budget)

                throw new TimeoutException($"等待房间归属 Worker 排空超时：room={room.RoomId}");

            Thread.Sleep(1);

        }



        private void OnWorkerFailure(Exception ex)

        {

            Interlocked.Increment(ref _workerFailures);

            HostLog.Error("Worker", "工作项异常已隔离：" + ex.GetType().Name);

        }



        private long NowMs() => _clock.ElapsedMilliseconds;



        /// <summary>进入一包处理：刷新宿主单调时钟并返回本跳毫秒（入站分发首步）。</summary>

        private long BeginInbound()

        {

            _nowMs = NowMs();

            return _nowMs;

        }



        private void OnTransportConnected(int connectionId)

        {

            _nowMs = NowMs();



            // 分层限流·IP 维度·连接：kcp2k 握手后才会触发本回调，

            // 远端地址此时已可达（KcpServer 先登记连接再回调）。地址探测不到 → 放行（限不了看不见的地址）。

            if (!_rateLimit.TryAcquireIpConnect(_transport.GetRemoteAddress(connectionId), _nowMs))

            {

                _transport.Disconnect(connectionId);

                return;

            }



            if (!_sessions.TryAddNew(connectionId, _nowMs, out _))

            {

                // 会话容量上限（§9.2）：超限不登记并断开——未认证连接不能把记账表撑成无界内存

                _ops.NoteSessionRejected();

                _transport.Disconnect(connectionId);

            }

        }



        private void OnTransportDisconnected(int connectionId)

        {

            _nowMs = NowMs();

            string roomId = null;

            Session disconnectedSession = null;

            if (_sessions.TryGet(connectionId, out Session session))

            {

                session.Disconnected = true;   // 掉线不停帧（§4.5-2）：标记 + 席位保留（重连窗口内可重绑）

                roomId = session.RoomId;

                disconnectedSession = session;

            }

            // 按会话所在房间通报（§6 路由）；未进房的连接没有房间，通报无对象——幂等忽略。

            RoomInstance room = GetRoomInstance(roomId);

            if (room == null) return;

            RoomCommand command = RoomCommand.Disconnect(connectionId);

            if (!TrySubmitCommandTo(room, command, disconnectedSession) && _mailboxRouting)

            {

                // 断线是控制面事实：若同一连接已有排队 Join/Rebind，先清理其迟到命令，

                // 再重试入盒，避免直接旁路打破 Control FIFO。

                _controlRouter.DiscardForConnection(room.Address, connectionId);

                if (!TrySubmitCommandTo(room, command, disconnectedSession))

                    _pendingDisconnects.Enqueue(room, disconnectedSession);

            }

        }



        /// <summary>某拒绝分类的累计次数（Ops 观测；计数在 Join 入站族）。</summary>

        public int TicketRejections(JoinTicketRejection reason) => _inboundJoin.TicketRejections(reason);



        /// <summary>

        /// 进房拒绝的**诊断单一落点**（《框架先行》§8「可诊断」）：结构化记录（stage/code/关联键）→ 计数与日志。

        /// </summary>

        private void RejectJoin(Session session, in Proto.JoinRequest join, string stage, string code, string reason)

        {

            DiagTrace.Emit(stage, code, DiagTrace.JoinKey(join.RoomId, session.PlayerId, join.BuildHash), reason);

            Reject(session, reason);

        }



        private void Reject(Session session, string reason)

        {

            _ops.NoteReject();

            HostLog.Warn("Reject", $"conn {session.ConnectionId}: {reason}");   // 只打原因，不回显 token/payload（P0-3）

        }



        /// <summary>

        /// 把命令提交到指定房间。Mailbox 路由阶段仍由当前 Host owner 消费；

        /// <paramref name="joinContext"/> 不跨队列保存，Join 输出应用时按连接代次重新解析。

        /// </summary>

        private bool TrySubmitCommandTo(RoomInstance room, in RoomCommand cmd, Session joinContext = null)

        {

            if (room == null) return false;



            if (_mailboxRouting)

            {

                int connectionId = cmd.ConnectionId;

                int playerId = cmd.PlayerId;

                long epoch = 0;

                if (joinContext != null)

                {

                    if (cmd.Kind == RoomCommandKind.Rebind)

                        connectionId = cmd.NewConnectionId;

                    else

                        connectionId = joinContext.ConnectionId;

                    if (cmd.Kind != RoomCommandKind.Rebind && cmd.Kind != RoomCommandKind.RestoreAck)

                        playerId = joinContext.PlayerId;

                    epoch = joinContext.Epoch;

                }

                else if (connectionId != RoomOutboundEnvelope.NoConnectionId && _sessions.TryGet(connectionId, out Session current))

                {

                    epoch = current.Epoch;

                    if (playerId < 0) playerId = current.PlayerId;

                }



                ActorMailboxEnqueueResult result;

                if (cmd.Kind == RoomCommandKind.ClientInput)

                {

                    RoomInputEnvelope envelope = RoomInputEnvelope.FromCommand(

                        room.RoomId, connectionId, playerId, epoch, _nowMs, cmd);

                    result = room.Mailbox.EnqueueInput(envelope);

                }

                else

                {

                    RoomControlEnvelope envelope = RoomControlEnvelope.FromCommand(

                        room.RoomId, connectionId, playerId, epoch, _nowMs, cmd);

                    result = _controlRouter.Post(room.Address, envelope);

                }



                if (result != ActorMailboxEnqueueResult.Accepted)

                {

                    CountMailboxAdmissionFailure(result);

                    return false;

                }



                if (_workerExecution)

                {

                    if (cmd.Kind == RoomCommandKind.ClientInput) ScheduleRoomPump(room);

                }

                else if (_drainMailboxesImmediately)

                    DrainActorMailbox(room);

                return true;

            }



            ExecuteCommandTo(room, cmd, joinContext);

            return true;

        }



        /// <summary>控制命令的提交入口；路由失败由对应 admission 处理。</summary>

        private void SubmitCommandTo(RoomInstance room, in RoomCommand cmd, Session joinContext = null)

        {

            if (TrySubmitCommandTo(room, cmd, joinContext)) return;

            if (!_mailboxRouting || cmd.Kind == RoomCommandKind.ClientInput) return;



            if (_workerExecution)

            {

                // **Worker 形态禁止宿主线程旁路直驱 Runtime**：执行 owner 是 Worker，宿主直接调用 Runtime.Execute 会与 Worker 的 tick 并发改席位/状态机/输出缓冲（内核单线程、无锁）。

                HostLog.Error("Worker",

                    $"控制命令未入盒（worker 形态不旁路直驱）：kind={cmd.Kind} room={room?.RoomId}");

                return;

            }



            // 宿主 owner 形态：当前执行者就是宿主（单线程），显式旁路兜底——控制命令不能静默丢失。

            ExecuteCommandTo(room, cmd, joinContext);

        }



        private void ExecuteCommandTo(RoomInstance room, in RoomCommand cmd, Session joinContext = null)

        {

            if (room == null) return;

            _outputs.Clear();

            room.Runtime.Execute(cmd, _outputs);

            for (int i = 0; i < _outputs.Count; i++)

                _roomOutput.ApplyOutput(room, _outputs[i], joinContext);

            _outputs.Clear();

            if (cmd.Kind != RoomCommandKind.Tick && cmd.Kind != RoomCommandKind.ClientInput)

                room.PublishObservation();

        }



        /// <summary>

        /// Host owner 对单房间 Mailbox 的消费顺序：Control → Input → Outbound。

        /// </summary>

        private void DrainActorMailbox(RoomInstance room)

        {

            if (room == null) return;

            ActorMailboxMessage<RoomInputEnvelope, RoomControlEnvelope, RoomOutboundEnvelope> message;

            while (room.Mailbox.TryDequeue(out message))

            {

                switch (message.Lane)

                {

                    case ActorMailboxLane.Control:

                        DrainControlEnvelope(room, message.Control);

                        break;

                    case ActorMailboxLane.Input:

                        DrainInputEnvelope(room, message.Input);

                        break;

                    case ActorMailboxLane.Outbound:

                        _roomOutput.ApplyOutbound(room, message.Outbound);

                        break;

                }

            }

        }



        /// <summary>只排空 Control lane，用于在重试暂存的断线事实前保留跨 lane 优先级。</summary>

        private void DrainRoomControlMailbox(RoomInstance room)

        {

            if (room == null) return;

            while (room.Mailbox.TryDequeueControl(out RoomControlEnvelope envelope))

                DrainControlEnvelope(room, envelope);

        }



        /// <summary>Apply worker output without consuming the room's Control or Input lanes.</summary>

        private void DrainRoomOutbound(RoomInstance room)

        {

            if (room == null) return;

            // Observe the batch before draining: once published, no newer output can enter the lane.

            RoomControlOutputBatch batch = room.PendingControlOutputs;

            while (room.Mailbox.TryDequeueOutbound(out RoomOutboundEnvelope envelope))

                _roomOutput.ApplyOutbound(room, envelope);

            if (batch == null) return;



            while (batch.TryTakeNext(out RoomOutboundEnvelope controlOutput))

                _roomOutput.ApplyOutbound(room, controlOutput);

            room.CompleteControlOutputs(batch);



            if (room.Mailbox.ControlCount != 0 || room.Mailbox.InputCount != 0)

                ScheduleRoomPump(room);

        }



        private void DrainControlEnvelope(RoomInstance room, RoomControlEnvelope envelope)

        {

            if (!IsCurrentEnvelope(envelope.RoomId, envelope.ConnectionId,

                envelope.PlayerId, envelope.SessionEpoch, envelope.Command.Kind))

            {

                if (envelope.Command.Kind == RoomCommandKind.AuthenticatedJoin

                    && _sessions.TryGet(envelope.ConnectionId, out Session staleJoin)

                    && staleJoin.Epoch == envelope.SessionEpoch)

                {

                    staleJoin.JoinPending = false;

                    staleJoin.Principal = null;

                    staleJoin.BuildHash = null;

                }

                _rooms.RemoveEmptyRoom(room);

                Interlocked.Increment(ref _mailboxStale);

                return;

            }



            Session context = ResolveEnvelopeSession(envelope.ConnectionId, envelope.SessionEpoch);

            ExecuteCommandTo(room, envelope.Command, context);

        }



        private void DrainInputEnvelope(RoomInstance room, RoomInputEnvelope envelope)

        {

            if (!IsCurrentEnvelope(envelope.RoomId, envelope.ConnectionId,

                envelope.PlayerId, envelope.SessionEpoch, envelope.Command.Kind))

            {

                Interlocked.Increment(ref _mailboxStale);

                return;

            }

            if (!_sessions.TryGet(envelope.ConnectionId, out Session session)

                || session.PlayerId != envelope.PlayerId

                || session.Disconnected)

            {

                Interlocked.Increment(ref _mailboxStale);

                return;

            }



            long acceptedBefore = room.Runtime.Gate.AcceptedCount;

            ExecuteCommandTo(room, envelope.Command);

            _ops.CountAck(session.TryAcceptAck(envelope.Command.Input.AckSnapshot));

            if (room.Runtime.Gate.AcceptedCount > acceptedBefore)

                _ops.CountAcceptedInput();

        }



        private bool IsCurrentEnvelope(string roomId, int connectionId, int playerId,

            long epoch, RoomCommandKind kind)

        {

            // 连接号是传输层原值（kcp2k 随机 int，可为负）——"无连接"用相等比较判定，不用符号。

            if (connectionId == RoomOutboundEnvelope.NoConnectionId || epoch == 0) return true;

            if (!_sessions.TryGet(connectionId, out Session current) || current.Epoch != epoch)

                return false;

            switch (kind)

            {

                case RoomCommandKind.AuthenticatedJoin:

                    return current.RoomId == null && current.JoinPending && !current.Disconnected;

                case RoomCommandKind.Disconnect:

                    // Disconnect is deliberately marked on Session before it enters the

                    // mailbox; the disconnected bit is the fact being delivered here.

                    return string.Equals(roomId, current.RoomId, StringComparison.Ordinal);

                case RoomCommandKind.Rebind:

                    return !current.Disconnected

                        && (current.RoomId == null

                            || string.Equals(roomId, current.RoomId, StringComparison.Ordinal))

                        && (current.PlayerId < 0 || current.PlayerId == playerId);

                case RoomCommandKind.RestoreAck:

                    return !current.Disconnected

                        && current.PlayerId == playerId

                        && string.Equals(roomId, current.RoomId, StringComparison.Ordinal);

                default:

                    return !current.Disconnected

                        && string.Equals(roomId, current.RoomId, StringComparison.Ordinal);

            }

        }



        private Session ResolveEnvelopeSession(int connectionId, long epoch)

        {

            if (connectionId == RoomOutboundEnvelope.NoConnectionId

                || !_sessions.TryGet(connectionId, out Session session)) return null;

            return epoch == 0 || session.Epoch == epoch ? session : null;

        }



        // ================== Worker 执行形态（§8.2）：房间命令与广播在归属 Worker 上执行 ==================



        /// <summary>

        /// 唤醒房间归属 Worker（合并登记：每房间至多一个在途驱动工作项）。

        /// </summary>

        private void ScheduleRoomPump(RoomInstance room)

        {

            if (room == null || _workerPool == null || room.DriveAction == null) return;

            if (room.PendingControlOutputs != null) return;

            if (!room.TrySchedulePump()) return;               // 已有在途驱动

            if (_workerPool.TryEnqueue(room.RoomId, room.DriveAction)) return;

            room.ClearPumpScheduled();                         // 池已停/队列满：留给下一次命令再唤醒

            Interlocked.Increment(ref _workerFailures);

        }



        /// <summary>

        /// Worker 执行形态的 Tick 投递（合并节流：至多一条在途）。

        /// 不节流会让 Worker 落后时 Tick 堆积——后续输入会因"服务器已推进帧"被判过期而整批丢弃。

        /// </summary>

        private void SubmitWorkerTick(RoomInstance room)

        {

            if (!room.TryQueueTick())

            {

                _ops.NoteTickCoalesced();

                return;

            }

            if (!TryPostRoomControl(room.Address, RoomControlEnvelope.Tick(room.RoomId, _nowMs, DrainDeadlineMs)))

                room.ClearPendingTick();

        }



        private bool TryPostRoomControl(RoomAddress address, in RoomControlEnvelope envelope)

        {

            ActorMailboxEnqueueResult result = _controlRouter.Post(address, envelope);

            if (result != ActorMailboxEnqueueResult.Accepted)

            {

                CountMailboxAdmissionFailure(result);

                return false;

            }

            return true;

        }



        /// <summary>

        /// 迟到 Join 的回传落定：座位在 Runtime 已占，但发起连接已不在（断线/被替换）。

        /// </summary>

        private void ApplyStaleWorkerJoin(RoomInstance room, int originConnectionId, Session origin)

        {

            Interlocked.Increment(ref _mailboxStale);

            if (room == null) return;

            room.MarkStaleJoinRollback();

            if (originConnectionId != RoomOutboundEnvelope.NoOrigin

                && !TrySubmitCommandTo(room, RoomCommand.Disconnect(originConnectionId), origin) && origin != null)

                _pendingDisconnects.Enqueue(room, origin);

        }



        /// <summary>是否存在尚未由 Runtime 消费的 Join（保守判据：回滚动态预留的安全前提）。</summary>

        private bool AnyJoinPending()

        {

            foreach (Session s in _sessions.All())

                if (s.JoinPending) return true;

            return false;

        }



        /// <summary>

        /// 回收迟到 Join 留下的动态预留：房间仍是"动态 + 未开局 + 宿主席位全空 + 无待消费命令" 且全服没有待验收 Join 时移除（与 RemoveEmptyRoom 同语义。）。

        /// </summary>

        private bool TryRollbackStaleReservation(RoomInstance room)

        {

            if (room == null || !room.StaleJoinRollbackPending) return false;

            if (!room.IsDynamic || room.HasPendingWork || room.Observation.Started

                || room.Mailbox.ControlCount != 0 || room.Mailbox.InputCount != 0

                || AnyJoinPending())

                return false;

            for (int i = 0; i < room.Seats.Length; i++)

                if (room.Seats[i] != null) return false;

            if (!_registry.IsRegistered(room)) return false;



            if (!_rooms.RemoveEmptyRoom(room)) return false;

            room.ClearStaleJoinRollback();

            return true;

        }



        /// <summary>

        /// 单循环一帧（MVP 形态，§10.2）：tick 顺序 Incoming → 权威步（命令）→ 快照广播 → Outgoing。

        /// 帧节拍由外部循环控制（<see cref="ServerLoop"/> 绝对锚定 60Hz）。

        /// </summary>

        public void Pump()

        {

            if (_disposed) return;

            _nowMs = NowMs();

            _transport.TickIncoming();

            if (_mailboxRouting)

                _pendingDisconnects.Flush();

            _operators.Flush();



            // 逐房间推进（§8.2"一个 Worker 顺序驱动多个 RoomActor"）。

            for (int i = 0; i < _registry.Count; i++)

            {

                RoomInstance room = _registry.Order[i];



                // 排空超时兜底（§12 第 3 步"超时则归档 Aborted 原因并安全关闭"）： 排空期间若某房间未在时限内自然收敛，此处强制关闭，避免永久停在排空态。

                if (_workerExecution)

                {

                    DrainRoomOutbound(room);

                    if (!_registry.IsRegistered(room))

                    {

                        i--;

                        continue;

                    }



                    if (TryRollbackStaleReservation(room)) { i--; continue; }   // 迟到 Join 的动态预留回收



                    // Worker 执行形态：Tick 命令入 Control lane（合并节流：至多一条在途）， Worker 执行后自行广播。

                    if (!room.Observation.Closed)

                        SubmitWorkerTick(room);

                    if (!room.HasPendingWork && (room.Mailbox.ControlCount != 0 || room.Mailbox.InputCount != 0))

                        ScheduleRoomPump(room);



                    if (_rooms.TryDestroyTerminalRoom(room)) i--;

                    continue;

                }



                // Deferred Mailbox mode must consume the transport batch before the owner-generated Tick. Otherwise Tick advances the authoritative frame firs。

                if (_mailboxRouting && !_drainMailboxesImmediately)

                {

                    // 先清空已经在 Control lane 中的消息，再重试暂存的断线事实，

                    // 最后才消费 Input/Outbound；这样重试命令不会越过同批输入。

                    DrainRoomControlMailbox(room);

                    _pendingDisconnects.Flush(room);

                    DrainActorMailbox(room);

                }



                // A stale dynamic Join can release this room reservation while the mailbox is being drained. Adjust the index so the next room is still visite。

                if (!_registry.IsRegistered(room))

                {

                    i--;

                    continue;

                }



                long deadline = DrainDeadlineMs;

                if (deadline >= 0 && _nowMs >= deadline && !room.Runtime.Closed)

                {

                    _ops.NoteRoomDrainTimedOut();

                    ExecuteCommandTo(room, RoomCommand.Shutdown(ShutdownReason.DrainTimeout));

                }

                else

                    SubmitCommandTo(room, RoomCommand.Tick(_nowMs));

                if (_mailboxRouting && !_drainMailboxesImmediately)

                    DrainActorMailbox(room);

                if (room.Runtime.Started
                    && room.Pipeline.BroadcastIfDue(room.Runtime.AuthSim.Frame, room.Runtime.AuthSim,
                        room.Runtime.Gate, room.Runtime.EntityIdOf, room.SeatBroadcastable))
                {
                    room.Events.Publish(room.Runtime.AuthSim.Frame, room.SeatBroadcastable);
                }



                // 终态房间销毁（§42："drain 与房间销毁后清理归 R2"）：本房间当轮输出已在上方应用

                // （结算入盒等），此处先移除再调整下标，下一轮不再遍历本房间。

                room.PublishObservation();

                if (_rooms.TryDestroyTerminalRoom(room)) i--;

            }

            if (++_ticksSinceCleanup >= _tuning.SessionCleanupIntervalTicks)

            {

                _ticksSinceCleanup = 0;

                _ops.NoteSessionsCleaned(_sessions.Cleanup(_nowMs));   // §9.2 周期清理（容量+时效）

                _reconnects.PurgeExpired();

                _rateLimit.PurgeIdle(_nowMs);                        // §343 限流桶同节奏周期清理

            }

            _transport.TickOutgoing();

            MaybePrintOps();

        }



        /// <summary>

        /// 开始排空／优雅关闭（《商业级通用服务端框架总设计》§12"优雅关闭"第 2–5 步的宿主侧）。

        /// </summary>

        public void BeginDrain(long deadlineMs)

        {

            if (deadlineMs < 0) throw new ArgumentOutOfRangeException(nameof(deadlineMs));

            _operators.StopAccepting();

            long previous;

            do

            {

                previous = DrainDeadlineMs;

                if (previous >= 0 && deadlineMs >= previous) return;

            } while (Interlocked.CompareExchange(ref _drainDeadlineMs, deadlineMs, previous) != previous);

            HostLog.Info("Drain", $"开始排空：在册 {_registry.Count} 房，截止 +{deadlineMs}ms（单调时钟）");

        }



        /// <summary>是否已进入排空（§12 第 1–2 步：不再接受新 Join／新房间）。</summary>

        public bool Draining

        {

            get { return DrainDeadlineMs >= 0; }

        }



        /// <summary>当前在盒待提交的结算条数（未装配 Outbox 时为 0；退出日志/排空收口用）。</summary>

        public int SettlementOutboxPending

        {

            get { return _settlementOutbox?.Count ?? 0; }

        }



        /// <summary>

        /// §12 第 4 步"刷新 Outbox 到持久介质"——排空完成（<see cref="DrainComplete"/>）后的收口动作： 逐条 write-through 形态下条目在 Enqueue 时已落盘。

        /// </summary>

        public void FlushSettlementOutbox()

        {

            _settlementOutbox?.Flush();

        }



        public GMReject? GMSubmit(in GMAction action) => _operators.Submit(action);

        public int GMPendingActions => _operators.Pending;



        bool RoomOperatorService.IExecution.IsDisposed => _disposed;

        long RoomOperatorService.IExecution.NowMs => _nowMs;

        bool RoomOperatorService.IExecution.TryPost(RoomAddress address, in RoomControlEnvelope envelope)

            => TryPostRoomControl(address, envelope);

        void RoomOperatorService.IExecution.Submit(RoomInstance room, in RoomCommand command)

            => SubmitCommandTo(room, command);

        void RoomOperatorService.IExecution.Disconnect(int connectionId) => _transport.Disconnect(connectionId);

        int RoomOperatorService.IExecution.FlushSettlement()

        {

            FlushSettlementOutbox();

            return SettlementOutboxPending;

        }



        /// <summary>

        /// 宿主单调时钟当前毫秒——与 <see cref="Pump"/> 的 <c>_nowMs</c>、<see cref="BeginDrain"/>

        /// 的截止时刻**同一时钟源**。调用方据此刻画排空期限（<c>CurrentMs + 配置时限</c>）。

        /// </summary>

        public long CurrentMs

        {

            get { return NowMs(); }

        }



        /// <summary>排空截止时刻（-1 = 未排空）。</summary>

        public long DrainDeadlineMs

        {

            get { return Interlocked.Read(ref _drainDeadlineMs); }

        }



        /// <summary>

        /// 排空是否已完成：已停止接纳 GM 写入，受理批次已处理，所有房间已摘路由。

        /// 调用方据此决定何时执行第 5 步（停 Transport/Host）。

        /// </summary>

        public bool DrainComplete

        {

            get

            {

                return Draining && _operators.Outstanding == 0 && _registry.Count == 0;

            }

        }



        /// <summary>按房间号取房间（不存在返回 false；**不创建**——建房要容量校验与配置模板，见 <see cref="OpenRoom"/>）。</summary>

        internal bool TryGetRoom(string roomId, out RoomRuntime room)

        {

            if (roomId != null && _registry.TryGetInstance(roomId, out RoomInstance inst))

            {

                room = inst.Runtime;

                return true;

            }

            room = null;

            return false;

        }



        /// <summary>GM 诊断读面：现场包文件清单（未启用诊断 = 空表）。</summary>

        public DiagFileSummary[] DiagnosticsFileList()

        {

            if (_diagnostics == null) return Array.Empty<DiagFileSummary>();

            IReadOnlyList<DiagFileSummary> list = _diagnostics.ListFileSummaries();

            var array = new DiagFileSummary[list.Count];

            for (int i = 0; i < array.Length; i++) array[i] = list[i];

            return array;

        }



        /// <summary>GM 诊断读面：文件名 → 绝对路径（未启用/非法/不存在 = null——名字即能力边界）。</summary>

        public string DiagnosticsResolveFile(string fileName) => _diagnostics?.ResolveFile(fileName);



        /// <summary>

        /// 打开房间（幂等：已存在则返回既有实例，**不重建**）。

        /// </summary>

        internal RoomRuntime OpenRoom(string roomId, int requestedMapId = 0, int requestedExpectedPlayers = 0,

            string templateId = null) => _rooms.OpenRoom(roomId, requestedMapId, requestedExpectedPlayers, templateId)?.Runtime;



        /// <summary>

        /// 行键 → 判定图解析（多图批）：0/负 = 宿主默认图（<see cref="_map"/>）；&gt;0 经 <see cref="_mapCatalog"/>。

        /// </summary>

        private MapData ResolveMap(int mapId)

        {

            if (mapId <= 0) return _map;

            if (_mapCatalog == null)

                throw new InvalidOperationException(

                    $"宿主未装配多图目录（mapCatalog）——不可路由 map_id={mapId}（装配经 HostAssembly.Inputs.MapCatalog）");

            return _mapCatalog(mapId);

        }



        // Bind transport and worker outputs before the lifecycle publishes the room.

        private RoomInstance CreateRoom(RoomConfig cfg, bool isDynamic, bool isHidden)

        {

            // 宿主地图落进房间配置（配置自带者优先）——RoomRuntime 据此必填读取（D22）；

            // 多图批：按房间行键解析（0 = 宿主默认图，见 ResolveMap）。

            cfg.Map ??= ResolveMap(cfg.MapId);

            int mailboxCapacity = _serverConfig?.MailboxCapacity ?? RoomInstance.DefaultMailboxCapacity;

            var inst = new RoomInstance(cfg, mailboxCapacity, mailboxCapacity, mailboxCapacity, isDynamic,

                _workerExecution, _combat, _weapons, _gameplayDigestBase, _diagnostics?.Options, _diagnostics, isHidden);

            if (_workerExecution)
            {
                inst.BindDriveAction(() => _workerDriver.Drive(inst));
                inst.Pipeline.BindSender((seat, rawPacket, channel) =>
                    _workerDriver.SendRaw(inst, seat, rawPacket, channel));
                inst.Events.BindSender((seat, type, message, channel) =>
                    _workerDriver.Send(inst, seat, type, message, channel));
            }
            else
            {
                inst.Pipeline.BindSender((seat, rawPacket, channel) =>
                    _roomOutput.SendRawToSession((Session)seat, rawPacket, channel == DeliveryChannel.Reliable));
                inst.Events.BindSender((seat, type, message, channel) =>
                    _roomOutput.SendToSession((Session)seat, type, message, channel == DeliveryChannel.Reliable));
            }
            return inst;

        }



        private bool PrepareTerminalOutput(RoomInstance room)

        {

            DrainRoomOutbound(room);

            if (room.Mailbox.Count != 0) return false;

            RoomOutboundEnvelope[] terminal = room.TakeTerminalOutputs();

            if (terminal != null)

                foreach (RoomOutboundEnvelope output in terminal) _roomOutput.ApplyOutbound(room, output);

            return true;

        }



        /// <summary>按房间号取房间（新建房时用；不存在返回 null）。</summary>

        private RoomInstance GetRoomInstance(string roomId)

        {

            return roomId != null && _registry.TryGetInstance(roomId, out RoomInstance i) ? i : null;

        }



        /// <summary>

        /// Ops 周期打印（默认 5s）。

        /// </summary>

        private void MaybePrintOps()

        {

            if (!_ops.PrintEnabled) return;

            if (!_ops.TryBeginPrint(_nowMs, _tuning.OpsIntervalMs)) return;   // 节流判据归 Ops（P4）



            for (int i = 0; i < _registry.Count; i++)

            {

                RoomInstance room = _registry.Order[i];

                HostLog.Info("Ops", _ops.Format(room.RoomId, room.Observation, _sessions,

                    _registry.Count, i == 0 ? LoopStats : null, i == 0 ? _rateLimit : null,

                    room.OutboundRejectedCount));

            }

        }



        /// <summary>节拍统计来源（宿主装配 ServerLoop 后注入；null = 不打印节拍段——用例/嵌入式用法）。</summary>

        public Pump.PumpStats LoopStats { get; internal set; }



        /// <summary>

        /// 为三个入站处理器提供时钟、准入与诊断端口；房间意图交由房间入口。

        /// </summary>

        private sealed class InboundHostAdapter :

            IInboundCoreHost, IInboundJoinHost, IInboundReconnectHost, IInboundDiagnostics

        {

            private readonly GameRoomHost _host;



            public InboundHostAdapter(GameRoomHost host)

            {

                _host = host;

            }



            long IInboundCoreHost.BeginInbound() => _host.BeginInbound();

            int IInboundCoreHost.MaxInboundPacketBytes => _host._tuning.MaxInboundPacketBytes;

            SessionRegistry IInboundCoreHost.Sessions => _host._sessions;

            RateLimiter IInboundCoreHost.RateLimit => _host._rateLimit;

            Ops IInboundCoreHost.Ops => _host._ops;

            IRoomGateway IInboundCoreHost.Rooms => _host;

            IInboundDiagnostics IInboundCoreHost.Diagnostics => this;



            JoinAdmissionGate IInboundJoinHost.Admission => _host._admission;

            Ops IInboundJoinHost.Ops => _host._ops;

            bool IInboundJoinHost.Draining => _host.Draining;

            IRoomGateway IInboundJoinHost.Rooms => _host;

            IInboundDiagnostics IInboundJoinHost.Diagnostics => this;



            IRoomTransport IInboundReconnectHost.Transport => _host._transport;

            RateLimiter IInboundReconnectHost.RateLimit => _host._rateLimit;

            IRoomGateway IInboundReconnectHost.Rooms => _host;

            IInboundDiagnostics IInboundReconnectHost.Diagnostics => this;



            void IInboundDiagnostics.SendToSession(Session session, PacketType type, IMessage message, bool reliable)

                => _host._roomOutput.SendToSession(session, type, message, reliable);



            void IInboundDiagnostics.RejectJoin(Session session, in Proto.JoinRequest join, string stage, string code, string reason)

                => _host.RejectJoin(session, in join, stage, code, reason);



            void IInboundDiagnostics.NoteMismatch(string roomId, int frame)

            {

                RoomDiagnosticsService diagnostics = _host.Diagnostics;

                if (diagnostics == null) return;

                diagnostics.NoteMismatch(roomId, frame);



                // mismatch 即时 flush：冷却通过才置位快照请求——房间线程封印独立记录，

                // RoomDiagnosticsService 后台线程组装信封落盘（不等房间终态）

                if (!diagnostics.ShouldRequestFlush(roomId)) return;

                RoomInstance room = _host.GetRoomInstance(roomId);

                if (room == null) return;

                if (_host._workerExecution)

                    _host.TryPostRoomControl(room.Address, RoomControlEnvelope.RequestRecord(roomId, _host._nowMs));

                else

                    room.Runtime.RequestRecordSnapshot();

            }

        }

    }

}

