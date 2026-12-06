namespace Server.Features.Room.Kernel
{
    /// <summary>席位阶段（§9.2：PlayerSession 在重连窗口内保留）。</summary>
    public enum SeatPhase
    {
        /// <summary>已绑定活跃连接，输入/增量广播正常。</summary>
        Active = 0,
        /// <summary>连接已断、席位保留（重连窗口内可重绑；权威循环对该席位沿用空输入）。</summary>
        Disconnected,
        /// <summary>验票重绑后等待恢复确认，期间暂停向该席位广播增量。</summary>
        Restoring,
    }

    /// <summary>
    /// 玩家席位（§9.2 Connection 与 PlayerSession 分离的席位侧）：与传输连接解耦——连接断了席位仍在（重连窗口内）。
    /// </summary>
    public sealed class PlayerSession
    {
        /// <summary>房间内席位号（从 0 递增，与 Sim 输入槽/实体表下标一致——定容不移位）。</summary>
        public readonly int PlayerId;

        /// <summary>玩家实体 Id（StartMatch 分配；重连/重绑不变）。</summary>
        public long EntityId { get; private set; }

        public SeatPhase Phase { get; private set; }

        /// <summary>当前绑定的传输连接 Id（-1 = 未绑定，如已在重连窗口内等待）。</summary>
        public int ConnectionId { get; private set; } = -1;

        /// <summary>重绑代数（每次 Rebind 递增；用于拒绝旧连接的迟到命令——R1 重连批启用校验）。</summary>
        public int RebindGeneration { get; private set; }

        /// <summary>房主位（开房者 = 首个入座者；原房主离席时迁移，旧房主断线重连不夺回）。</summary>
        public bool IsOwner { get; private set; }

        /// <summary>进房票据锁定的局外初始主/副武器 id（-1 = 未指定，StartMatch 首次 Spawn 时一次性灌入）。</summary>
        public int InitialPrimaryWeaponId { get; }
        public int InitialSecondaryWeaponId { get; }

        public PlayerSession(int playerId, int connectionId, int initialPrimaryWeaponId = -1, int initialSecondaryWeaponId = -1)
        {
            PlayerId = playerId;
            ConnectionId = connectionId;
            Phase = SeatPhase.Active;
            InitialPrimaryWeaponId = initialPrimaryWeaponId;
            InitialSecondaryWeaponId = initialSecondaryWeaponId;
        }

        internal void SetOwner(bool isOwner) => IsOwner = isOwner;

        internal void AssignEntity(long entityId) => EntityId = entityId;

        internal void MarkDisconnected()
        {
            Phase = SeatPhase.Disconnected;
            ConnectionId = -1;
        }

        internal void Rebind(int newConnectionId)
        {
            ConnectionId = newConnectionId;
            Phase = SeatPhase.Restoring;
            RebindGeneration++;
        }

        internal bool TryCompleteRestore()
        {
            if (Phase != SeatPhase.Restoring) return false;
            Phase = SeatPhase.Active;
            return true;
        }
    }
}
