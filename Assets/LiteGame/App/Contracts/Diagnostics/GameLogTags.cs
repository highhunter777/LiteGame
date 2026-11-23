using LiteFramework.Core.Logging;

namespace LiteGame.App.Contracts.Diagnostics
{
    public static class GameLogTags
    {
        public static readonly LogTag Battle = new LogTag("Battle");
        public static readonly LogTag Meta = new LogTag("Meta");
        public static readonly LogTag Camera = new LogTag("Camera");
        public static readonly LogTag Config = new LogTag("Config");
        public static readonly LogTag DevReload = new LogTag("DevReload");
        public static readonly LogTag LText = new LogTag("LText");
        public static readonly LogTag Patch = new LogTag("Patch");
        public static readonly LogTag Scheduler = new LogTag("Scheduler");
        public static readonly LogTag Smoke = new LogTag("Smoke");
        public static readonly LogTag View = new LogTag("View");
        public static readonly LogTag WidgetCheck = new LogTag("WidgetCheck");
        public static readonly LogTag Workbench = new LogTag("Workbench");
    }
}
