using LiteGame.Battle.Session.Local.Logic.Contracts;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Startup.Development;
using LiteSim.Match;

using LiteGame.Dev.Cheats;

namespace LiteGame.Dev.LocalTest
{
    /// <summary>
    /// 开发会话端口实现（适配器）：转发 TestModeRuntime 快照。
    /// </summary>
    public sealed class DevSession
    {
        private MatchTestRules _matchRules;
        private readonly TestModeRuntime _runtime;
        private readonly DevStartupConfig _startup;

        public DevSession(DevStartupConfig startup = null, TestModeRuntime runtime = null)
        {
            _startup = startup;
            _runtime = runtime ?? TestModeRuntime.Current;
            if (_startup == null || !_startup.DirectToTraining) return;

            DirectToTrainingEnabled = _startup.TryBuildLocalRequest(out _, out string error);
            if (!DirectToTrainingEnabled) Log.Warning(error);
        }

        public bool Active => _runtime.Active;
        public void SetActive(bool active) => _runtime.Active = active;
        public bool IsDevelopmentBuild => true;
        public bool DirectToTrainingEnabled { get; }

        public void ApplyEnterDefaults()
        {
            if (_startup == null)
            {
                foreach (TestModeOptions.Info option in TestModeOptions.Client)
                    TestModeOptions.Set(option.Id, option.Default);
                return;
            }

            _runtime.LaserSight = _startup.LaserSight;
            _runtime.DamageNumbers = _startup.DamageNumbers;
            _runtime.AutoHeadshot = _startup.AutoHeadshot;
            _runtime.DrawHeadshotDebug = _startup.DrawHeadshotDebug;
        }
        public bool NoDeath => _runtime.NoDeath;
        public bool InfiniteAmmo => _runtime.InfiniteAmmo;
        public bool LaserSight => _runtime.LaserSight;
        public bool DamageNumbers => _runtime.DamageNumbers;
        public bool AutoHeadshot => _runtime.AutoHeadshot;
        public bool BotFrozen => _runtime.BotFrozen;
        public bool BotInfiniteHp => _runtime.BotInfiniteHp;
        public float HeadHitLineOverride => _runtime.HeadHitLineOverride;
        public float HeadshotRadiusOverride => _runtime.HeadshotRadiusOverride;
        public int WeaponDamageOverride => _runtime.WeaponDamageOverride;
        public int WeaponRpmOverride => _runtime.WeaponRpmOverride;
        public bool DrawHeadshotDebug => _runtime.DrawHeadshotDebug;

        /// <summary>当前对局规则持有件（对局会话绑定；null = 无对局）。</summary>
        public MatchTestRules MatchRules => _matchRules;

        public ILocalTestHooks LocalTest => _runtime.LocalTest;

        public void AttachMatchRules(MatchTestRules rules) => _matchRules = rules;

        public void DetachMatchRules(MatchTestRules rules)
        {
            if (ReferenceEquals(_matchRules, rules)) _matchRules = null;
        }

        public void RequestEnter() => _runtime.RequestEnter();
        public void RequestExit() => _runtime.RequestExit();

        public bool TakeEnterRequest(out LocalBattleRequest request)
        {
            request = default;
            if (!_runtime.TakeEnterRequest()) return false;
            if (_startup == null)
            {
                Log.Warning("本地测试会话缺少 Boot 宿主上的 DevStartupConfig。");
                return false;
            }

            if (_startup.TryBuildLocalRequest(out request, out string error))
                return true;

            Log.Warning(error);
            return false;
        }

        public bool TakeExitRequest() => _runtime.TakeExitRequest();
    }
}
#endif
