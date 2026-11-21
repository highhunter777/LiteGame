namespace Server.Apps.GameRoom.Monitor
{
    /// <summary>
    /// 运维（GM）动作种类——**只复用既有房间命令**（《云端GM通道专项设计》§3）。
    /// </summary>
    public enum GmActionKind
    {
        /// <summary>不等满员强制开局（走既有 <c>RoomCommand.StartEarly</c>，发起席位取 owner）。</summary>
        StartEarly = 0,

        /// <summary>运维终止房间（走既有 <c>RoomCommand.Shutdown(Operator)</c>——与进程排空同口径）。</summary>
        Abort = 1,

        /// <summary>踢席位（走既有 <c>RoomCommand.Disconnect</c> + 传输层断连）。</summary>
        Kick = 2,

        /// <summary>立即回灌待提交结算（<c>ServerHost.FlushSettlementOutbox</c>）。</summary>
        FlushSettlement = 3,

        /// <summary>设置房间 GM 规则位（联机测试房批；1 = 免死 / 2 = 无限弹药 / 0 = 关闭）。
        /// **只对测试房（带模板建、不进大厅）生效**——普通房一律拒绝，防"给正式局开挂"。</summary>
        SetRules = 4,
    }

    /// <summary>
    /// 一个已过鉴权的运维动作（纯数据）。由 HTTP 线程构造入队，**在权威循环内执行**
    /// （<c>ServerHost.Pump</c>）——HTTP 线程不得直接改权威状态。
    /// </summary>
    public readonly struct GmAction
    {
        public GmActionKind Kind { get; }

        /// <summary>目标房间号（<see cref="GmActionKind.FlushSettlement"/> 不使用）。</summary>
        public string RoomId { get; }

        /// <summary>目标席位（仅 <see cref="GmActionKind.Kick"/> 使用）。</summary>
        public int PlayerId { get; }

        /// <summary>规则位掩码（仅 <see cref="GmActionKind.SetRules"/> 使用：1 = 免死 / 2 = 无限弹药 / 0 = 关闭）。</summary>
        public int Flags { get; }

        private GmAction(GmActionKind kind, string roomId, int playerId, int flags)
        {
            Kind = kind;
            RoomId = roomId;
            PlayerId = playerId;
            Flags = flags;
        }

        public static GmAction StartEarly(string roomId) => new GmAction(GmActionKind.StartEarly, roomId, -1, 0);
        public static GmAction Abort(string roomId) => new GmAction(GmActionKind.Abort, roomId, -1, 0);
        public static GmAction Kick(string roomId, int playerId) => new GmAction(GmActionKind.Kick, roomId, playerId, 0);
        public static GmAction FlushSettlement() => new GmAction(GmActionKind.FlushSettlement, null, -1, 0);
        public static GmAction SetRules(string roomId, int flags) => new GmAction(GmActionKind.SetRules, roomId, -1, flags);
    }

    /// <summary>
    /// 运维动作未被 GM 暂存队列受理：前置条件不满足，或队列已满、已关闭。
    /// 判定不修改权威状态，不必进入权威循环。
    /// </summary>
    public readonly struct GmReject
    {
        public int Status { get; }
        public string Message { get; }

        private GmReject(int status, string message)
        {
            Status = status;
            Message = message;
        }

        public static GmReject NotFound(string message) => new GmReject(404, message);
        public static GmReject Conflict(string message) => new GmReject(409, message);
        public static GmReject BadRequest(string message) => new GmReject(400, message);
        public static GmReject Unavailable(string message) => new GmReject(503, message);
    }

}
