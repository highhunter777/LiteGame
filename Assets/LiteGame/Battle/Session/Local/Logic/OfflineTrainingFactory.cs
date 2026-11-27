using LiteGame.Battle.World.Map.Logic.Contracts;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Logic;
using System;
using LiteFramework.Core.Scope;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteSim.Combat.Config;
using LiteSim.Match;
using LiteSim.Weapon;

namespace LiteGame.Battle.Session.Local.Logic
{
    public sealed class OfflineTrainingFactory
    {
        private readonly ClientScope _root;
        private readonly IMapProvider _maps;
        private readonly CombatConfig _values;
        private readonly WeaponCatalog _weapons;
        private readonly MatchRules _standardRules;
        private readonly LocalBattleSimulationFactory _devSimulation;

        public OfflineTrainingFactory(ClientScope root, IMapProvider maps, CombatConfig values, WeaponCatalog weapons,
            MatchRules standardRules, LocalBattleSimulationFactory devSimulation = null)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _maps = maps ?? throw new ArgumentNullException(nameof(maps));
            _values = values;
            _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
            _standardRules = standardRules;
            _devSimulation = devSimulation;
        }

        public OfflineTrainingSession Create(LocalBattleRequest request)
        {
            LocalBattleSimulationFactory simulation = request.UseDevLoopback
                ? _devSimulation ?? throw new InvalidOperationException("开发回环未装配")
                : null;
            MatchRules? matchRules = request.Rule switch
            {
                LocalBattleRule.ShootingRange => GameModeCatalog.Training.Rules,
                LocalBattleRule.Standard => _standardRules,
                _ => throw new ArgumentOutOfRangeException(nameof(request), request.Rule, "Unknown local battle rule."),
            };
            var map = _maps.GetMap(request.MapId);
            ClientScope scope = _root.CreateChild("LocalBattle");
            try
            {
                return new OfflineTrainingSession(scope, map, _values, _weapons, request, matchRules, simulation);
            }
            catch (Exception failure)
            {
                var cleanup = new BattleCleanup(failure);
                cleanup.Try(scope.Dispose, nameof(ClientScope));
                cleanup.AttachDiagnostics();
                throw;
            }
        }
    }
}
