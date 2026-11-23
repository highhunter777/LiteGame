using System;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Weapons;
using LiteSim.World;

namespace LiteGame.Battle.Session.Local.Logic.Contracts
{
    public delegate ILocalBattleSimulation LocalBattleSimulationFactory(SimWorldState initialState,
        SimMapData map, in CombatValues values, WeaponTable weapons, LocalBattleRequest request, long localEntityId);

    public interface ILocalBattleSimulation : IDisposable
    {
        /// <summary>The stable prediction state provided when the simulation was created.</summary>
        SimWorldState State { get; }

        /// <summary>Whether the client has received the authoritative end of the match.</summary>
        bool HasEnded { get; }

        void Tick(float deltaSeconds, in SimInputFrame intent, Action<SimWorldState> onFrame);
    }
}
