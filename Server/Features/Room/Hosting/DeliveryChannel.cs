namespace Server.Features.Room.Hosting
{
    /// <summary>出站广播与事件下发投递通道语义（替代裸 <c>bool reliable</c> 参数）。</summary>
    public enum DeliveryChannel
    {
        Unreliable = 0,
        Reliable = 1,
    }
}
