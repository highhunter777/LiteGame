using System;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Map;
using LiteGame.Modules.Config;
using LiteSim.Combat.Config;
using LiteSim.Weapons;

namespace LiteGame.Battle.Session.Runtime
{
    public sealed class OfflineTrainingFactory
    {
        private readonly ClientScope _root;
        private readonly IMapProvider _maps;
        private readonly CombatValues _values;
        private readonly WeaponTable _weapons;

        public OfflineTrainingFactory(ClientScope root, IMapProvider maps, CombatValues values, WeaponTable weapons)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _maps = maps ?? throw new ArgumentNullException(nameof(maps));
            _values = values;
            _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
        }

        internal OfflineTrainingSession Create()
        {
            var map = _maps.GetMap(MapTableProjection.TrainingMapId);
            ClientScope scope = _root.CreateChild("OfflineTraining");
            try
            {
                return new OfflineTrainingSession(scope, map, _values, _weapons);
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
