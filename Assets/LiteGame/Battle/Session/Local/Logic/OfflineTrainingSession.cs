using LiteGame.Battle.Combat.Feedback.Logic;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using System;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Simulation;
using LiteSim.Weapons;
using LiteSim.World;

namespace LiteGame.Battle.Session.Local.Logic
{
    public sealed class OfflineTrainingSession : IDisposable
    {
        private const int SpawnIndex = 0;

        private readonly CombatValues _values;
        private readonly MatchTestRules _initialRules;
        private readonly FrameDriver _frames = new FrameDriver();
        private readonly SimInputFrame[] _inputs = new SimInputFrame[1];
        private readonly ILocalBattleSimulation _simulation;
        private readonly Action<SimWorldState> _onFrame;
        private readonly int _localSlot;
        private readonly long _localEntityId;
        private IBattleView _view;
        private SimInputFrame _pendingAction;
        private bool _disposed;

        public ClientScope Scope { get; }
        public SimMapData Map { get; }
        public WeaponTable Weapons { get; }
        public SimWorldState State { get; }
        public EventBus Events { get; }
        public PublicCombatFeed CombatFeed { get; }
        public float AimMoveSpeed => _values.AimMoveSpeed;
        public bool HasEnded => _simulation?.HasEnded ?? State.Match.Phase == SimMatchPhase.Finished;

        internal OfflineTrainingSession(ClientScope scope, SimMapData map, CombatValues values, WeaponTable weapons,
            LocalBattleRequest request, MatchRules? matchRules, LocalBattleSimulationFactory simulationFactory = null)
        {
            Scope = scope;
            Map = map;
            Weapons = weapons;
            values.NoDeath = request.NoDeath;
            values.InfiniteAmmo = request.InfiniteAmmo;
            _values = values;
            if (request.NoDeath || request.InfiniteAmmo)
                _initialRules = new MatchTestRules { NoDeath = request.NoDeath, InfiniteAmmo = request.InfiniteAmmo };
            if (map.SpawnPointCount <= SpawnIndex) throw new InvalidOperationException("本地对局地图缺少出生点");
            State = new SimWorldState { RngState = request.Seed, Values = values };
            if (matchRules is { } rules) MatchSystem.Start(State, rules);
            _localEntityId = State.Spawn(new EntitySlot
            {
                Flags = EntityFlags.Player,
                Hp = values.EntityHp,
                Pos = map.SpawnPoints[SpawnIndex],
                SpawnPointIndex = SpawnIndex,
            }, out _localSlot);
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
        }

        public void AttachView(IBattleView view)
        {
            ThrowIfDisposed();
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _view.AlignLocal(_localEntityId);
        }

        public void Tick(float deltaSeconds, InputService input)
        {
            ThrowIfDisposed();
            input.SetAimWorld(State, _localSlot);
            input.SampleOnRenderFrame(State.Entities[_localSlot].Pos);
            input.TryConsumeRenderSample(out SimInputFrame intent);
            if (input.BlockedByName != null)
                _pendingAction = default;
            else
                LatchAction(in intent);

            uint buttons = _pendingAction.Buttons;
            intent.EntityId = _localEntityId;
            intent.Buttons = (intent.Buttons & ~SimInputFrame.DiscreteIntentButtons) | buttons;
            intent.ActionSeq = _pendingAction.ActionSeq;
            if ((buttons & SimInputFrame.ButtonSwitchWeapon) != 0)
                intent.SelectedWeaponSlot = _pendingAction.SelectedWeaponSlot;
            if (_simulation != null)
                _simulation.Tick(deltaSeconds, in intent, _onFrame);
            else
            {
                _inputs[0] = intent;
                _frames.Tick(deltaSeconds, State, Map, _inputs, _values, Weapons, _onFrame, _initialRules);
            }
            _view?.Tick(deltaSeconds);
        }

        private void LatchAction(in SimInputFrame intent)
        {
            uint buttons = intent.Buttons & SimInputFrame.DiscreteIntentButtons;
            if (buttons == 0) return;
            _pendingAction.Buttons |= buttons;
            _pendingAction.ActionSeq = intent.ActionSeq;
            if ((buttons & SimInputFrame.ButtonSwitchWeapon) != 0)
                _pendingAction.SelectedWeaponSlot = intent.SelectedWeaponSlot;
        }

        private void OnLogicalFrame(SimWorldState state)
        {
            // 连续意图可用于追帧，离散意图只交给第一逻辑帧。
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
