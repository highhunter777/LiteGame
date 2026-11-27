#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System.Globalization;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteSim.Config;
using UnityEngine;

using LiteGame.Dev.Cheats;

namespace LiteGame.Dev.LocalTest
{
    [CreateAssetMenu(menuName = "LiteGame/Dev/Local Test Config")]
    public sealed class DevLocalTestConfig : ScriptableObject
    {
        public int MapId = MapTableProjection.TrainingMapId;
        public LocalBattleRule Rule = LocalBattleRule.ShootingRange;
        public string Seed = "1";

        public static LocalBattleRule DefaultRuleForMap(int mapId)
            => mapId == MapTableProjection.TrainingMapId ? LocalBattleRule.ShootingRange : LocalBattleRule.Standard;

        internal bool TryBuildRequest(DevLocalCheatConfig cheats, out LocalBattleRequest request, out string error)
        {
            request = default;
            if (MapId <= 0 || Rule != DefaultRuleForMap(MapId))
            {
                error = "本地测试地图和规则不匹配。";
                return false;
            }
            if (!ulong.TryParse(Seed, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
            {
                error = "随机种子须为 0 到 18446744073709551615 的十进制整数。";
                return false;
            }

            request = new LocalBattleRequest(MapId, Rule, seed,
                cheats != null && cheats.NoDeath, cheats != null && cheats.InfiniteAmmo, useDevLoopback: true);
            error = null;
            return true;
        }
    }
}
#endif
