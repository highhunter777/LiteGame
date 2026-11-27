namespace LiteProtocol.MetaWire.Login
{
    /// <summary>游客登录请求：<c>{ requestId, deviceId, inviteCode? }</c>。</summary>
    public sealed class GuestLoginRequest
    {
        public string RequestId { get; set; }
        public string DeviceId { get; set; }
        public string InviteCode { get; set; }
    }

    /// <summary>游客登录响应：<c>{ accountId, accessToken, tokenType, expiresAtMs }</c>。
    /// 令牌对客户端不透明（只透传）；`tokenType` 恒定 "Bearer"。</summary>
    public sealed class GuestLoginInfo
    {
        public string AccountId { get; set; }
        public string AccessToken { get; set; }
        public string TokenType { get; set; }
        public long ExpiresAtMs { get; set; }
    }
}
