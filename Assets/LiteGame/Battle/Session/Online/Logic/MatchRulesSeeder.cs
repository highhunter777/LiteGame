using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteSim.Match;


namespace LiteGame.Battle.Session.Online.Logic
{
    /// <summary>创建每局独有的规则持有件。</summary>
    public static class MatchRulesSeeder
    {
        /// <summary>为外部 Room 对局创建客户端规则。免死与无限弹药由权威消息更新。</summary>
        public static MatchTestRules SeedClient(IDevSession dev)
        {
            if (dev == null || !dev.IsDevelopmentBuild) return null;

            return new MatchTestRules
            {
                DamageOverride = dev.WeaponDamageOverride,
                RpmOverride = dev.WeaponRpmOverride,
            };
        }

        /// <summary>播种内服规则并复位宿主钩子。</summary>
        public static MatchTestRules Seed(bool testRoom, IDevSession dev = null)
        {
            MatchTestRules rules = SeedClient(dev);
            if (rules == null) return null;

            rules.NoDeath = testRoom && dev.NoDeath;
            rules.InfiniteAmmo = testRoom && dev.InfiniteAmmo;
            ILocalTestHooks hooks = dev.LocalTest ?? NullLocalTestHooks.Instance;
            hooks.Active = testRoom;
            hooks.BotFrozen = testRoom && dev.BotFrozen;
            hooks.BotInfiniteHp = testRoom && dev.BotInfiniteHp;
            hooks.TeleportDispatch = false;
            hooks.BotResetRequested = false;
            return rules;
        }
    }
}
