using System;

namespace LiteFramework.Services.Animation.Channel
{
    public enum AnimationChannelMask
    {
        None = 0,
        Base = 1 << 0,
        Overlay = 1 << 1,
        Override = 1 << 2,
    }
}
