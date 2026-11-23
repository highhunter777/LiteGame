using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using Server.Features.Room.Kernel;using Server.Features.Contracts.Persistence;
using Server.Features.Contracts.Profile;
using MatchResultSubmission = LiteProtocol.MetaWire.Match.MatchResultSubmission;
using PlayerResultEntry = LiteProtocol.MetaWire.Match.PlayerResultEntry;

namespace Server.Apps.GameRoom.Storage
{
    /// <summary>提交步进结果（后台循环与测试直调共用）。</summary>
    public enum SettlementSubmitStep
    {
        /// <summary>无待提交条目（空闲）。</summary>
        Idle = 0,

        /// <summary>头部条目已提交并被 Meta 接纳（**2xx**——含 duplicate 幂等命中），已标记完成。</summary>
        Submitted = 1,

        /// <summary>提交失败（可重试面：传输异常 / 401·403·404 / 408·429 / 5xx）；条目保持待提交（重试安全）。</summary>
        Failed = 2,

        /// <summary>确定性拒绝（载荷级 4xx：400/409/413/422——重投同一载荷不可能收敛）：条目已**弃置**
        /// （Outbox 弃置标记行）并让位后续——不重投（设计 §2"提交失败处置分级"）。</summary>
        Abandoned = 3,
    }

    /// <summary>
    /// 结算提交管道（《上云测试专项设计》§2"后台服务读本地 Outbox → Meta 幂等端点 → 重试/退避/ 完成标记/重启续投"；《Meta 服务专项设计》§8.2 结算链的 RoomServer 半边）。
    /// </summary>
    public sealed class SettlementSubmitService : HttpSubmitWorker
    {
        /// <summary>管道参数（Program 从 RoomServerConfig + 环境密钥组装）。</summary>
        public sealed class Settings
        {
            /// <summary>独立部署的 Meta 结算端点完整 URL；同进程不使用。</summary>
            public string Url;

            /// <summary>**结算**实例密钥（Bearer 原文以其 Base64 串编码——与 Meta 的
            /// <c>SettlementInstanceKeyBase64</c> 同值，与 Lobby 注册凭据分权）。同进程不使用。</summary>
            public byte[] InstanceKey;

            /// <summary>空闲轮询间隔（毫秒）。</summary>
            public int IntervalMs;

            /// <summary>连续失败退避上限（毫秒）。</summary>
            public int MaxBackoffMs;

            /// <summary>单次请求超时（毫秒）。</summary>
            public int RequestTimeoutMs;

            /// <summary>奖励换算策略（缺省 <see cref="NoEconomyRewardPolicy"/> = 逐玩家 delta 0；
            /// 经济口径落地后注入真实实现——见 <see cref="ISettlementRewardPolicy"/>）。</summary>
            public ISettlementRewardPolicy RewardPolicy;
        }

        private readonly Settings _settings;
        private readonly ISettlementOutbox _outbox;
        private readonly Action<string> _log;
        private readonly ISettlementRewardPolicy _rewardPolicy;
        private readonly ISettlementSubmission _submission;
        private readonly int _localRequestTimeoutMs;
        private long _submitted;
        private long _failed;
        private long _abandoned;
        private int _consecutiveFailures;

        public SettlementSubmitService(Settings settings, ISettlementOutbox outbox, Action<string> log,
            HttpMessageHandler handler = null, ISettlementSubmission submission = null)
            : base("SettlementSubmit", submission == null
                ? CreateHttpClient((settings ?? throw new ArgumentNullException(nameof(settings))).Url,
                    "结算提交 URL", settings.InstanceKey, settings.RequestTimeoutMs, handler)
                : null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (settings.IntervalMs < 1000)
                throw new ArgumentException("空闲轮询间隔不得低于 1000ms", nameof(settings));

            _settings = settings;
            _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _rewardPolicy = settings.RewardPolicy ?? NoEconomyRewardPolicy.Instance;   // 缺省 = 无经济口径
            _submission = submission ?? new HttpSettlementSubmission(Http, settings.Url, settings.InstanceKey);
            if (submission != null)
                _localRequestTimeoutMs = settings.RequestTimeoutMs > 0
                    ? settings.RequestTimeoutMs : HttpWorkerSupport.DefaultRequestTimeoutMs;
        }

        /// <summary>已被 Meta 接纳的条目数（含 duplicate 幂等命中；诊断/测试断言）。</summary>
        public long Submitted
        {
            get { return Interlocked.Read(ref _submitted); }
        }

        /// <summary>失败次数（诊断；持续增长说明 Meta 不可达或凭据/部署配置不符）。</summary>
        public long Failed
        {
            get { return Interlocked.Read(ref _failed); }
        }

        /// <summary>弃置条数（确定性拒绝终态处置；增长 = 载荷侧有实缺陷，须人工查）。</summary>
        public long Abandoned
        {
            get { return Interlocked.Read(ref _abandoned); }
        }

        /// <summary>当前待提交条数（= Outbox 待提交面）。</summary>
        public int PendingCount
        {
            get { return _outbox.Count; }
        }

        /// <summary>提交循环（骨架：启动/停止/释放归 <see cref="HttpSubmitWorker"/>；此处只留策略——
        /// 排空式消费 + 失败指数退避）。</summary>
        protected override void Loop()
        {
            while (!StopRequested)
            {
                SettlementSubmitStep step = TrySubmitNext(out _);
                switch (step)
                {
                    case SettlementSubmitStep.Submitted:
                        continue;                                  // 立刻下一单（排空式消费）
                    case SettlementSubmitStep.Abandoned:
                        continue;                                  // 弃置即让位——立刻试下一条（防头阻塞）
                    case SettlementSubmitStep.Idle:
                        WaitStop(_settings.IntervalMs);
                        break;
                    default:
                        // 连续失败计数归 RecordFailure（全路径唯一递增点）
                        WaitStop(BackoffMs(_consecutiveFailures, _settings.IntervalMs, _settings.MaxBackoffMs));
                        break;
                }
            }
        }

        /// <summary>
        /// 单步提交（周期循环与测试直调共用）：取待提交头部，经结算端口确认接纳后标记完成。
        /// 失败不抛——条目保持待提交（fail-open 于对局服务，只影响落库时延）。
        /// </summary>
        public SettlementSubmitStep TrySubmitNext(out string error)
        {
            CancellationToken stopToken = StopToken;
            error = null;
            try
            {
                var pending = _outbox.ListPending();
                if (pending.Count == 0) return SettlementSubmitStep.Idle;

                PendingSettlement entry = pending[0];
                SettlementSubmissionReply reply = Submit(BuildPayload(entry), stopToken);

                if (reply.Status == SettlementSubmissionStatus.Accepted)
                {
                    if (!_outbox.TryMarkCompleted(entry.MatchId))
                    {
                        error = "标记完成失败（介质）";
                        RecordFailure(error);
                        return SettlementSubmitStep.Failed;
                    }

                    Interlocked.Increment(ref _submitted);
                    _consecutiveFailures = 0;
                    return SettlementSubmitStep.Submitted;
                }

                error = string.IsNullOrWhiteSpace(reply.Failure) ? reply.Status.ToString() : reply.Failure;
                if (reply.Status is SettlementSubmissionStatus.Invalid or SettlementSubmissionStatus.Conflict)
                {
                    // 确定性拒绝不重投，让位后续条目。
                    // 介质写失败 → 按可重试失败处理（事实不丢：条目仍在待提交面）。
                    if (_outbox.TryAbandon(entry.MatchId, error))
                    {
                        Interlocked.Increment(ref _abandoned);
                        _consecutiveFailures = 0;          // 弃置 ≠ 端点不健康——不推高退避
                        _log("[Settle] 确定性拒绝（" + error + "）→ 弃置条目 " + entry.MatchId
                            + "（让位后续条目；载荷级拒绝重投不收敛）");
                        return SettlementSubmitStep.Abandoned;
                    }
                    error += "（弃置标记写入失败）";
                }
                RecordFailure(error);
                return SettlementSubmitStep.Failed;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                RecordFailure(error);
                return SettlementSubmitStep.Failed;
            }
        }

        private SettlementSubmissionReply Submit(MatchResultSubmission submission, CancellationToken stopToken)
        {
            if (_localRequestTimeoutMs == 0)
                return _submission.SubmitAsync(submission, stopToken).GetAwaiter().GetResult();

            // HttpClient owns the remote timeout. Local cancellation also bounds the caller's wait.
            using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
            requestCancellation.CancelAfter(_localRequestTimeoutMs);
            CancellationToken requestToken = requestCancellation.Token;
            return _submission.SubmitAsync(submission, requestToken).WaitAsync(requestToken).GetAwaiter().GetResult();
        }

        /// <summary>载荷组装（测试经伪造 handler 捕获 JSON 断言字段形状与账号映射对齐）。</summary>
        private MatchResultSubmission BuildPayload(PendingSettlement entry)
        {
            MatchResultSummary summary = entry.Summary;
            PlayerMatchResult[] results = summary.Players;
            var players = new List<PlayerResultEntry>(results.Length);
            for (int i = 0; i < results.Length; i++)
            {
                string accountId = i < entry.SeatAccountIds.Length ? entry.SeatAccountIds[i] : string.Empty;
                players.Add(new PlayerResultEntry
                {
                    PlayerId = results[i].PlayerId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    AccountId = accountId ?? string.Empty,
                    Kills = results[i].Kills,
                    Deaths = results[i].Deaths,
                    // 唯一的奖励换算点（P3：占位改显式接缝）——仅在此调用策略，别处不得自算 delta
                    Delta = _rewardPolicy.RewardDelta(results[i].PlayerId, results[i].Kills, results[i].Deaths),
                });
            }
            return new MatchResultSubmission
            {
                RequestId = "submit:" + summary.MatchId,
                MatchId = summary.MatchId,
                Seed = summary.Seed,
                FinalFrame = summary.FinalFrame,
                EndReason = (int)summary.EndReason,
                GameplayEndReason = (int)summary.GameplayEndReason,
                WinnerEntityId = summary.WinnerEntityId,
                Players = players,
            };
        }

        /// <summary>指数退避（首次失败 = 基础间隔；封顶 <paramref name="maxMs"/>）。</summary>
        internal static int BackoffMs(int consecutiveFailures, int baseMs, int maxMs)
        {
            int shift = Math.Min(Math.Max(consecutiveFailures - 1, 0), 16);
            long ms = (long)baseMs << shift;
            return (int)Math.Min(ms, maxMs);
        }

        private void RecordFailure(string error)
        {
            Interlocked.Increment(ref _failed);
            int consecutive = Interlocked.Increment(ref _consecutiveFailures);
            if (HttpWorkerSupport.ShouldReportFailure(consecutive))   // 节流节奏单源（P2）
            {
                _log("[Settle] 提交失败（连续 " + consecutive + " 次）：" + error
                    + "（条目保持待提交；对局服务不受影响）");
            }
        }

        /// <summary>停止超时（线程未在有界等待内退出）：如实告警——此时线程资源有意不释放
        /// （释放会让存活线程抛未处理异常），见 <see cref="HttpSubmitWorker.Dispose"/>。
        /// 条目仍在 Outbox 日志（write-through），下次启动续投。</summary>
        protected override void OnStopTimeout()
        {
            _log("[Settle] 停止超时：提交线程未在 " + HttpWorkerSupport.StopJoinTimeoutMs
                + "ms 内退出（在途请求未返回）——暂不释放线程仍在使用的资源");
        }

    }
}
