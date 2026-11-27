using System;
using LiteSim;
using LiteSim.Input;
using LiteSim.Determinism;
using LiteSim.Map;
using LiteSim.World;


namespace LiteGame.Battle.Combat.Input.Logic
{
    /// <summary>
    /// 设备意图进入 Sim 的裁决点：上下文门控、渲染帧采样、预测与上行消费。
    /// </summary>
    public sealed class InputService
    {
        private readonly IntentGate _gate = new IntentGate();

        private IIntentSource _source;
        private bool _hasPending;
        private bool _sampledThisRenderFrame;          // 本渲染帧已有确定的输入结论（采到/被拦零/未采到零——上行据此开闸）
        private SimInputFrame _pending;
        private int _lastPredictedFrame = -1;
        private bool _hasQueuedLoadout;
        private int _queuedLoadoutSlot;
        private int _queuedLoadoutDefId;

        /// <summary>排入一次死斗局内选枪离散意图（UI 点击调用；即使输入门因面板打开而拦截移动/开火，仍在下一次采样时随 action_seq 上行）。</summary>
        public void EnqueueLoadoutSelect(int weaponSlot, int weaponDefId)
        {
            _hasQueuedLoadout = true;
            _queuedLoadoutSlot = weaponSlot;
            _queuedLoadoutDefId = weaponDefId;
        }

        /// <summary>当前设备源；null 是合法的无设备状态，采样结果为空意图。</summary>
        public IIntentSource Source => _source;

        /// <summary>最近一次上下文门裁决是否拦截输入（诊断用）。</summary>
        public bool IsBlocked => _gate.IsBlocked;

        /// <summary>最近一次拦截源的名称；未拦截时为 null（诊断用）。</summary>
        public string BlockedByName { get; private set; }

        /// <summary>最近一次拦截的产品策略说明；未拦截时为 null（诊断用）。</summary>
        public string BlockedReason { get; private set; }

        /// <summary>当前登记的拦截源数量；同名覆盖不累加。</summary>
        public int BlockerCount => _gate.Count;

        /// <summary>被上下文门拦下的采样次数（诊断用）。</summary>
        public long SampleDiposedByGate { get; private set; }

        /// <summary>无设备源或设备返回 Handled=false 导致空意图的采样次数。</summary>
        public long SampleWithNoSource { get; private set; }

        /// <summary>当前输入结论；被拦截或未采到时为全零，EntityId 由会话负责补齐。</summary>
        public SimInputFrame Pending => _pending;

        /// <summary>设置设备源；null 清空设备。切换设备不重置帧边界状态。</summary>
        public void SetSource(IIntentSource source) => _source = source;

        /// <summary>
        /// 采样前逐渲染帧注入只读预测世界与本地槽位，供瞄准求交。
        /// 设备源未实现 <see cref="IAimWorldSink"/> 时为空操作。
        /// </summary>
        public void SetAimWorld(WorldState world, int localSlot)
        {
            if (_source is IAimWorldSink sink) sink.SetAimWorld(world, localSlot);
        }

        /// <summary>注入当前对局地图（供屏心射线与障碍物求交）。</summary>
        public void SetAimMap(MapData map)
        {
            if (_source is IAimMapSink sink) sink.SetAimMap(map);
        }

        /// <summary>离场清地图引用。</summary>
        public void ClearAimMap()
        {
            if (_source is IAimMapSink sink) sink.ClearAimMap();
        }

        /// <summary>登记或覆盖同名拦截源；返回 true 表示新增，false 表示覆盖，不因重名抛错。</summary>
        public bool RegisterBlocker(IntentGate.BlockerKey key, Func<bool> isBlocking)
        {
            bool added = _gate.Remove(key.Name) == false;   // 同名 = 覆盖（产品装配点的幂等语义）
            _gate.Register(key, isBlocking);
            return added;
        }

        /// <summary>按名注销拦截源，返回是否找到。</summary>
        public bool UnregisterBlocker(string name) => _gate.Remove(name);

        /// <summary>
        /// 渲染帧采样：先裁决门控，再采样并清零非有限分量；拦截、无源或未采到均为空意图。
        /// 上行消费前重入沿用同一结论；localOrigin 必须是本帧预测位置，设备源不得自行缓存。
        /// </summary>
        public void SampleOnRenderFrame(SimVector3 localOrigin)
        {
            // 同渲染帧内重入（追帧/多 procedure 步进）：**沿用本帧已裁决结论**——不重采样、也不清标记。
            // 清标记的唯一时机是 TryTakeForSend（上行消费本帧结论）；此处清标记会吞掉本帧上行输入。
            if (_sampledThisRenderFrame) return;

            _gate.Evaluate();
            if (_gate.IsBlocked)
            {
                var blocked = _gate.BlockedBy;
                BlockedByName = blocked.HasValue ? blocked.Value.Name : null;
                BlockedReason = blocked.HasValue ? blocked.Value.Reason : null;
                SampleDiposedByGate++;
                // 拦下即写空意图并照常置位，与服务端空输入同值。
                _pending = default;
                ApplyQueuedLoadout(ref _pending);
                _hasPending = true;
                _sampledThisRenderFrame = true;
                return;
            }
            BlockedByName = null;
            BlockedReason = null;

            if (_source == null)
            {
                SampleWithNoSource++;
                _pending = default;                      // 无设备 = 空意图（触屏源未接线时的合法形态）
                ApplyQueuedLoadout(ref _pending);
                _hasPending = true;
                _sampledThisRenderFrame = true;
                return;
            }

            IntentSample sample = _source.Sample(localOrigin);
            if (sample.Handled)
            {
                _pending = sample.Frame;                 // 采到了（可能是空意图——用户真的什么都没按）
                _sampledThisRenderFrame = true;          // "本帧有确定结论"的置位点之一
            }
            else
            {
                SampleWithNoSource++;
                // 未采到与被拦**同读法**：空意图 + 照常置位（沿用旧值会与权威空输入分叉，理由同上）。
                _pending = default;
                _sampledThisRenderFrame = true;
            }

            // 设备返回值的契约兜底（移动/瞄准长度 ≤ 1 归设备源自己保证，这里不重复做）： 只挡 NaN/Infinity —— 非法值会经 Step 污染整个 Sim。
            Sanitize(ref _pending);
            ApplyQueuedLoadout(ref _pending, assignSeqNow: false);

            // **离散意图 action_seq 产生**（《游戏业务系统总设计》§3.2：离散位必须携带逐玩家单调递增的 seq——服务器按 (playerId, seq) 去重防重放）。
            if ((_pending.Buttons & SimInputFrame.DiscreteIntentButtons) != 0u)
                _pending.ActionSeq = ++_actionSeq;

            _hasPending = true;
        }

        /// <summary>
        /// 取当前结论供逻辑帧预测；无待用意图或重复消费同一 frame 时返回 false，input 为 default。
        /// </summary>
        public bool TryTakeForPrediction(int frame, out SimInputFrame input)
        {
            input = default;
            if (!_hasPending) return false;
            if (frame == _lastPredictedFrame) return false;   // 帧边界门：同一逻辑帧只消费一次

            _lastPredictedFrame = frame;
            input = _pending;
            return true;
        }

        /// <summary>
        /// 消费本渲染帧的输入结论并开放下一次采样；与预测共用同一份结论，未采到时上行全零。
        /// 每次采样结论只返回一次；无新结论返回 false 且 input 为 default，冗余重发由 RoomClient 负责。
        /// </summary>
        public bool TryTakeForSend(out SimInputFrame input) => TryConsumeRenderSample(out input);

        internal bool TryConsumeRenderSample(out SimInputFrame input)
        {
            input = default;
            bool fresh = _sampledThisRenderFrame;
            _sampledThisRenderFrame = false;               // 消费本帧结论时清标记（下一帧采样才重新开闸）

            if (!fresh) return false;
            input = _pending;
            return true;
        }

        /// <summary>清空待用意图与派发状态；设备源与拦截源保持登记。</summary>
        private void ApplyQueuedLoadout(ref SimInputFrame frame, bool assignSeqNow = true)
        {
            if (!_hasQueuedLoadout) return;
            _hasQueuedLoadout = false;
            frame.Buttons |= SimInputFrame.ButtonSelectLoadout;
            frame.SelectedWeaponSlot = _queuedLoadoutSlot;
            frame.SelectedWeaponDefId = _queuedLoadoutDefId;
            if (assignSeqNow)
                frame.ActionSeq = ++_actionSeq;
        }

        public void Reset()
        {
            _pending = default;
            _hasPending = false;
            _sampledThisRenderFrame = false;
            _lastPredictedFrame = -1;
            _hasQueuedLoadout = false;
        }

        /// <summary>离散意图序号（会话内单调；见采样处的产生口径）。</summary>
        private uint _actionSeq;

        /// <summary>清空意图、设备源、拦截源、拦截诊断与采样统计。</summary>
        public void ResetAll()
        {
            Reset();
            _gate.Clear();
            _source = null;
            BlockedByName = null;
            BlockedReason = null;
            SampleDiposedByGate = 0;
            SampleWithNoSource = 0;
        }

        /// <summary>非有限分量清零（NaN/Inf 会经 Step 污染整个 Sim；清零 = 该分量无输入）。</summary>
        private static void Sanitize(ref SimInputFrame input)
        {
            if (!IsFinite(input.MoveX)) input.MoveX = 0f;
            if (!IsFinite(input.MoveZ)) input.MoveZ = 0f;
            // AimPoint：非有限一律清零——清零即"无点"：
            // 不派生朝向（保持上帧）、不产命中（Sim 侧只写 Fire 事件）。
            if (!IsFinite(input.AimPointX)) input.AimPointX = 0f;
            if (!IsFinite(input.AimPointY)) input.AimPointY = 0f;
            if (!IsFinite(input.AimPointZ)) input.AimPointZ = 0f;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
