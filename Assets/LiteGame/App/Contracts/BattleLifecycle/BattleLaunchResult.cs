namespace LiteGame.App.Contracts.BattleLifecycle
{
    /// <summary>The assigned room ID after queueing, or a stable failure reason and diagnostic detail.</summary>
    public readonly struct BattleLaunchResult
    {
        public readonly bool Ok;
        public readonly string RoomId;
        public readonly string Reason;
        public readonly string Detail;

        private BattleLaunchResult(bool ok, string roomId, string reason, string detail)
        {
            Ok = ok;
            RoomId = roomId;
            Reason = reason;
            Detail = detail;
        }

        public static BattleLaunchResult Success(string roomId)
            => new BattleLaunchResult(true, roomId, null, null);

        public static BattleLaunchResult Fail(string reason, string detail = null)
            => new BattleLaunchResult(false, null, reason, detail);
    }
}
