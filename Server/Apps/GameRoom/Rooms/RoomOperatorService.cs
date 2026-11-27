using System;
using LiteSim.Match;
using Server.Apps.GameRoom.Monitor;
using Server.Features.Logging;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;

namespace Server.Apps.GameRoom.Rooms
{
    internal sealed class RoomOperatorService
    {
        internal interface IExecution
        {
            bool IsDisposed { get; }
            long NowMs { get; }
            bool TryPost(RoomAddress address, in RoomControlEnvelope envelope);
            void Submit(RoomInstance room, in RoomCommand command);
            void Disconnect(int connectionId);
            int FlushSettlement();
        }

        private readonly RoomRegistry _registry;
        private readonly RoomControlRouter _controlRouter;
        private readonly Ops _ops;
        private readonly RoomOperatorQueue _queue;
        private readonly IExecution _execution;

        public RoomOperatorService(RoomRegistry registry, RoomControlRouter controlRouter, Ops ops,
            int capacity, IExecution execution)
        {
            _registry = registry;
            _controlRouter = controlRouter;
            _ops = ops;
            _queue = new RoomOperatorQueue(capacity);
            _execution = execution;
        }

        // HTTP callers validate published facts; only the host loop executes accepted work.
        public GMReject? Submit(in GMAction action)
        {
            if (_queue.IsClosed) return RejectGmAdmission(RoomOperatorQueue.Admission.Closed);

            if (action.Kind == GMActionKind.FlushSettlement)
                return TryEnqueueGm(action, null);

            // 联机测试房批：客户端不知道房号（大厅看不到测试房）——rules 允许省略 room，
            // 服务端在**唯一**在册测试房上生效；0 个或多个一律拒绝（不猜）。
            GMAction resolved = action;
            RoomInstance room;
            if (action.Kind == GMActionKind.SetRules && string.IsNullOrEmpty(action.RoomId))
            {
                room = null;
                foreach (RoomInstance candidate in _registry.SnapshotArray())
                {
                    if (!candidate.IsHidden || candidate.Observation.Closed) continue;
                    if (room != null)
                        return GMReject.Conflict("存在多个测试房——请在请求里用 room 指定");
                    room = candidate;
                }
                if (room == null) return GMReject.Conflict("当前没有在册测试房（带模板建的房）");
                resolved = GMAction.SetRules(room.RoomId, action.Flags);
            }
            else
            {
                if (string.IsNullOrEmpty(action.RoomId)) return GMReject.BadRequest("缺 room 字段");
                _registry.TryGetInstance(action.RoomId, out room);
            }

            RoomObservation observation = room == null ? default : room.Observation;
            if (room == null || observation.Closed)
                return GMReject.NotFound("房间不存在（roomId 无效或已销毁）");

            if (resolved.Kind == GMActionKind.StartEarly && !observation.HasOwner)
                return GMReject.Conflict("房间无 owner——先有人入座才能开局（owner = 首个入座者）");
            if (resolved.Kind == GMActionKind.Kick && !observation.HasKickableSeat(resolved.PlayerId))
                return GMReject.NotFound("席位不存在（player 无效、不在本房或已离场）");
            // 联机测试房批：GM 规则只对测试房（带模板建、不进大厅）开放——普通房一律拒，防"给正式局开挂"
            if (resolved.Kind == GMActionKind.SetRules && !room.IsHidden)
                return GMReject.Conflict("只允许对测试房（带模板建的房）设置 GM 规则");
            if (resolved.Kind == GMActionKind.SetRules && (resolved.Flags & ~(MatchTestRules.FlagNoDeath | MatchTestRules.FlagInfiniteAmmo)) != 0)
                return GMReject.BadRequest("未知规则位（允许 1 = 免死 / 2 = 无限弹药）");

            return TryEnqueueGm(resolved, room.Address);
        }

        private GMReject? TryEnqueueGm(in GMAction action, RoomAddress address)
        {
            RoomOperatorQueue.Admission admission = _queue.TryEnqueue(action, address);
            return admission == RoomOperatorQueue.Admission.Accepted ? null : RejectGmAdmission(admission);
        }

        private GMReject RejectGmAdmission(RoomOperatorQueue.Admission admission)
        {
            switch (admission)
            {
                case RoomOperatorQueue.Admission.Full:
                    _ops.NoteGmQueueFull();
                    return GMReject.Unavailable("运维队列已满");
                case RoomOperatorQueue.Admission.Closed:
                    _ops.NoteGmQueueClosed();
                    return GMReject.Unavailable("运维队列已关闭");
                default:
                    throw new ArgumentOutOfRangeException(nameof(admission));
            }
        }

        /// <summary>待执行的运维动作数（观测/测试用）。</summary>
        public int Pending => _queue.Pending;
        public int Outstanding => _queue.Outstanding;

        public void StopAccepting() => _queue.Complete();

        public void DiscardPending()
        {
            int abandoned = _queue.Complete(discardPending: true);
            if (abandoned != 0) _ops.NoteGmActionsNotForwarded(abandoned);
        }

        public void Flush()
        {
            var actions = _queue.TakeAll();
            if (actions.Length == 0) return;
            try
            {
                for (int i = 0; i < actions.Length; i++)
                    ExecuteGMAction(actions[i].Action, actions[i].Address);
            }
            finally
            {
                _queue.FinishBatch(actions.Length);
            }
        }

        private void ExecuteGMAction(in GMAction action, RoomAddress address)
        {
            if (_execution.IsDisposed)
            {
                _ops.NoteGmActionsNotForwarded();
                return;
            }

            if (action.Kind == GMActionKind.FlushSettlement)
            {
                HostLog.Raw($"[GM] 执行：settle-flush 待提交={_execution.FlushSettlement()}");
                return;
            }

            if (!_controlRouter.TryResolve(address, out RoomInstance room) || room.Observation.Closed)
            {
                _ops.NoteGmActionsNotForwarded();
                HostLog.Raw($"[GM] 跳过：房间已不存在 room={action.RoomId}");
                return;
            }

            if (room.WorkerExecution)
            {
                bool accepted = _execution.TryPost(address, RoomControlEnvelope.ForOperator(action, _execution.NowMs));
                if (!accepted) _ops.NoteGmActionsNotForwarded();
                HostLog.Raw($"[GM] {(accepted ? "投递" : "投递失败")}：{action.Kind} room={action.RoomId}");
                return;
            }

            switch (action.Kind)
            {
                case GMActionKind.StartEarly:
                    // 内核校验"发起席位必须是 owner"——GM 不做旁路，取真实 owner 席位代发
                    int owner = room.FindOwner();
                    if (owner < 0)
                    {
                        _ops.NoteGmActionsNotForwarded();
                        HostLog.Raw($"[GM] 跳过：无 owner room={action.RoomId}");
                        return;
                    }
                    _execution.Submit(room, RoomCommand.StartEarly(owner));
                    HostLog.Raw($"[GM] 执行：start room={action.RoomId} owner={owner}");
                    return;

                case GMActionKind.Abort:
                    // 与进程排空同口径（Operator）——不是"无痕清房"：要走完既有 Finishing/Settling。
                    // 不留战绩地清场应改踢全部席位（AllPlayersLeft 路径），见专项设计 §5。
                    _execution.Submit(room, RoomCommand.Shutdown(ShutdownReason.Operator));
                    HostLog.Raw($"[GM] 执行：abort room={action.RoomId}");
                    return;

                case GMActionKind.Kick:
                {
                    int playerId = action.PlayerId;
                    Session session = (uint)playerId < (uint)room.Seats.Length ? room.Seats[playerId] : null;
                    if (session == null || session.Disconnected)
                    {
                        _ops.NoteGmActionsNotForwarded();
                        HostLog.Raw($"[GM] 跳过：席位不存在 room={action.RoomId} player={action.PlayerId}");
                        return;
                    }
                    _execution.Submit(room, RoomCommand.Disconnect(session.ConnectionId));
                    _execution.Disconnect(session.ConnectionId);
                    HostLog.Raw($"[GM] 执行：kick room={action.RoomId} player={action.PlayerId} conn={session.ConnectionId}");
                    return;
                }

                case GMActionKind.SetRules:
                    // 规则位随下一份快照全量下发，客户端据此同值预测（免死不再"掉血回弹"）。
                    // 宿主 owner 形态：宿主就是执行者，权威循环内直接替换规则引用。
                    room.Runtime.SetTestRules(action.Flags == 0 ? null : MatchTestRules.FromFlags(action.Flags));
                    HostLog.Raw($"[GM] 执行：rules room={action.RoomId} flags={action.Flags}");
                    return;
            }
        }
    }
}
