using System;

namespace Server.Apps.GameRoom.Monitor
{
    /// <summary>
    /// 运维（GM）动作种类——只复用既有房间命令（《云端GM通道专项设计》§3）。
    /// </summary>
    public enum GMActionKind
    {
        /// <summary>不等满员强制开局（走既有 <c>RoomCommand.StartEarly</c>，发起席位取 owner）。</summary>
        StartEarly = 0,

        /// <summary>运维终止房间（走既有 <c>RoomCommand.Shutdown(Operator)</c>——与进程排空同口径）。</summary>
        Abort = 1,

        /// <summary>踢席位（走既有 <c>RoomCommand.Disconnect</c> + 传输层断连）。</summary>
        Kick = 2,

        /// <summary>立即回灌待提交结算（<c>GameRoomHost.FlushSettlementOutbox</c>）。</summary>
        FlushSettlement = 3,

        /// <summary>设置房间 GM 规则位（1 = 免死 / 2 = 无限弹药 / 0 = 关闭；只对测试房生效）。</summary>
        SetRules = 4,
    }

    /// <summary>
    /// 一个已过鉴权的运维动作（纯数据）。由 HTTP 线程构造入队，在权威循环内执行（<c>GameRoomHost.Pump</c>）。
    /// </summary>
    public readonly struct GMAction
    {
        public GMActionKind Kind { get; }

        /// <summary>目标房间号（<see cref="GMActionKind.FlushSettlement"/> 不使用）。</summary>
        public string RoomId { get; }

        /// <summary>目标席位（仅 <see cref="GMActionKind.Kick"/> 使用）。</summary>
        public int PlayerId { get; }

        /// <summary>规则位掩码（仅 <see cref="GMActionKind.SetRules"/> 使用：1 = 免死 / 2 = 无限弹药 / 0 = 关闭）。</summary>
        public int Flags { get; }

        private GMAction(GMActionKind kind, string roomId, int playerId, int flags)
        {
            Kind = kind;
            RoomId = roomId;
            PlayerId = playerId;
            Flags = flags;
        }

        public static GMAction StartEarly(string roomId) => new GMAction(GMActionKind.StartEarly, roomId, -1, 0);
        public static GMAction Abort(string roomId) => new GMAction(GMActionKind.Abort, roomId, -1, 0);
        public static GMAction Kick(string roomId, int playerId) => new GMAction(GMActionKind.Kick, roomId, playerId, 0);
        public static GMAction FlushSettlement() => new GMAction(GMActionKind.FlushSettlement, null, -1, 0);
        public static GMAction SetRules(string roomId, int flags) => new GMAction(GMActionKind.SetRules, roomId, -1, flags);
    }

    /// <summary>
    /// 运维动作未被 GM 暂存队列受理：前置条件不满足，或队列已满、已关闭。
    /// </summary>
    public readonly struct GMReject
    {
        public int Status { get; }
        public string Message { get; }

        private GMReject(int status, string message)
        {
            Status = status;
            Message = message;
        }

        public static GMReject NotFound(string message) => new GMReject(404, message);
        public static GMReject Conflict(string message) => new GMReject(409, message);
        public static GMReject BadRequest(string message) => new GMReject(400, message);
        public static GMReject Unavailable(string message) => new GMReject(503, message);
    }
}
