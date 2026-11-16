using UnityEngine;

namespace LiteGame.Bootstrap.Config
{
    /// <summary>产品启动与设置首启共用的帧率默认值。</summary>
    public static class StartupFrameRate
    {
        public const int Unlimited = 0;
        public const int MobileDefault = 60;

        public static int DefaultFor(bool isMobile) => isMobile ? MobileDefault : Unlimited;

        public static int ToAppTarget(int cap) => cap <= Unlimited ? -1 : cap;

        public static int ResolveTargetFrameRate(bool isMobilePlatform)
            => ToAppTarget(DefaultFor(isMobilePlatform));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyPlatformFrameRate()
        {
            Application.targetFrameRate = ResolveTargetFrameRate(Application.isMobilePlatform);
        }
    }
}
