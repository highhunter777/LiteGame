using System;
using Server.Apps.GameRoom.Monitor;
using Server.Features.Diagnostics;
using Server.Features.Logging;
using Server.Features.Room.Kernel;

namespace Server.Apps.GameRoom.Rooms
{
    // The host owner is the only caller that adds or removes rooms.
    internal sealed class RoomLifecycle
    {
        private readonly RoomRegistry _registry;
        private readonly GameRoomConfig _config;
        private readonly Ops _ops;
        private readonly RoomDiagnosticsService _diagnostics;
        private readonly Func<RoomConfig, bool, bool, RoomInstance> _createRoom;
        private readonly Func<RoomInstance, bool> _prepareTerminalOutput;
        private readonly Action<string> _revokeTickets;

        public RoomLifecycle(RoomRegistry registry, GameRoomConfig config, Ops ops, RoomDiagnosticsService diagnostics,
            Func<RoomConfig, bool, bool, RoomInstance> createRoom, Func<RoomInstance, bool> prepareTerminalOutput,
            Action<string> revokeTickets)
        {
            _registry = registry;
            _config = config;
            _ops = ops;
            _diagnostics = diagnostics;
            _createRoom = createRoom;
            _prepareTerminalOutput = prepareTerminalOutput;
            _revokeTickets = revokeTickets;
        }

        public RoomInstance OpenRoom(string roomId, int requestedMapId, int requestedExpectedPlayers,
            string templateId = null, bool autoStartWhenFull = false)
        {
            if (string.IsNullOrEmpty(roomId)) return null;
            if (_registry.TryGetInstance(roomId, out RoomInstance existing)) return existing;

            // 单房间兼容形态：只认预置房间，不动态建房（容量 1 由构造路径保证）
            if (_config == null) return null;
            if (_registry.AtCapacity)
            {
                _ops.NoteRoomRejectedAtCapacity();
                return null;
            }

            // 联机测试房批：票据指定的模板必须存在——否则拒绝建房（不静默回落 default）
            if (!string.IsNullOrEmpty(templateId) && !_config.HasTemplate(templateId))
            {
                HostLog.Warn("Room", $"建房被拒 room={roomId}: 模板不存在 {templateId}");
                return null;
            }

            try
            {
                // 空模板参数 → 配置的 default_template；非空（测试房）→ 按票据盖章的模板
                RoomConfig cfg = _config.BuildRoomConfig(templateId, roomId, requestedMapId, requestedExpectedPlayers);
                cfg.AutoStartWhenFull = autoStartWhenFull;
                // **内核构造也在 try 内**（P0-2）：此前 try 只包配置解析，AddRoom → RoomRuntime 构造抛出的异常会一路窜上权威循环线程（现成触发源：expected_players 超过内核容量， 现两侧已同源校验；此处是不依赖上游校验的兜底）。
                return AddRoom(cfg, dynamic: true, isHidden: !string.IsNullOrEmpty(templateId));
            }
            catch (Exception ex)
            {
                // 配置/构造错误不炸宿主：拒绝该房号并计数（§429 范围校验在装载期已挡掉大部分，此处兜底）
                _ops.NoteRoomRejectedBadConfig();
                HostLog.Warn("Room", $"建房被拒 room={roomId}: {ex.Message}");
                return null;
            }
        }

        public RoomInstance AddRoom(RoomConfig config, bool dynamic = false, bool isHidden = false)
        {
            RoomInstance room = _createRoom(config, dynamic, isHidden);
            _registry.Add(room);
            return room;
        }

        /// <summary>
        /// 只移除刚刚预留且尚未形成席位的空房间。
        /// </summary>
        public bool RemoveEmptyRoom(RoomInstance room)
        {
            if (room == null || !room.IsDynamic || room.HasPendingWork || room.PendingControlOutputs != null || room.Observation.Started
                || room.Observation.AllocatedSeats != 0 || room.Mailbox.Count != 0)
                return false;
            for (int i = 0; i < room.Seats.Length; i++)
                if (room.Seats[i] != null) return false;
            if (!_registry.IsRegistered(room)) return false;
            room.Mailbox.Complete();
            _revokeTickets(room.RoomId);
            _registry.Remove(room);
            return true;
        }

        /// <summary>
        /// 终态房间销毁（《商业级通用服务端框架总设计》§42"drain 与房间销毁后清理归 R2"）。
        /// </summary>
        public bool TryDestroyTerminalRoom(RoomInstance room)
        {
            if (room == null || !room.Observation.Closed) return false;

            // Worker 执行形态的销毁前提是房间**静默**：Worker 无在途驱动、无待驱动工作项、 三条 lane 全空。
            if (room.WorkerExecution && (room.HasPendingWork || !_prepareTerminalOutput(room)))
                return false;

            if (!_registry.IsRegistered(room))
                return false;   // 已被移除或已重建：不是本实例

            // In worker mode the owner has already sealed and queued the record.
            if (!room.WorkerExecution) room.EnqueueTerminalRecord(_diagnostics);

            for (int p = 0; p < room.Seats.Length; p++)
                RoomSeatBindings.Release(room, p);

            _revokeTickets(room.RoomId);
            _registry.Remove(room);
            room.Mailbox.Complete();
            while (room.Mailbox.TryDequeue(out _)) { }   // 残余控制/输入/出站消息随房间终态丢弃
            _ops.NoteRoomDestroyed();
            HostLog.Info("Room", $"终态房间已销毁：{room.RoomId}（在册 {_registry.Count}/{_config?.MaxRooms ?? 1}）");
            return true;
        }
    }
}
