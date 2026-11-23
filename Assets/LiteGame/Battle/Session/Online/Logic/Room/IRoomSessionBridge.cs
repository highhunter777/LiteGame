namespace LiteGame.Battle.Session.Online.Logic.Room
{
    /// <summary>Battle 阶段装订和摘除候战会话的端口。</summary>
    public interface IRoomSessionBridge
    {
        /// <summary>替换旧会话。同一会话重复装订时保留当前绑定。</summary>
        void BindSession(IRoomSessionFace session);

        /// <summary>Battle 阶段收尾时摘除当前会话。</summary>
        void UnbindSession();
    }
}
