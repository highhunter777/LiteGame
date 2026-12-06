using LiteMath;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.Simulation.Prediction.Logic;
using System;
using LiteFramework;
using LiteGame;
using LiteSim;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.RootMotion;
using LiteGame.Battle.Hud.Presentation.Crosshair;
using LiteGame.Battle.Session.Online.Logic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Battle;
using LiteFramework.Core.Clock;
using LiteFramework.Services.Command;
using LiteFramework.Core.Event;
using LiteGame.HotFramework.Audio;
using LiteFramework.Services.Content.Loading;
using LiteGame.HotFramework.Vfx;

namespace LiteGame.Battle.World.View.Presentation.Assembly
{
    /// <summary>
    /// 对局开发叠加层端口（M3-6b 3b）：爆头区域常驻绘制 + 爆头自动验证件（替换输入源）。
    /// 由开发装配实现，`BattleViewGroup` 在装配/采样前/拆除三个相位调用；发布形态无实现 = 零开销。
    /// </summary>
    public interface IBattleDevOverlay
    {
        /// <summary>进局装配（经 Match IEventBus 订阅 HitFeedbackContext 信号）。</summary>
        void Attach(RollbackSim sim, long localEntityId, InputService input, IEventBus events);

        /// <summary>离线靶场装配（无 RollbackSim，直读本地 WorldState）。</summary>
        void AttachOffline(LiteSim.World.WorldState state, long localEntityId, InputService input, IEventBus events) { }

        /// <summary>注入当前准心世界落点读口（供测试弹道脱靶参考线保留真实俯仰角）。</summary>
        void SetAimPointSource(Func<UnityEngine.Vector3?> aimPointOf) { }

        /// <summary>渲染帧采样**之前**的驱动（自瞄必须早于采样换源）。</summary>
        void TickPreSample();

        /// <summary>拆除（先还原输入源再弃引用）。</summary>
        void Detach();
    }

    public interface IOfflineBattleViewGroupFactory
    {
        IOfflineBattleViewGroup CreateOffline(ClientScope scope);
    }

    public interface IOfflineBattleViewGroup : IBattleViewGroup
    {
        void AttachOffline(OfflineTrainingSession session, Action openBattleMenu);
    }

    /// <summary>对局视图装配依赖聚合：收口 BattleViewGroupFactory 与 BattleViewGroup 的共享依赖。</summary>
    public sealed class BattleViewDeps
    {
        public IContentService Content { get; set; }
        public InputService Input { get; set; }
        public ICameraService Camera { get; set; }
        public IVfxService Vfx { get; set; }
        public IWorldClock WorldClock { get; set; }
        public AudioService Audio { get; set; }
        public CommandBus Commands { get; set; }
        public CrosshairFeelProfile CrosshairFeel { get; set; }
        public Func<bool?> LaserSightOverride { get; set; }
        public Func<bool> DamageNumbersEnabled { get; set; }
        public IBattleLookPreferences LookPreferences { get; set; }
        public RootMotionDigestHolder RootMotionDigest { get; set; }
        public Func<IBattleDevOverlay> DevOverlayOf { get; set; }
        public Func<BattleStrategyProfile> StrategyOf { get; set; }
        public Func<WeaponPresentationCatalog> WeaponPresentationOf { get; set; }
    }

    /// <summary>
    /// 对局视图组工厂（战斗域装配点）：统一经 <see cref="BattleViewDeps"/> 持有视图域依赖。
    /// </summary>
    public sealed class BattleViewGroupFactory : IBattleViewGroupFactory, IOfflineBattleViewGroupFactory
    {
        private readonly BattleViewDeps _deps;
        private BattleViewGroup _last;                     // 真 rig（诊断读口；Dispose 即置空）

        public BattleViewGroupFactory(BattleViewDeps deps)
        {
            _deps = deps ?? throw new ArgumentNullException(nameof(deps));
            if (_deps.Content == null) throw new ArgumentNullException(nameof(deps.Content));
        }

        /// <inheritdoc />
        public IBattleViewGroup LastCreated => Volatile.Read(ref _last);

        public IBattleViewGroup Create(ClientScope account, Action<SimVector3> teleportDispatch)
            => CreateCore(account, teleportDispatch, _deps.DevOverlayOf?.Invoke());

        public IOfflineBattleViewGroup CreateOffline(ClientScope scope)
            => CreateCore(scope, null, _deps.DevOverlayOf?.Invoke());

        private LastCreatedDecorator CreateCore(ClientScope scope, Action<SimVector3> teleportDispatch,
            IBattleDevOverlay devOverlay)
        {
            var rig = new BattleViewGroup(scope, _deps, devOverlay, teleportDispatch);
            Volatile.Write(ref _last, rig);
            return new LastCreatedDecorator(this, rig);
        }

        /// <summary>最后创建口的装饰器：转发全部视图组调用，Dispose 时把工厂的 <c>_last</c> 置空
        /// （先拆真 rig 再清引用——离场中断言读到 null 即"视图组已释放"）。</summary>
        private sealed class LastCreatedDecorator : IOfflineBattleViewGroup, IBattleViewAttachment
        {
            private readonly BattleViewGroupFactory _owner;
            private readonly BattleViewGroup _rig;

            public LastCreatedDecorator(BattleViewGroupFactory owner, BattleViewGroup rig)
            {
                _owner = owner;
                _rig = rig;
            }

            public UniTask LoadAsync(CancellationToken ct) => _rig.LoadAsync(ct);

            public void Attach(BattleContext context, Action openBattleMenu = null)
                => _rig.Attach(context, openBattleMenu);

            public void AttachOffline(OfflineTrainingSession session, Action openBattleMenu)
                => _rig.AttachOffline(session, openBattleMenu);

            public void Tick(float elapseSeconds) => _rig.Tick(elapseSeconds);

            public void TickPreSample() => _rig.TickPreSample();

            public void Dispose()
            {
                try { _rig.Dispose(); }
                finally { Interlocked.CompareExchange(ref _owner._last, null, _rig); }
            }
        }
    }
}
