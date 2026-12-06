using LiteMath;
using LiteSync.Pipeline;
using LiteGame.Battle.Combat.Feedback.Logic;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using System;
using System.Collections.Generic;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.Weapon;
using LiteSim.World;

namespace LiteGame.Battle.Session.Local.Logic
{
    public sealed class OfflineTrainingSession : IShootingRangeControl, IDisposable
    {
        private const int SpawnIndex = 0;
        private const int MaxBotCount = 7;
        private const int DefaultTrainingBots = 2;
        private const int BotFireCycleFrames = 60;
        private const int BotFireBurstFrames = 18;

        private CombatConfig _values;
        private MatchTestRules _rules;
        private readonly FrameDriver _frames = new FrameDriver();
        private readonly SimInputFrame[] _inputs = new SimInputFrame[1 + MaxBotCount];
        private readonly List<long> _botEntityIds = new List<long>(MaxBotCount);
        private readonly ILocalBattleSimulation _simulation;
        private readonly Action<WorldState> _onFrame;
        private readonly int _localSlot;
        private readonly long _localEntityId;
        private int _nextBotSpawnCursor = 1;
        private bool _botsCanFire;
        private IBattleView _view;
        private SimInputFrame _pendingAction;
        private bool _disposed;

        public ClientScope Scope { get; }
        public MapData Map { get; }
        public WeaponCatalog Weapons { get; }
        public WorldState State { get; }
        public EventBus Events { get; }
        public PublicCombatFeed CombatFeed { get; }
        public bool IsTrainingRange { get; }
        public float AimMoveSpeed => _values.AimMoveSpeed;
        public bool HasEnded => _simulation?.HasEnded ?? State.Match.Phase == MatchPhase.Finished;

        public int BotCount
        {
            get
            {
                PruneDeadOrMissingBots();
                return _botEntityIds.Count;
            }
        }

        public int MaxBots => MaxBotCount;
        public bool BotsCanFire => _botsCanFire;
        public bool InfiniteAmmo => _values.InfiniteAmmo;
        public bool NoDeath => _values.NoDeath;

        internal OfflineTrainingSession(ClientScope scope, MapData map, CombatConfig values, WeaponCatalog weapons,
            LocalBattleRequest request, MatchRules? matchRules, LocalBattleSimulationFactory simulationFactory = null)
        {
            Scope = scope;
            Map = map;
            Weapons = weapons;
            IsTrainingRange = request.Rule == LocalBattleRule.ShootingRange && simulationFactory == null;
            values.NoDeath = request.NoDeath;
            values.InfiniteAmmo = request.InfiniteAmmo;
            _values = values;
            SyncRulesObject();
            if (map.SpawnPointCount <= SpawnIndex) throw new InvalidOperationException("本地对局地图缺少出生点");
            State = new WorldState { RngState = request.Seed, Values = values };
            State.SetHitbox(CombatConfigPort.Hitbox);
            if (matchRules is { } rules) MatchSystem.Start(State, rules);
            _localEntityId = State.Spawn(new EntityState
            {
                Flags = EntityFlags.Player,
                Hp = values.EntityHp,
                Pos = map.SpawnPoints[SpawnIndex],
                SpawnPointIndex = SpawnIndex,
            }, out _localSlot);
            LoadoutRules.SeedEntityLoadout(State, _localSlot, weapons,
                request.InitialPrimaryWeaponId, request.InitialSecondaryWeaponId, out _);
            if (simulationFactory != null)
            {
                _simulation = simulationFactory(State, map, in values, weapons, request, _localEntityId)
                    ?? throw new InvalidOperationException("开发回环工厂未创建会话");
                if (!ReferenceEquals(_simulation.State, State))
                {
                    var failure = new InvalidOperationException("开发回环必须保留客户端的预测状态实例");
                    var cleanup = new BattleCleanup(failure);
                    cleanup.Try(_simulation.Dispose, nameof(ILocalBattleSimulation));
                    cleanup.AttachDiagnostics();
                    throw failure;
                }
            }
            Events = new EventBus();
            CombatFeed = new PublicCombatFeed();
            _onFrame = OnLogicalFrame;

            if (IsTrainingRange)
            {
                for (int i = 0; i < DefaultTrainingBots; i++)
                    SpawnBot();
            }
        }

        public void AttachView(IBattleView view)
        {
            ThrowIfDisposed();
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _view.AlignLocal(_localEntityId);
        }

        public bool SpawnBot()
        {
            ThrowIfDisposed();
            if (_simulation != null) return false;
            PruneDeadOrMissingBots();
            if (_botEntityIds.Count >= MaxBotCount) return false;

            int spawnCount = Map.SpawnPointCount;
            int spawnIdx = spawnCount > 1
                ? 1 + ((_nextBotSpawnCursor - 1) % (spawnCount - 1))
                : SpawnIndex;
            _nextBotSpawnCursor++;

            SimVector3 pos = Map.SpawnPoints[spawnIdx];
            if (spawnCount <= 1)
                pos = new SimVector3(pos.X + 4f + _botEntityIds.Count * 2f, pos.Y, pos.Z + 8f);

            long id = State.Spawn(new EntityState
            {
                Flags = EntityFlags.Player,
                Hp = _values.EntityHp,
                Pos = pos,
                SpawnPointIndex = spawnIdx,
            }, out _);
            if (id == 0) return false;

            _botEntityIds.Add(id);
            return true;
        }

        public int ClearBots()
        {
            ThrowIfDisposed();
            if (_simulation != null) return 0;
            int removed = 0;
            for (int i = 0; i < _botEntityIds.Count; i++)
            {
                long id = _botEntityIds[i];
                if (State.TryResolve(id, out _))
                {
                    State.Despawn(id);
                    removed++;
                }
            }
            _botEntityIds.Clear();
            _nextBotSpawnCursor = 1;
            return removed;
        }

        public void SetBotsCanFire(bool enabled)
        {
            ThrowIfDisposed();
            _botsCanFire = enabled;
        }

        public void SetInfiniteAmmo(bool enabled)
        {
            ThrowIfDisposed();
            _values.InfiniteAmmo = enabled;
            State.Values = _values;
            SyncRulesObject();
        }

        public void SetNoDeath(bool enabled)
        {
            ThrowIfDisposed();
            _values.NoDeath = enabled;
            State.Values = _values;
            SyncRulesObject();
        }

        public void RefillPlayer()
        {
            ThrowIfDisposed();
            if (!State.TryResolve(_localEntityId, out int slot)) return;
            ref EntityState e = ref State.Entities[slot];
            e.Hp = _values.EntityHp;
            e.RespawnFrame = 0;
            e.CorpseFrames = 0;
            State.Internals[slot].SemiFireArmed = 1;
            ClearActionSummary(slot);

            int baseIdx = slot * SimConstants.WeaponSlotsPerEntity;
            for (int wSlot = 0; wSlot < SimConstants.WeaponSlotsPerEntity; wSlot++)
            {
                ref WeaponState w = ref State.Weapons[baseIdx + wSlot];
                if (w.State == WeaponPhase.Unequipped || w.WeaponDefId < 0) continue;
                if (Weapons.TryGet(w.WeaponDefId, out WeaponDef def))
                {
                    w.MagAmmo = def.MagazineSize;
                    w.ReserveAmmo = def.MaxReserveAmmo > 0 ? def.MaxReserveAmmo : def.ReserveAmmo;
                    w.ReloadEndFrame = 0;
                    w.EquipEndFrame = 0;
                    w.NextFireFrame = 0;
                    w.State = WeaponPhase.Ready;
                }
            }
        }

        private static readonly int[] RangeWeaponIds = { 0, 1, 2, 3, 4, 5, 6, 7, 9 };
        private static readonly string[] RangeWeaponNames = { "M4", "霰弹", "AK74", "M249", "M107连狙", "AWM大狙", "Vector", "UZI", "M1911手枪" };

        public string GetSlotWeaponLabel(int weaponSlot)
        {
            if (_disposed || weaponSlot < 0 || weaponSlot >= SimConstants.WeaponSlotsPerEntity) return "-";
            if (!State.TryResolve(_localEntityId, out int slot)) return "-";
            ref WeaponState w = ref State.Weapons[slot * SimConstants.WeaponSlotsPerEntity + weaponSlot];
            int defId = w.State == WeaponPhase.Unequipped ? -1 : w.WeaponDefId;
            if (defId < 0 && !Weapons.TryGetSlotDefault(weaponSlot, out defId))
                return "-";
            if (defId < 0) return "-";
            for (int i = 0; i < RangeWeaponIds.Length; i++)
                if (RangeWeaponIds[i] == defId) return RangeWeaponNames[i];
            return $"#{defId}";
        }

        public void CycleSlotWeapon(int weaponSlot)
        {
            ThrowIfDisposed();
            if (weaponSlot < 0 || weaponSlot >= SimConstants.WeaponSlotsPerEntity) return;
            if (!State.TryResolve(_localEntityId, out int slot)) return;

            int wIdx = slot * SimConstants.WeaponSlotsPerEntity + weaponSlot;
            ref WeaponState w = ref State.Weapons[wIdx];
            int currentId = w.State == WeaponPhase.Unequipped ? -1 : w.WeaponDefId;
            if (currentId < 0)
                Weapons.TryGetSlotDefault(weaponSlot, out currentId);
            int idx = Array.IndexOf(RangeWeaponIds, currentId);
            for (int step = 1; step <= RangeWeaponIds.Length; step++)
            {
                int candidate = RangeWeaponIds[(idx + step) % RangeWeaponIds.Length];
                if (!Weapons.TryGet(candidate, out WeaponDef def)) continue;
                w.WeaponDefId = candidate;
                w.MagAmmo = def.MagazineSize;
                w.ReserveAmmo = def.MaxReserveAmmo > 0 ? def.MaxReserveAmmo : def.ReserveAmmo;
                w.ReloadEndFrame = 0;
                w.EquipEndFrame = 0;
                w.NextFireFrame = 0;
                w.State = WeaponPhase.Ready;
                State.Entities[slot].SelectedWeapon = weaponSlot;
                State.Internals[slot].SemiFireArmed = 1;
                ClearActionSummary(slot);
                return;
            }
        }

        private void ClearActionSummary(int slot)
        {
            int actionIdx = slot * SimConstants.ActionSlotsPerEntity;
            if (actionIdx >= 0 && actionIdx < State.Actions.Length)
                State.Actions[actionIdx] = default;
        }

        public void TriggerProtection(float seconds = 5f)
        {
            ThrowIfDisposed();
            int frames = Math.Max(1, (int)(seconds * SimConstants.TickRate));
            int until = State.Frame + frames;

            if (State.TryResolve(_localEntityId, out int localSlot) && State.Entities[localSlot].Hp > 0)
                State.Entities[localSlot].InvulnerableUntilFrame = until;

            for (int i = 0; i < _botEntityIds.Count; i++)
            {
                if (State.TryResolve(_botEntityIds[i], out int botSlot) && State.Entities[botSlot].Hp > 0)
                    State.Entities[botSlot].InvulnerableUntilFrame = until;
            }
        }

        public void ResetRange()
        {
            ThrowIfDisposed();
            if (State.TryResolve(_localEntityId, out int slot))
            {
                ref EntityState e = ref State.Entities[slot];
                e.Pos = Map.SpawnPoints[SpawnIndex];
                e.Vel = default;
                e.Kills = 0;
                e.Deaths = 0;
            }
            RefillPlayer();
            if (_simulation == null)
            {
                ClearBots();
                for (int i = 0; i < DefaultTrainingBots; i++)
                    SpawnBot();
            }
        }

        public void Tick(float deltaSeconds, InputService input)
        {
            ThrowIfDisposed();
            input.SetAimWorld(State, _localSlot);
            input.SampleOnRenderFrame(State.Entities[_localSlot].Pos);
            input.TryConsumeRenderSample(out SimInputFrame intent);
            if (input.BlockedByName != null)
            {
                // 选枪面板开启期间仍放行离散换枪意图（与联机 BattleClient 保持一致），其余战斗离散意图清零。
                if ((intent.Buttons & SimInputFrame.ButtonSelectLoadout) != 0)
                {
                    _pendingAction = default;
                    LatchAction(in intent);
                }
                else
                {
                    _pendingAction.Buttons &= SimInputFrame.ButtonSelectLoadout;
                    if (_pendingAction.Buttons == 0) _pendingAction = default;
                }
            }
            else
            {
                LatchAction(in intent);
            }

            uint buttons = _pendingAction.Buttons;
            intent.EntityId = _localEntityId;
            intent.Buttons = (intent.Buttons & ~SimInputFrame.DiscreteIntentButtons) | buttons;
            intent.ActionSeq = _pendingAction.ActionSeq;
            if ((buttons & (SimInputFrame.ButtonSwitchWeapon | SimInputFrame.ButtonSelectLoadout)) != 0)
                intent.SelectedWeaponSlot = _pendingAction.SelectedWeaponSlot;
            if ((buttons & SimInputFrame.ButtonSelectLoadout) != 0)
                intent.SelectedWeaponDefId = _pendingAction.SelectedWeaponDefId;
            if (_simulation != null)
                _simulation.Tick(deltaSeconds, in intent, _onFrame);
            else
            {
                FillLocalAndBotInputs(in intent);
                _frames.Tick(deltaSeconds, State, Map, _inputs, _values, Weapons, _onFrame, _rules);
            }
            _view?.Tick(deltaSeconds);
        }

        private void FillLocalAndBotInputs(in SimInputFrame localIntent)
        {
            _inputs[0] = localIntent;
            for (int i = 1; i < _inputs.Length; i++) _inputs[i] = default;

            if (_botEntityIds.Count == 0) return;
            SimVector3 localPos = State.Entities[_localSlot].Pos;
            bool localAlive = State.Entities[_localSlot].Hp > 0;
            bool fireWindow = _botsCanFire && localAlive && (State.Frame % BotFireCycleFrames) < BotFireBurstFrames;

            int writeIdx = 1;
            for (int i = 0; i < _botEntityIds.Count && writeIdx < _inputs.Length; i++)
            {
                long botId = _botEntityIds[i];
                if (!State.TryResolve(botId, out int botSlot)) continue;
                ref EntityState bot = ref State.Entities[botSlot];
                if (bot.Hp <= 0) continue;

                bool botProtected = State.Frame < bot.InvulnerableUntilFrame;
                _inputs[writeIdx++] = new SimInputFrame
                {
                    EntityId = botId,
                    AimPointX = localPos.X,
                    AimPointY = localPos.Y + 1.4f,
                    AimPointZ = localPos.Z,
                    Buttons = SimInputFrame.ButtonAim | (fireWindow && !botProtected ? SimInputFrame.ButtonFire : 0u),
                };
            }
        }

        private void PruneDeadOrMissingBots()
        {
            for (int i = _botEntityIds.Count - 1; i >= 0; i--)
            {
                if (!State.TryResolve(_botEntityIds[i], out _))
                    _botEntityIds.RemoveAt(i);
            }
        }

        private void SyncRulesObject()
        {
            _rules = _values.NoDeath || _values.InfiniteAmmo
                ? new MatchTestRules { NoDeath = _values.NoDeath, InfiniteAmmo = _values.InfiniteAmmo }
                : null;
        }

        private void LatchAction(in SimInputFrame intent)
        {
            uint buttons = intent.Buttons & SimInputFrame.DiscreteIntentButtons;
            if (buttons == 0) return;
            _pendingAction.Buttons |= buttons;
            _pendingAction.ActionSeq = intent.ActionSeq;
            if ((buttons & (SimInputFrame.ButtonSwitchWeapon | SimInputFrame.ButtonSelectLoadout)) != 0)
                _pendingAction.SelectedWeaponSlot = intent.SelectedWeaponSlot;
            if ((buttons & SimInputFrame.ButtonSelectLoadout) != 0)
                _pendingAction.SelectedWeaponDefId = intent.SelectedWeaponDefId;
        }

        private void OnLogicalFrame(WorldState state)
        {
            _inputs[0].Buttons &= ~SimInputFrame.DiscreteIntentButtons;
            _inputs[0].ActionSeq = 0;
            _pendingAction = default;
            CombatFeed.IngestLocal(state);
            _view?.OnFrameEvents(state);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _botEntityIds.Clear();
            _view = null;
            var cleanup = new BattleCleanup();
            if (_simulation != null) cleanup.Try(_simulation.Dispose, nameof(ILocalBattleSimulation));
            cleanup.Try(Events.Dispose, nameof(EventBus));
            cleanup.Try(Scope.Dispose, nameof(ClientScope));
            cleanup.ThrowIfFailed();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(OfflineTrainingSession));
        }
    }
}
