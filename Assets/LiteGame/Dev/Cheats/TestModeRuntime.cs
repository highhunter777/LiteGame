using LiteGame.Battle.Session.Local.Logic.Contracts;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using LiteGame.Dev.Diagnostics;
using LiteSim;
using LiteGame;


namespace LiteGame.Dev.Cheats
{
    /// <summary>
    /// 开发测试的运行时快照与控制桥。
    /// </summary>
    public sealed class TestModeRuntime : ILocalTestHooks
    {
        /// <summary>进程内唯一实例（开发面单所有者；后续批次可改为 DevSession 构造注入）。</summary>
        public static TestModeRuntime Current { get; } = new TestModeRuntime();

        /// <summary>当前是否处于本地测试模式（进入置位；退出/离场由 GM 面板或对局内退出请求清除）。</summary>
        public bool Active;

        // ---- 配置快照（进房时由 DevStartupConfig 启动配置写入；默认口径见 TestModeOptions.All）----。
        public bool LaserSight;              // 瞄准激光（仅内部调试，默认关）
        public bool DamageNumbers;           // 伤害数字（仅内部调试，默认关）
        public bool AutoHeadshot;            // 爆头自动验证（替换输入源自动打爆头；运行中可切）

        // 内服播种测试覆盖的状态。
        public bool NoDeath = true;
        public bool InfiniteAmmo;
        public bool BotFrozen;
        public bool BotInfiniteHp;
        public int BotCount = 1;
        private bool _localTestActive;
        private bool _localTestBotFrozen;
        private bool _localTestBotInfiniteHp;
        private bool _localTestBotResetRequested;
        private bool _localTestTeleportDispatch;

        public ILocalTestHooks LocalTest => this;

        /// <summary>爆头带试验覆写的**跨局待用值**（&lt; 0 = 不覆写）：GM 面板滑杆/爆头带调带工具在**无活动局**
        /// 时的写点——进房由 ProcedureBattle 种子进 <see cref="MatchTestRules"/>（有活动局时面板直写活动局实例
        /// 并同步本值，供下次进房延续）。不落盘、不进摘要（测试沙箱件）。</summary>
        public float HeadHitLineOverride = -1f;
        public float HeadshotRadiusOverride = -1f;

        /// <summary>武器试验覆写的**跨局待用值**（伤害 ≥ 0 / 射速 &gt; 0 生效）：调参面板在**无活动局**时的写点——
        /// 进房由 ProcedureBattle 种子进 <see cref="MatchTestRules"/>（有活动局时直写活动局实例并同步本值，
        /// 供下次进房延续）。不落盘、不进摘要（测试沙箱件）。</summary>
        public int WeaponDamageOverride = -1;
        public int WeaponRpmOverride = -1;

        /// <summary>客户端纯可视化调试开关实例（只读渲染，与作弊/规则覆写解耦）。</summary>
        public readonly VisualDebugSettings VisualDebug = new VisualDebugSettings();

        /// <summary>兼容旧启动配置读写的属性桥，单源落在 <see cref="VisualDebug"/>。</summary>
        public bool DrawHeadshotDebug
        {
            get => VisualDebug.DrawHitboxCapsules;
            set => VisualDebug.DrawHitboxCapsules = value;
        }

        // ---- 请求桥（编辑器面板/热键 → 运行时；一次性语义经类型化读写对编译期强制——根治审计中债）----。
        private bool _enterRequested;        // 主菜单消费并读取本地测试配置。
        private bool _exitRequested;          // 退出本地测试模式（对局内 = 请求离场并关模式；主菜单 = 只关模式）
        private bool _teleportRequested;

        /// <summary>请求进入本地测试模式（写侧：开发控制台 / GM 面板）。</summary>
        public void RequestEnter() => _enterRequested = true;

        /// <summary>请求退出本地测试模式（写侧：GM 面板；对局内=离场并关模式，主菜单=只关模式）。</summary>
        public void RequestExit() => _exitRequested = true;

        /// <summary>置位一次性传送请求。</summary>
        public void RequestTeleport() => _teleportRequested = true;

        /// <summary>消费进入请求（读即清——一次性语义由本方法强制：忘清零/二次消费皆不可能）。</summary>
        public bool TakeEnterRequest() { bool v = _enterRequested; _enterRequested = false; return v; }

        /// <summary>消费退出请求（读即清；主菜单与对局两流程各持一次 Take，流程态互斥 ⇒ 恰一者见 true）。</summary>
        public bool TakeExitRequest() { bool v = _exitRequested; _exitRequested = false; return v; }

        /// <summary>消费传送请求（读即清——消费即移交派发权）。</summary>
        public bool TakeTeleportRequest() { bool v = _teleportRequested; _teleportRequested = false; return v; }

        /// <summary>恢复完整选项表的默认值和默认假人数量。</summary>
        public void ApplyDefaults()
        {
            TestModeOptions.ApplyDefaults();
            BotCount = 1;                     // 数量项不在开关表（int），随默认口径单独落
        }

        bool ILocalTestHooks.Active { get => _localTestActive; set => _localTestActive = value; }
        bool ILocalTestHooks.BotFrozen { get => _localTestBotFrozen; set => _localTestBotFrozen = value; }
        bool ILocalTestHooks.BotInfiniteHp { get => _localTestBotInfiniteHp; set => _localTestBotInfiniteHp = value; }
        bool ILocalTestHooks.BotResetRequested { get => _localTestBotResetRequested; set => _localTestBotResetRequested = value; }
        bool ILocalTestHooks.TeleportDispatch { get => _localTestTeleportDispatch; set => _localTestTeleportDispatch = value; }
    }
}
#endif
