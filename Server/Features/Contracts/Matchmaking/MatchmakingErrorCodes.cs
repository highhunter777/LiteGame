namespace Server.Features.Contracts.Matchmaking
{
    /// <summary>
    /// 匹配与小队稳定错误码与消息键（单源归 Contracts）。
    /// </summary>
    public static class MatchmakingErrorCodes
    {
        public const string InvalidRequest = "matchmaking.invalid-request";
        public const string Disabled = "matchmaking.disabled";
        public const string NotFound = "matchmaking.not-found";
        public const string PartyFull = "matchmaking.party-full";
        public const string NotLeader = "matchmaking.not-leader";
        public const string AlreadyInQueue = "matchmaking.already-in-queue";
        public const string QueueFull = "matchmaking.queue-full";
        public const string NoCapacity = "matchmaking.no-capacity";

        public const string MessageKeyInvalidRequest = "meta.matchmaking.invalid-request";
        public const string MessageKeyUnavailable = "meta.matchmaking.unavailable";
        public const string MessageKeyNotFound = "meta.matchmaking.not-found";
        public const string MessageKeyPartyFull = "meta.matchmaking.party-full";
        public const string MessageKeyNotLeader = "meta.matchmaking.not-leader";
        public const string MessageKeyAlreadyInQueue = "meta.matchmaking.already-in-queue";
    }
}
