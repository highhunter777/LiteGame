using LiteSim.Combat.Events;
using LiteProtocol;
using LiteCodec.Events;
using LiteSim;
using Server.Features.Room.Kernel;
using Proto = LiteProtocol.Proto;
using LiteSim.Combat;


namespace Server.Features.Room.Hosting
{
    /// <summary>
    /// 向客户端发送公共战斗事件。
    /// </summary>
    public sealed class CombatEventPipeline
    {
        private readonly ICombatEventSource _source;
        private readonly IBroadcastSeat[] _seats;
        private System.Action<IBroadcastSeat, PacketType, Google.Protobuf.IMessage, DeliveryChannel> _sendTo;

        /// <summary>已下发批次数。</summary>
        public long Sent;

        /// <summary>因超预算被裁掉的事件条数（<b>不是</b>整批丢弃——是留下新的、弃掉最旧的）。</summary>
        public long Trimmed;

        /// <summary>整批被跳过次数（理论上为 0：窗口容量已按最贵记录推算过预算）。</summary>
        public long Skipped;

        /// <summary>本批原始条数（Ops 观测：正常稳态应远小于 <see cref="CombatEventWindow.Capacity"/>）。</summary>
        public int LastBatchCount;

        /// <summary>本批 proto 载荷字节数（Ops 观测：与 <see cref="WireBudget.ProtoPayload"/> 的余量）。</summary>
        public int LastBatchBytes;

        /// <param name="source">事件窗口（只读端口——房间内核与协议层之间唯一的共享形状）。</param>
        /// <param name="seats">席位视图（与 <see cref="SnapshotPipeline"/> 用同一份数组实例）。</param>
        public CombatEventPipeline(ICombatEventSource source, IBroadcastSeat[] seats,
            System.Action<IBroadcastSeat, PacketType, Google.Protobuf.IMessage, DeliveryChannel> sendTo = null)
        {
            _source = source;
            _seats = seats ?? throw new System.ArgumentNullException(nameof(seats));
            _sendTo = sendTo;
        }

        /// <summary>绑定公共战斗事件发送出口。</summary>
        public void BindSender(System.Action<IBroadcastSeat, PacketType, Google.Protobuf.IMessage, DeliveryChannel> sendTo)
            => _sendTo = sendTo;

        /// <summary>
        /// 到点下发：**每帧调一次**（在快照广播之后）。
        /// </summary>
        public void Publish(int frame, System.Func<int, bool> seatBroadcastable = null)
        {
            if (frame <= 0 || _seats.Length == 0) return;

            Proto.CombatEventBatch batch = CombatEventCodec.PackBatch(frame, _source, WireBudget.ProtoPayload, out int dropped);
            LastBatchCount = batch.Records.Count;
            LastBatchBytes = batch.CalculateSize();
            Trimmed += dropped;

            if (WireBudget.RequiresFallback(LastBatchBytes))
            {
                Skipped++;                                    // 单条就超预算：整批跳过并留痕（不静默）
                return;
            }

            for (int p = 0; p < _seats.Length; p++)
            {
                IBroadcastSeat seat = _seats[p];
                if (seat == null || seat.Disconnected) continue;
                if (seatBroadcastable != null && !seatBroadcastable(p)) continue;
                Sent++;
                _sendTo?.Invoke(seat, PacketType.CombatEvents, batch, DeliveryChannel.Unreliable);
            }
        }
    }
}
