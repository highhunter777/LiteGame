using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace Server.Apps.Meta.Ops
{
    /// <summary>
    /// Ops 指标（《Meta 服务专项设计》§11.2 Metrics）。
    /// </summary>
    public sealed class Ops
    {
        private readonly object _limitersGate = new object();
        private readonly List<(string Name, FixedWindowRateLimiter Limiter)> _rateLimiters =
            new List<(string Name, FixedWindowRateLimiter Limiter)>();
        /// <summary>进程启动时刻（UTC，UTC 口径见 §5.2"时间字段一律 UTC"）。</summary>
        public readonly DateTime StartedUtc;

        private readonly Func<DateTime> _utcNow;

        private long _httpRequests;

        private long _httpRejected;

        private long _lobbyInstanceRegisters;

        private long _lobbyInstanceRegistrationMailboxFull;

        private long _lobbyRequestMailboxRejected;

        private long _ticketsIssued;

        private long _roomsCreated;

        private long _matchResultsStored;

        private long _matchResultsDuplicates;

        private volatile bool _draining;

        public Ops(Func<DateTime> utcNow)
        {
            _utcNow = utcNow ?? throw new ArgumentNullException(nameof(utcNow));
            StartedUtc = _utcNow();
        }

        /// <summary>drain 状态：true = 已停止接受外部写，/ready 必须报未就绪（§10 优雅关闭第 1 步）。
        /// **只读**：置位只经 <see cref="BeginDrain"/>——本类其余状态早已方法化，此项原先独留裸字段
        /// （P4 计数面封装同款口径：状态写入是事件，给它一个方法名）。</summary>
        public bool Draining
        {
            get { return _draining; }
        }

        /// <summary>进入 drain（§10 优雅关闭第 1 步；幂等——重复调用无副作用）。</summary>
        public void BeginDrain() => _draining = true;

        /// <summary>请求计数（含健康检查；并发安全）。</summary>
        public void CountRequest() => Interlocked.Increment(ref _httpRequests);

        /// <summary>拒绝计数（4xx/5xx；并发安全）。</summary>
        public void CountRejected() => Interlocked.Increment(ref _httpRejected);

        /// <summary>实例注册/心跳接受计数（§11.2 <c>instance_registered</c> 口径；并发安全）。</summary>
        public void CountInstanceRegister() => Interlocked.Increment(ref _lobbyInstanceRegisters);

        public void CountInstanceRegistrationMailboxFull() =>
            Interlocked.Increment(ref _lobbyInstanceRegistrationMailboxFull);

        internal void CountLobbyRequestMailboxRejected() =>
            Interlocked.Increment(ref _lobbyRequestMailboxRejected);

        /// <summary>Join Ticket 签发计数（§11.2 <c>ticket_issue_total</c>；并发安全）。</summary>
        public void CountTicketIssued() => Interlocked.Increment(ref _ticketsIssued);

        /// <summary>创建房间出号计数（房主开局批；并发安全）。</summary>
        public void CountRoomCreated() => Interlocked.Increment(ref _roomsCreated);

        /// <summary>对局结果首次落库计数（并发安全）。</summary>
        public void CountMatchResultStore() => Interlocked.Increment(ref _matchResultsStored);

        /// <summary>对局结果重复提交命中计数（提交管道重试的"恰好一次"证据；并发安全）。</summary>
        public void CountMatchResultDuplicate() => Interlocked.Increment(ref _matchResultsDuplicates);

        /// <summary>HTTP 请求总数（读面；写入只走 <see cref="CountRequest"/>）。</summary>
        public long HttpRequests => Interlocked.Read(ref _httpRequests);

        /// <summary>被拒绝的请求数（读面；写入只走 <see cref="CountRejected"/>）。</summary>
        public long HttpRejected => Interlocked.Read(ref _httpRejected);

        /// <summary>实例注册/心跳接受总数（读面）。</summary>
        public long LobbyInstanceRegisters => Interlocked.Read(ref _lobbyInstanceRegisters);

        /// <summary>已签发 Join Ticket 总数（读面）。</summary>
        public long TicketsIssued => Interlocked.Read(ref _ticketsIssued);

        /// <summary>创建房间出号总数（读面）。</summary>
        public long RoomsCreated => Interlocked.Read(ref _roomsCreated);

        /// <summary>对局结果首次落库总数（读面）。</summary>
        public long MatchResultsStored => Interlocked.Read(ref _matchResultsStored);

        /// <summary>对局结果重复提交命中总数（读面；稳定增长 = 提交管道重试在幂等面上收敛）。</summary>
        public long MatchResultsDuplicates => Interlocked.Read(ref _matchResultsDuplicates);

        internal void RegisterRateLimiter(string name, FixedWindowRateLimiter limiter)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentNullException(nameof(name));
            if (limiter == null) throw new ArgumentNullException(nameof(limiter));
            lock (_limitersGate) _rateLimiters.Add((name, limiter));
        }

        /// <summary>
        /// 指标文本出口（/metrics）。
        /// </summary>
        public string FormatMetrics()
        {
            var sb = new StringBuilder(512)
                .Append("# TYPE meta_http_request_total counter\n")
                .Append("meta_http_request_total ").Append(HttpRequests).Append('\n')
                .Append("# TYPE meta_http_rejected_total counter\n")
                .Append("meta_http_rejected_total ").Append(HttpRejected).Append('\n')
                .Append("# TYPE meta_lobby_instance_register_total counter\n")
                .Append("meta_lobby_instance_register_total ").Append(LobbyInstanceRegisters).Append('\n')
                .Append("# TYPE meta_lobby_instance_registration_mailbox_full_total counter\n")
                .Append("meta_lobby_instance_registration_mailbox_full_total ")
                .Append(Interlocked.Read(ref _lobbyInstanceRegistrationMailboxFull)).Append('\n')
                .Append("# TYPE meta_lobby_request_mailbox_rejected_total counter\n")
                .Append("meta_lobby_request_mailbox_rejected_total ")
                .Append(Interlocked.Read(ref _lobbyRequestMailboxRejected)).Append('\n')
                .Append("# TYPE meta_ticket_issue_total counter\n")
                .Append("meta_ticket_issue_total ").Append(TicketsIssued).Append('\n')
                .Append("# TYPE meta_room_create_total counter\n")
                .Append("meta_room_create_total ").Append(RoomsCreated).Append('\n')
                .Append("# TYPE meta_match_result_store_total counter\n")
                .Append("meta_match_result_store_total ").Append(MatchResultsStored).Append('\n')
                .Append("# TYPE meta_match_result_duplicate_total counter\n")
                .Append("meta_match_result_duplicate_total ").Append(MatchResultsDuplicates).Append('\n')
                .Append("# TYPE meta_draining gauge\n")
                .Append("meta_draining ").Append(Draining ? 1 : 0).Append('\n')
                .Append("# TYPE meta_uptime_seconds gauge\n")
                .Append("meta_uptime_seconds ")
                .Append((long)(_utcNow() - StartedUtc).TotalSeconds).Append('\n');

            (string Name, FixedWindowRateLimiter Limiter)[] limiters;
            lock (_limitersGate) limiters = _rateLimiters.ToArray();
            if (limiters.Length > 0)
            {
                sb.Append("# TYPE meta_rate_limit_permit_limit gauge\n");
                foreach (var entry in limiters)
                    sb.Append("meta_rate_limit_permit_limit{limiter=\"").Append(entry.Name).Append("\"} ")
                        .Append(entry.Limiter.PermitLimit).Append('\n');
                sb.Append("# TYPE meta_rate_limit_window_ms gauge\n");
                foreach (var entry in limiters)
                    sb.Append("meta_rate_limit_window_ms{limiter=\"").Append(entry.Name).Append("\"} ")
                        .Append(entry.Limiter.WindowMs).Append('\n');
                sb.Append("# TYPE meta_rate_limit_rejected_total counter\n");
                foreach (var entry in limiters)
                    sb.Append("meta_rate_limit_rejected_total{limiter=\"").Append(entry.Name).Append("\"} ")
                        .Append(entry.Limiter.Rejected).Append('\n');
                sb.Append("# TYPE meta_rate_limit_key_count gauge\n");
                foreach (var entry in limiters)
                    sb.Append("meta_rate_limit_key_count{limiter=\"").Append(entry.Name).Append("\"} ")
                        .Append(entry.Limiter.KeyCount).Append('\n');
            }

            return sb.ToString();
        }
    }
}
