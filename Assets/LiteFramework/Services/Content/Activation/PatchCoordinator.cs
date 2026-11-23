using System;
using System.Threading;
using LiteFramework;
using LiteFramework.Core.Logging;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Content.Candidate;
using LiteFramework.Services.Content.Health;
using LiteFramework.Services.Content.Health.Space;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteFramework.Services.Content.Version;


namespace LiteFramework.Services.Content.Activation
{
    /// <summary>补丁编排的阶段（诊断与"中断在哪一步"的定位依据）。</summary>
    public enum PatchPhase
    {
        /// <summary>未开始。</summary>
        Idle = 0,
        /// <summary>读激活事务记录并做启动恢复决策。</summary>
        Recovering,
        /// <summary>空间预检。</summary>
        PrecheckingSpace,
        /// <summary>获取候选文件。</summary>
        Fetching,
        /// <summary>候选校验：逐文件摘要 + 双向差异。</summary>
        Verifying,
        /// <summary>已持久化待激活、运行时尚未健康（恢复决策点）。</summary>
        PendingActivation,
        /// <summary>安全窗口内激活候选。</summary>
        Activating,
        /// <summary>健康确认。</summary>
        HealthChecking,
        /// <summary>已确认（Confirmed 已提交）。</summary>
        Confirmed,
        /// <summary>失败并已回退到允许版本（保留可用版本）。</summary>
        Failed,
    }

    /// <summary>一次编排的最终结论。</summary>
    public readonly struct PatchRunResult
    {
        /// <summary>是否推进到 Confirmed（true）/ 失败并回退（false）/ 无候选可做（<see cref="NoWork"/>）。</summary>
        public readonly bool Succeeded;

        /// <summary>无候选存在——不是失败，调用方按"以已确认版本继续启动"处理。</summary>
        public readonly bool NoWork;

        /// <summary>
        /// 本次运行的终局阶段：**成功 = <see cref="PatchPhase.Confirmed"/>**。
        /// </summary>
        public readonly PatchPhase FinalPhase;

        public readonly DownloadFailureInfo Failure;
        public readonly string Detail;

        private PatchRunResult(bool succeeded, bool noWork, PatchPhase finalPhase,
            DownloadFailureInfo failure, string detail)
        {
            Succeeded = succeeded;
            NoWork = noWork;
            FinalPhase = finalPhase;
            Failure = failure;
            Detail = detail;
        }

        internal static PatchRunResult Ok(PatchPhase phase, string detail)
            => new PatchRunResult(true, false, phase, default, detail);

        internal static PatchRunResult Nothing() => new PatchRunResult(false, true, PatchPhase.Idle, default, null);

        /// <summary>
        /// 失败结果。**public 供装配层构造**（`PatchRunner` 在候选描述被拒时需产出失败结果——
        /// 该路径不进入 <see cref="PatchCoordinator"/>）。
        /// </summary>
        public static PatchRunResult Fail(PatchPhase phase, DownloadFailureInfo failure, string detail)
            => new PatchRunResult(false, false, phase, failure, detail);

        public override string ToString()
            => NoWork ? "无候选（以已确认版本继续）"
               : Succeeded ? $"完成（{FinalPhase}）：{Detail}"
               : $"失败（{FinalPhase}）：{Failure} {Detail}";
    }

    /// <summary>
    /// 补丁编排：把描述层校验、获取决策、内容执行侧校验与持久事务串成一条可测的编排。
    /// </summary>
    public sealed class PatchCoordinator
    {
        private readonly ActivationTransactionStore _store;
        private readonly ICandidateFileSource _fileSource;
        private readonly IDiskSpaceProbe _spaceProbe;
        private readonly ICandidateFetcher _fetcher;
        private readonly ICandidateHealthCheck _health;
        private readonly IContentActivator _activator;
        private readonly IGenerationSink _generationSink;
        private readonly ReleaseBudget _budget;

        /// <summary>本次编排已开始候选事务的发布身份（BeginCandidate 之后非空）——
        /// 失败收尾按它回收该候选的临时文件；预检/依赖阶段失败时为 null（尚无临时归属）。</summary>
        private string _activeReleaseId;
        private bool _activationStarted;
        private int _running;

        /// <summary>当前进行到的阶段（诊断；失败后保留失败阶段供定位）。</summary>
        public PatchPhase Phase { get; private set; } = PatchPhase.Idle;

        /// <summary>最近一次失败的详情（成功时为 default）。</summary>
        public DownloadFailureInfo LastFailure { get; private set; }

        public PatchCoordinator(
            ActivationTransactionStore store,
            ICandidateFileSource fileSource,
            IDiskSpaceProbe spaceProbe,
            ICandidateFetcher fetcher,
            ICandidateHealthCheck health,
            IContentActivator activator,
            IGenerationSink generationSink,
            ReleaseBudget budget = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _fileSource = fileSource ?? throw new ArgumentNullException(nameof(fileSource));
            _spaceProbe = spaceProbe ?? throw new ArgumentNullException(nameof(spaceProbe));
            _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
            _health = health ?? throw new ArgumentNullException(nameof(health));
            _activator = activator ?? throw new ArgumentNullException(nameof(activator));
            // 代次推进是确认/回退的必备一环：漏注入会让 Advise 静默 no-op，
            // 装配期显性失败优于运行期“看着切换了、其实没切”。
            _generationSink = generationSink ?? throw new ArgumentNullException(nameof(generationSink));
            _budget = budget ?? new ReleaseBudget();
        }

        /// <summary>
        /// 编排一次补丁。
        /// </summary>
        public async UniTask<PatchRunResult> RunAsync(
            ReleaseManifest candidate,
            DownloadPlan plan,
            SpaceCheckRequest spaceRequest,
            CancellationToken ct = default)
        {
            if (Interlocked.Exchange(ref _running, 1) != 0)
                throw new InvalidOperationException("内容事务已在运行");
            _activeReleaseId = null;
            LastFailure = default;
            try
            {
                ct.ThrowIfCancellationRequested();
                if (_activationStarted)
                {
                    await _activator.RebuildConfirmedAsync(_store.ActiveGeneration, CancellationToken.None);
                    _activationStarted = false;
                }
                return await RunCoreAsync(candidate, plan, spaceRequest, ct);
            }
            catch (Exception ex)
            {
                if (_activeReleaseId != null)
                {
                    var confirmed = _store.Current;
                    try
                    {
                        await FailAsync(Phase, confirmed,
                            new DownloadFailureInfo(ex is OperationCanceledException
                                ? DownloadFailureKind.Canceled : DownloadFailureKind.ReadError,
                                detail: ex.Message), CancellationToken.None);
                    }
                    catch (Exception recoveryError)
                    {
                        Log.Warning($"内容失败补偿未完成：{recoveryError.GetType().Name}：{recoveryError.Message}", LogTag.Content);
                    }
                }
                throw;
            }
            finally
            {
                _activeReleaseId = null;
                Interlocked.Exchange(ref _running, 0);
            }
        }

        private async UniTask<PatchRunResult> RunCoreAsync(ReleaseManifest candidate,
            DownloadPlan plan, SpaceCheckRequest spaceRequest, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            // ── ① 启动恢复：在途事务回退（持久化；尝试有上限）──。
            SetPhase(PatchPhase.Recovering);
            string pendingBeforeRecovery = _store.Current.PendingReleaseId;
            ActivationRecord current = _store.RecoverOnStartup();
            var recovered = new ActivationRecord
            {
                ConfirmedReleaseId = current.ConfirmedReleaseId,
                ConfirmedVersion = current.ConfirmedVersion,
            };

            // 上次在途候选（下载/校验/激活窗口中断）——按记录回收其临时归属。
            // 清理是恢复的次要目标（端口契约不抛），不得阻断"以 Confirmed 继续"的主流程。
            if (pendingBeforeRecovery != null)
                await _fetcher.CleanupTempAsync(pendingBeforeRecovery, ct);

            if (candidate == null)
            {
                SetPhase(PatchPhase.Idle);
                return PatchRunResult.Nothing();
            }

            // ── ①.5 依赖必须先于本发布被确认 ──。
            DownloadFailureInfo unmet = FindUnmetDependency(candidate, recovered);
            if (unmet.Kind != DownloadFailureKind.None)
                return await FailAsync(PatchPhase.Recovering, recovered, unmet, ct);

            // ── ② 空间预检：不足即拒绝，保留可用版本 ──。
            SetPhase(PatchPhase.PrecheckingSpace);
            SpaceCheckResult space = SpacePrecheck.Evaluate(spaceRequest, _spaceProbe.GetAvailableBytes());
            if (!space.Passed)
                return await FailAsync(PatchPhase.PrecheckingSpace, recovered,
                    new DownloadFailureInfo(DownloadFailureKind.InsufficientSpace, detail: space.Detail), ct);

            // ── ③ 获取候选 ── 候选事务先于下载落盘（下载/校验中中断 → 下次启动按记录清理该候选 的临时文件）。
            _store.BeginCandidate(candidate.ReleaseId);
            _activeReleaseId = candidate.ReleaseId;
            SetPhase(PatchPhase.Fetching);
            CandidateFetchResult fetched = await _fetcher.FetchAsync(candidate, plan, ct);
            if (!fetched.Succeeded)
                return await FailAsync(PatchPhase.Fetching, recovered, fetched.Failure, ct);

            // ── ④ 候选校验：逐文件摘要 + 双向差异 ──。
            SetPhase(PatchPhase.Verifying);
            CandidateVerifyResult verified =
                CandidateContentVerifier.Verify(candidate, _fileSource, fetched.Paths, ct);
            if (!verified.Passed)
                return await FailAsync(PatchPhase.Verifying, recovered, verified.Failure, ct);

            // ── ⑤ 持久化"待激活"（恢复决策点）── 顺序不可颠倒：必须在健康确认之前落盘，否则进程在激活后中断将无从恢复。
            _store.MarkPendingActivation();
            SetPhase(PatchPhase.PendingActivation);

            // ── ⑥ 安全窗口内激活 ──。
            SetPhase(PatchPhase.Activating);
            _activationStarted = true;
            await _activator.ActivateAsync(candidate, ct);

            // ── ⑦ 健康确认 ──。
            SetPhase(PatchPhase.HealthChecking);
            string unhealthy = await _health.CheckAsync(candidate, ct);
            ct.ThrowIfCancellationRequested();
            if (!string.IsNullOrEmpty(unhealthy))
                return await FailAsync(PatchPhase.HealthChecking, recovered,
                    new DownloadFailureInfo(DownloadFailureKind.ReadError, detail: unhealthy), ct);

            // ── ⑧ 确认提交（写盘失败由 IO 实现方抛出，本类不吞）──。
            _store.Confirm(candidate.ReleaseId, recovered.ConfirmedVersion + 1, candidate.Revision);
            _generationSink.Advise(_store.ActiveGeneration);
            _activationStarted = false;
            SetPhase(PatchPhase.Confirmed);
            return PatchRunResult.Ok(PatchPhase.Confirmed, candidate.ReleaseId);
        }

        /// <summary>
        /// 依赖检查。
        /// </summary>
        private static DownloadFailureInfo FindUnmetDependency(ReleaseManifest candidate, ActivationRecord record)
        {
            if (candidate.Dependencies == null || candidate.Dependencies.Count == 0)
                return default;

            string confirmed = record.ConfirmedReleaseId;
            string pending = record.PendingReleaseId;

            foreach (string dep in candidate.Dependencies)
            {
                if (string.IsNullOrEmpty(dep)) continue;
                bool satisfied = string.Equals(dep, confirmed, StringComparison.Ordinal)
                                 || string.Equals(dep, pending, StringComparison.Ordinal);
                if (!satisfied)
                {
                    return new DownloadFailureInfo(DownloadFailureKind.FileMissing, dep,
                        detail: $"依赖未确认（已确认={confirmed}，在途={pending ?? "无"}）");
                }
            }
            return default;
        }

        /// <summary>
        /// 失败收尾（从允许的 Confirmed 版本重建，不使用半成品）： 留档失败 → 重建已确认代次 → 代次提示回已确认 → 返回失败。
        /// </summary>
        private async UniTask<PatchRunResult> FailAsync(
            PatchPhase phase, ActivationRecord recovered, DownloadFailureInfo failure, CancellationToken ct)
        {
            LastFailure = failure;
            ContentGeneration confirmed = new ContentGeneration(recovered.ConfirmedReleaseId, recovered.ConfirmedVersion);
            Exception persistenceFailure = null;
            try { _store.AbandonCandidate($"{phase}：{failure}"); }
            catch (Exception ex) { persistenceFailure = ex; }

            bool mayClean = !_activationStarted;
            if (_activationStarted)
            {
                // 补偿不受已取消的调用方令牌影响；文件仍可能在用时保留候选目录。
                try
                {
                    await _activator.RebuildConfirmedAsync(confirmed, CancellationToken.None);
                    mayClean = true;
                    _activationStarted = false;
                }
                catch (Exception ex)
                {
                    try { _store.RecordFailure($"{phase}：回退重建失败 {ex.GetType().Name}：{ex.Message}"); }
                    catch (Exception saveError) { persistenceFailure ??= saveError; }
                }
            }
            if (mayClean) _generationSink.Advise(confirmed);
            if (mayClean && _activeReleaseId != null)
                await _fetcher.CleanupTempAsync(_activeReleaseId, CancellationToken.None);
            _activeReleaseId = null;

            SetPhase(PatchPhase.Failed);
            return PatchRunResult.Fail(phase, failure, persistenceFailure?.Message);
        }

        private void SetPhase(PatchPhase phase) => Phase = phase;
    }
}
