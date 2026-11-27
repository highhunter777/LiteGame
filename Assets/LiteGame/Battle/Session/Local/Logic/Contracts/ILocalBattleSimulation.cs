using System;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Weapon;
using LiteSim.World;

namespace LiteGame.Battle.Session.Local.Logic.Contracts
{
    public delegate ILocalBattleSimulation LocalBattleSimulationFactory(WorldState initialState,
        MapData map, in CombatConfig values, WeaponCatalog weapons, LocalBattleRequest request, long localEntityId);

    public interface ILocalBattleSimulation : IDisposable
    {
        /// <summary>The stable prediction state provided when the simulation was created.</summary>
        WorldState State { get; }

        /// <summary>Whether the client has received the authoritative end of the match.</summary>
        bool HasEnded { get; }

        void Tick(float deltaSeconds, in SimInputFrame intent, Action<WorldState> onFrame);
    }
}
