using LiteSync.Input;
using LiteSync.Pipeline;
using BattleInputHistory = LiteGame.Battle.Simulation.InputHistory.Logic.InputHistory;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Determinism;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSync.Replay;
using LiteSim.Pipeline;
using LiteSim.Weapon;
using LiteSim.World;
using LiteSync.Snapshot;
using System;


namespace LiteGame.Battle.Simulation.Prediction.Logic
{
    /// <summary>
    /// 客户端输入预测与权威纠偏协调：确认输入、决定回滚或和解，并委托 ReplaySession 保存、恢复与重演世界。
    /// </summary>
    public sealed class RollbackSim
    {
        private readonly ReplaySession _replay;
        private readonly int _playerCount;
        private readonly BattleInputHistory _history;
        private readonly SimInputFrame[] _tickInputs;   // 当前逻辑帧使用的输入（帧间经 OnLogicalFrame 刷新）
        private readonly bool[] _tickPredicted;
        private bool _halted;
        private int _rollbacksThisFrame;
        private int _rollbackCount;
        private int _deferredCount;
        private int _haltCount;
        private int _reconcileCount;
        private WorldState _probe;           // 和解比对探针态（惰性创建，复用——低频事件不违预分配精神）

        /// <summary>回滚回调（View.Realign 接缝：参数 = 重放到的帧号）。同步协调器不做 IO——订阅方自理；
        /// event 形态：多家订阅互不覆盖（解订阅对称）。</summary>
        public event Action<int> OnRollback;

        /// <summary>和解回调（客户端上报 MismatchReport 的接缝：参数 = 和解帧号）。event 形态同 <see cref="OnRollback"/>。</summary>
        public event Action<int> OnReconcile;

        /// <summary>
        /// 帧事件交付（**消费帧事件的唯一时机**——<see cref="FrameDriver"/> 在回调返回后立即清空 事件缓冲，事后轮询永远读不到；参数 = 本逻辑帧的状态，事件在 <c>s.Events</c>）。
        /// </summary>
        public event Action<WorldState> OnFrameEvents;

        /// <summary><paramref name="rules"/> = 本局测试规则持有件（null = 无规则）——绑定后随每一次
        /// 步进/重放注入（含回滚重放段，两端同一实例口径见 <see cref="MatchTestRules"/>）。</summary>
        public RollbackSim(WorldState initialState, MapData map, SimInputFrame[] inputTemplate,
            in CombatConfig values, WeaponCatalog weapons, MatchTestRules rules = null, bool resolveCombat = true)
        {
            _replay = new ReplaySession(initialState, map, values, weapons,
                SimConstants.MaxRollbackFrames + 1, rules, resolveCombat);
            _playerCount = inputTemplate.Length;
            _history = new BattleInputHistory(SimConstants.MaxInputHistory, inputTemplate.Length);
            _tickInputs = new SimInputFrame[inputTemplate.Length];
            Array.Copy(inputTemplate, _tickInputs, inputTemplate.Length); // 身份基线（EntityId 必带、控制量建议零）——冷启动预测起点
            _tickPredicted = new bool[inputTemplate.Length];
        }

        public WorldState State => _replay.State;
        public bool Halted => _halted;
        public int RollbackCount => _rollbackCount;
        public int DeferredRollbacks => _deferredCount;
        public int HaltCount => _haltCount;
        public int ReconcileCount => _reconcileCount;

        /// <summary>诊断/测试用：重放段逐帧修正验证。</summary>
        public SnapshotRing Ring => _replay.Ring;

        /// <summary>
        /// 本渲染帧将推进的逻辑帧数（纯查询，见 <see cref="FrameDriver.PeekSteps"/>）—— 预发"即将执行的沿用帧"用：多步渲染帧要把额外帧的输入**先于步进**上行。
        /// </summary>
        public int PeekSteps(float realDelta) => _replay.PeekSteps(realDelta);

        /// <summary>
        /// 读取某帧**已执行**的某玩家输入（追帧补发用）。
        /// </summary>
        public bool TryGetExecutedInput(int frame, long entityId, out SimInputFrame input)
        {
            input = default;
            if (frame <= 0 || frame > _replay.State.Frame) return false;   // 只读已执行帧（0 = 初始锚定，未执行）
            if (entityId == 0) return false;
            if (!_history.TryGet(frame, out var stored, out var _)) return false;
            for (int i = 0; i < _playerCount; i++)
            {
                if (stored[i].EntityId != entityId) continue;   // lint-allow R3（64 位整型 Id 判等，非浮点精度比较）
                input = stored[i];
                return true;
            }
            return false;
        }

        /// <summary>预测推进。停预测（越界退化）期间不推进——§5.4 强制等待。</summary>
        public void Tick(float realDelta)
        {
            if (_halted) return;

            PrepareNext(_replay.State.Frame + 1);   // 每渲染帧预备下一帧输入（幂等：历史未变则结果不变）
            _rollbacksThisFrame = 0;         // 渲染帧边界（单帧回滚上限的计数窗口）
            _replay.Tick(realDelta, _tickInputs, OnLogicalFrame);
        }

        /// <summary>
        /// 真实输入到达（网络层喂入）：入史 → 判定（帧已模拟 且 已用预测输入 且 逐位不符 → Restore(F-1) → 重放 F..last，§5.4）。
        /// </summary>
        public void OnRealInput(int frame, SimInputFrame[] realInputs)
        {
            if (frame > _replay.State.Frame)
            {
                _history.Overwrite(frame, realInputs);
                if (_halted) _halted = false;
                return;
            }

            // 覆盖前读取判定材料（Overwrite 会就地覆写内部数组）
            bool anyPredicted = _history.IsAnyPredicted(frame);
            bool differs = anyPredicted && _history.Differs(frame, realInputs);
            _history.Overwrite(frame, realInputs);

            if (!differs) return;                            // 预测正确：零回滚（§5.4 自检；重复确认幂等）
            if (_halted) return;                              // 停预测期不回滚（真实值已入史）
            if (_rollbacksThisFrame >= SimConstants.MaxRollbacksPerFrame)
            {
                _deferredCount++;                            // 丢弃（权威快照覆盖兜底）
                return;
            }

            ExecuteRollback(frame);
        }

        private void OnLogicalFrame(WorldState s)
        {
            _history.Record(s.Frame, _tickInputs, _tickPredicted);
            PrepareNext(s.Frame + 1);                         // 下一逻辑帧输入（多逻辑帧各自决议）

            // 帧事件交付**必须最后做**：FrameDriver 在回调返回后清空事件缓冲，
            // 这里是消费方读事件的最后时机。
            OnFrameEvents?.Invoke(s);
        }

        /// <summary>下一逻辑帧输入决议：历史早到真实输入优先（逐玩家）；否则沿用上一帧（Buttons=0——开火不预测）。</summary>
        private void PrepareNext(int nextFrame)
        {
            bool hasReal = _history.TryGet(nextFrame, out var stored, out var pred);
            bool hasBase = _history.TryGet(nextFrame - 1, out var baseInputs, out var _);
            if (!hasBase) baseInputs = _tickInputs;           // 首帧无前驱 → 零输入预测

            for (int i = 0; i < _playerCount; i++)
            {
                if (hasReal && !pred[i])
                {
                    _tickInputs[i] = stored[i];               // 已确认真实输入
                    _tickPredicted[i] = false;
                }
                else
                {
                    _tickInputs[i] = InputPrediction.Carry(in baseInputs[i]);
                    _tickPredicted[i] = true;
                }
            }
        }

        private void ExecuteRollback(int frame)
        {
            int target = frame - 1;
            int last = _replay.State.Frame;                          // 回滚前已执行到的帧号（先取——Restore 会改写 Frame）
            if (!_replay.TryRestore(target))
            {
                _halted = true;                               // 超出深度停预测（强制等待）
                _haltCount++;
                return;
            }

            if (!_replay.ReplayFrames(frame, last, _history.Frames, captureSnapshots: true))
            {
                _halted = true;
                _haltCount++;
                return;
            }

            PrepareNext(_replay.State.Frame + 1);                     // 回滚后下一帧输入预备
            _rollbacksThisFrame++;
            _rollbackCount++;
            if (OnRollback != null) OnRollback(_replay.State.Frame); // View.Realign 接缝
        }

        /// <summary>
        /// **全量口径**和解入口（保留）：比对本地预测@frame 的 <see cref="SimChecksum.ComputePublicChecksum"/> 与权威值。
        /// </summary>
        public bool OnAuthoritativeSnapshot(int frame, WorldState authoritative, uint authoritativeChecksum)
            => Reconcile(frame, authoritative, isFull: true, authoritativeChecksum, 0u, 0u, null, null, 0);

        /// <summary>
        /// **增量感知**和解入口（P2-A）：全量帧走全图口径；增量帧只按**消息携带的槽位集合**做部分和解—— 视野外实体的变化不再导致每快照失配和解（全图 checksum 不再为 AOI 增量当裁判）。
        /// </summary>
        public bool OnAuthoritativeSnapshot(int frame, WorldState authoritative, in ReconcileFrameInfo info)
            => Reconcile(frame, authoritative, info.IsFull, info.FullChecksum, info.VisibleChecksum,
                info.MatchChecksum, info.Slots, info.SlotChecksums, info.SlotCount);

        /// <summary>
        /// 权威快照和解核心（《状态同步实施方案》§5 章头："回退源=权威快照、重放范围=本地输入"）。
        /// </summary>
        private bool Reconcile(int frame, WorldState authoritative, bool isFull, uint fullChecksum,
            uint visibleChecksum, uint matchChecksum, int[] slots, uint[] slotChecksums, int slotCount)
        {
            if (frame < 0 || authoritative == null) return false;

            if (frame > _replay.State.Frame || !_replay.Ring.ContainsFrame(frame))
            {
                // 超前/太老：权威态直接覆盖（快照覆盖兜底），预测从新基线继续
                _replay.Restore(authoritative);
                PrepareNext(_replay.State.Frame + 1);                          // 与 replayed 路径同款：新基线确立后刷新下帧输入
                _reconcileCount++;
                if (OnReconcile != null) OnReconcile(frame);
                return true;
            }

            // 环内：本地预测@frame 的探针态（比对材料）
            _probe = _probe ?? new WorldState();
            _replay.Ring.TryRestore(frame, _probe);

            int last = _replay.State.Frame;
            int replayEnd = last < frame + SimConstants.MaxPredictionLead ? last : frame + SimConstants.MaxPredictionLead;

            if (isFull)
            {
                uint localChecksum = SimChecksum.ComputePublicChecksum(_probe);
                if (localChecksum == fullChecksum) return false;   // 预测正确——零和解（lint-allow R3：uint 位级判等）

                // 不符：权威**整帧**覆盖 + 重放本地历史（全量帧 = 全图权威，缺席判死语义成立）
                _replay.Restore(authoritative);
                ReplayHistory(frame, replayEnd);
                return FinishReconcile(frame);
            }

            // 增量：可见摘要 + Match 摘要短路（一致 ⇒ 零和解）；不等 ⇒ 逐槽位定位差异槽
            uint localVisible = SimChecksum.ComputeVisibleChecksum(_probe, slots, slotCount);
            uint localMatch = SimChecksum.ComputeMatchChecksum(in _probe.Match);
            if (localVisible == visibleChecksum && localMatch == matchChecksum) return false;   // lint-allow R3

            // 部分和解：只把**差异槽位**的权威面写回探针；视野外槽位保留本地预测（不整帧复制镜像—— 否则会把视野外本地预测拉回旧镜像，问题从"误和解"变成"误回退"）。
            for (int k = 0; k < slotCount; k++)
            {
                int slot = slots[k];
                uint localSlot = SimChecksum.ComputeEntityPublicChecksum(
                    in _probe.Entities[slot], in _probe.Actions[slot * SimConstants.ActionSlotsPerEntity]);
                if (localSlot == slotChecksums[k]) continue;   // 该槽一致，不动（lint-allow R3）
                _probe.Entities[slot] = authoritative.Entities[slot];
                _probe.Actions[slot * SimConstants.ActionSlotsPerEntity] =
                    authoritative.Actions[slot * SimConstants.ActionSlotsPerEntity];
            }
            _probe.Match = authoritative.Match;

            _replay.Restore(_probe);
            ReplayHistory(frame, replayEnd);
            return FinishReconcile(frame);
        }

        /// <summary>重放本地历史 frame+1..<paramref name="replayEnd"/>（不消费事件——重放期事件清掉）。</summary>
        private void ReplayHistory(int frame, int replayEnd)
        {
            _replay.ReplayFrames(frame + 1, replayEnd, _history.Frames, captureSnapshots: false);
        }

        /// <summary>和解收口：刷新下帧输入基线 + 计数 + 上报（与 <see cref="ExecuteRollback"/> 对称）。</summary>
        private bool FinishReconcile(int frame)
        {
            PrepareNext(_replay.State.Frame + 1);
            _reconcileCount++;
            if (OnReconcile != null) OnReconcile(frame);
            return true;
        }
    }
}
