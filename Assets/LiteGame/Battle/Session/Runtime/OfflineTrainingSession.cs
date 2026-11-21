using System;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Feedback;
using LiteGame.Battle.Input;
using LiteGame.Battle.View;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Simulation;
using LiteSim.Weapons;
using LiteSim.World;

namespace LiteGame.Battle.Session.Runtime
{
    internal sealed class OfflineTrainingSession : IDisposable
    {
        private const ulong TrainingSeed = 1;
        private const int SpawnIndex = 0;

        private readonly CombatValues _values;
        private readonly FrameDriver _frames = new FrameDriver();
        private readonly SimInputFrame[] _inputs = new SimInputFrame[1];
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

        public OfflineTrainingSession(ClientScope scope, SimMapData map, CombatValues values, WeaponTable weapons)
        {
            Scope = scope;
            Map = map;
            Weapons = weapons;
            _values = values;
            if (map.SpawnPointCount <= SpawnIndex) throw new InvalidOperationException("训练地图缺少出生点");
            State = new SimWorldState { RngState = TrainingSeed, Values = values };
            _localEntityId = State.Spawn(new EntitySlot
            {
                Flags = EntityFlags.Player,
                Hp = values.EntityHp,
                Pos = map.SpawnPoints[SpawnIndex],
                SpawnPointIndex = SpawnIndex,
            }, out _localSlot);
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
            _inputs[0] = intent;
            _frames.Tick(deltaSeconds, State, Map, _inputs, _values, Weapons, _onFrame);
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
