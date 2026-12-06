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
        WorldState State { get; }
        bool HasEnded { get; }
        void Tick(float deltaSeconds, in SimInputFrame intent, Action<WorldState> onFrame);
    }

    /// <summary>内服规则播种的宿主标记。</summary>
    public interface ILocalTestHooks
    {
        bool Active { get; set; }
        bool BotFrozen { get; set; }
        bool BotInfiniteHp { get; set; }
        bool BotResetRequested { get; set; }
        bool TeleportDispatch { get; set; }
    }

    /// <summary>产品级单人靶场训练控制契约（发布包保留；Dev 作弊面板可复用同一接口）。</summary>
    public interface IShootingRangeControl
    {
        int BotCount { get; }
        int MaxBots { get; }
        bool BotsCanFire { get; }
        bool InfiniteAmmo { get; }
        bool NoDeath { get; }

        bool SpawnBot();
        int ClearBots();
        void SetBotsCanFire(bool enabled);
        void SetInfiniteAmmo(bool enabled);
        void SetNoDeath(bool enabled);
        void RefillPlayer();
        void TriggerProtection(float seconds = 5f);
        void ResetRange();

        string GetSlotWeaponLabel(int weaponSlot) => string.Empty;
        void CycleSlotWeapon(int weaponSlot) { }
    }
}
