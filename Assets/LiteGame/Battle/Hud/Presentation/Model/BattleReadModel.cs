using LiteGame.Battle.Combat.Characters.Logic;
using System;
using LiteFramework;
using LiteSim;
using LiteSim.Weapon;
using LiteGame;

using LiteSim.Pipeline;
using LiteSim.World;


namespace LiteGame.Battle.Hud.Presentation.Model
{
    /// <summary>
    /// 对局只读事实端口的实现（适配器）：把 WorldState 的槽位/武器数组翻译成 IBattleReadModel 事实——本类是**唯一**把 Sim 布局暴露给表现层驱动的翻译点。
    /// </summary>
    public sealed class BattleReadModel : IBattleReadModel
    {
        private readonly Func<WorldState> _stateOf;
        private readonly Func<long> _localEntityId;
        private readonly Func<bool> _isLocalDead;
        private readonly WeaponCatalog _weapons;
        private readonly long[] _ids;
        private readonly int[] _kills;
        private int _count;

        /// <param name="isLocalDead">本地阵亡判据（表现侧锁存；null = 不提供复活事实）。</param>
        public BattleReadModel(Func<WorldState> stateOf, Func<long> localEntityId, Func<bool> isLocalDead = null, WeaponCatalog weapons = null)
        {
            _stateOf = stateOf ?? throw new ArgumentNullException(nameof(stateOf));
            _localEntityId = localEntityId ?? throw new ArgumentNullException(nameof(localEntityId));
            _isLocalDead = isLocalDead;
            _weapons = weapons;
            _ids = new long[SimConstants.MaxEntities];
            _kills = new int[SimConstants.MaxEntities];
        }

        public int Frame => _stateOf()?.Frame ?? 0;

        public long LocalEntityId => _localEntityId();

        public int TeamMode => _stateOf()?.Match.Team ?? 0;

        public int TeamScore => _stateOf()?.Match.Score ?? 0;

        public string DisplayName(long entityId)
        {
            WorldState state = _stateOf();
            return state != null ? PlayerIdentity.PlaceholderName(state, entityId) : string.Empty;
        }

        public bool TryGetLocalPlayer(out BattleLocalPlayerFacts local)
        {
            local = default;
            WorldState state = _stateOf();
            if (state == null) return false;
            long id = _localEntityId();
            if (id == 0L || !state.TryResolve(id, out int slot)) return false;

            ref EntityState e = ref state.Entities[slot];
            int selected = e.SelectedWeapon;
            if (selected < 0 || selected >= SimConstants.WeaponSlotsPerEntity)
            {
                local = new BattleLocalPlayerFacts(e.Hp, -1, 0, 0, false);
                return true;
            }

            ref WeaponState weapon = ref state.Weapons[slot * SimConstants.WeaponSlotsPerEntity + selected];
            local = new BattleLocalPlayerFacts(e.Hp, selected, weapon.MagAmmo, weapon.ReserveAmmo,
                weapon.State == WeaponPhase.Reloading);
            return true;
        }

        public bool TryGetLocalRespawn(out BattleRespawnFacts respawn)
        {
            respawn = default;
            WorldState state = _stateOf();
            if (state == null) return false;
            long id = _localEntityId();
            if (id == 0L || !state.TryResolve(id, out int slot)) return false;

            ref EntityState e = ref state.Entities[slot];
            bool dead = _isLocalDead != null && _isLocalDead();
            respawn = new BattleRespawnFacts(dead, e.RespawnFrame - state.Frame,
                state.Frame < e.InvulnerableUntilFrame);       // 端点不含
            return true;
        }

        public bool TryGetMatchClock(out BattleMatchClockFacts clock)
        {
            clock = default;
            WorldState state = _stateOf();
            if (state == null) return false;
            clock = new BattleMatchClockFacts(state.Match.Phase, state.Match.Timer);
            return true;
        }

        public bool TryGetLocalLoadout(out BattleLoadoutFacts loadout)
        {
            loadout = default;
            WorldState state = _stateOf();
            if (state == null) return false;
            long id = _localEntityId();
            if (id == 0L || !state.TryResolve(id, out int slot)) return false;

            ref EntityState e = ref state.Entities[slot];
            bool canChange = WeaponSystem.CanChangeLoadout(state, slot);
            int remaining = WeaponSystem.RemainingLoadoutFrames(state, slot);
            bool isWarmup = state.Match.Phase == LiteSim.Match.MatchPhase.Warmup;
            bool isDead = e.Hp <= 0;
            int defaultPrimary = _weapons != null && _weapons.TryGetSlotDefault(LoadoutRules.PrimarySlot, out int dp) ? dp : WeaponCatalogPort.DefaultRifleId;
            int defaultSecondary = _weapons != null && _weapons.TryGetSlotDefault(LoadoutRules.SecondarySlot, out int ds) ? ds : -1;
            int primaryId = state.Loadouts[slot].TryGetWeaponId(0, out int pId) ? pId : defaultPrimary;
            int secondaryId = state.Loadouts[slot].TryGetWeaponId(1, out int sId) ? sId : defaultSecondary;
            loadout = new BattleLoadoutFacts(canChange, remaining, isWarmup, isDead, primaryId, secondaryId);
            return true;
        }

        public int PlayerCount
        {
            get
            {
                RebuildPlayers();
                return _count;
            }
        }

        public bool TryGetPlayerAt(int index, out BattlePlayerFacts player)
        {
            if ((uint)index >= (uint)_count)
            {
                player = default;
                return false;
            }
            player = new BattlePlayerFacts(_ids[index], _kills[index]);
            return true;
        }

        /// <summary>重建规范序（EntityId 升序；玩家数 ≤ MaxEntities，插入排序足够）。</summary>
        private void RebuildPlayers()
        {
            WorldState state = _stateOf();
            if (state == null)
            {
                _count = 0;
                return;
            }

            EntityState[] entities = state.Entities;
            int count = 0;
            for (int slot = 0; slot < entities.Length; slot++)
            {
                ref EntityState e = ref entities[slot];
                if (!PlayerIdentity.IsPlayer(in e)) continue;

                int j = count - 1;
                while (j >= 0 && _ids[j] > e.Id)
                {
                    _ids[j + 1] = _ids[j];
                    _kills[j + 1] = _kills[j];
                    j--;
                }
                _ids[j + 1] = e.Id;
                _kills[j + 1] = e.Kills;
                count++;
            }
            _count = count;
        }
    }
}
