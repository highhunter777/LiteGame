using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Input.Logic;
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
using LiteSim.Determinism;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Battle;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Command;
using LiteGame.HotFramework.Audio;
using LiteFramework.Services.Content.Loading;
using LiteGame.HotFramework.Vfx;

namespace LiteGame.Battle.World.View.Presentation.Assembly
{
    /// <summary>
    /// 对局开发叠加层端口（M3-6b 3b）：爆头区域常驻绘制 + 爆头自动验证件（替换输入源）。
    /// 由开发装配实现，`BattleViewRig` 在装配/采样前/拆除三个相位调用；发布形态无实现 = 零开销。
    /// </summary>
    public interface IBattleDevOverlay
    {
        /// <summary>进局装配（register = 命中反馈消费者登记口——自瞄验证件要吃命中事件）。</summary>
        void Attach(RollbackSim sim, long localEntityId, InputService input,
            Action<IHitFeedbackConsumer> register);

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

    /// <summary>
    /// 对局视图组工厂（战斗域装配点）：把视图域全部依赖（内容/输入/相机/VFX/世界钟/音频/命令/ 准心手感/主题/开发会话/视角偏好）留在本域。
    /// </summary>
    public sealed class BattleViewGroupFactory : IBattleViewGroupFactory, IOfflineBattleViewGroupFactory
    {
        private readonly IContentService _content;
        private readonly InputService _input;
        private readonly ICameraService _camera;
        private readonly IVfxService _vfx;
        private readonly IWorldClock _worldClock;
        private readonly AudioService _audio;
        private readonly CommandBus _commands;
        private readonly CrosshairFeelProfile _crosshairFeel;
        private readonly IDevSession _dev;
        private readonly IBattleLookPreferences _lookPreferences;
        private readonly RootMotionDigestHolder _rootMotionDigest;   // 根位移摘要登记口（容器装配期单实例）
        private readonly Func<IBattleDevOverlay> _devOverlayOf;      // 开发叠加层来源（装配期注入；发布 null）
        private readonly Func<BattleStrategyProfile> _strategy;               // 策略表投影（延迟到对局创建）
        private BattleViewRig _last;                     // 真 rig（诊断读口；Dispose 即置空）

        public BattleViewGroupFactory(IContentService content, InputService input, ICameraService camera,
            IVfxService vfx, IWorldClock worldClock, AudioService audio, CommandBus commands,
            CrosshairFeelProfile crosshairFeel, IDevSession dev,
            IBattleLookPreferences lookPreferences, RootMotionDigestHolder rootMotionDigest,
            Func<IBattleDevOverlay> devOverlayOf = null,
            Func<BattleStrategyProfile> strategy = null)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _input = input;
            _camera = camera;
            _vfx = vfx;
            _worldClock = worldClock;
            _audio = audio;
            _commands = commands;
            _crosshairFeel = crosshairFeel;
            _dev = dev;
            _lookPreferences = lookPreferences;
            _rootMotionDigest = rootMotionDigest;
            _devOverlayOf = devOverlayOf;
            _strategy = strategy;
        }

        /// <inheritdoc />
        public IBattleViewGroup LastCreated => Volatile.Read(ref _last);

        public IBattleViewGroup Create(ClientScope account, Action<SimVector3> teleportDispatch)
        {
            return CreateCore(account, teleportDispatch, _dev, _devOverlayOf?.Invoke());
        }

        public IOfflineBattleViewGroup CreateOffline(ClientScope scope)
            => CreateCore(scope, null, null, null);

        private LastCreatedDecorator CreateCore(ClientScope scope, Action<SimVector3> teleportDispatch,
            IDevSession dev, IBattleDevOverlay devOverlay)
        {
            BattleStrategyProfile strategy = _strategy?.Invoke() ?? BattleStrategyProfile.Default;
            var rig = new BattleViewRig(_content, _input, _camera, scope, _vfx, _worldClock, _audio, _commands,
                _crosshairFeel, dev, devOverlay, teleportDispatch, _lookPreferences,
                _rootMotionDigest, strategy: strategy);
            Volatile.Write(ref _last, rig);
            return new LastCreatedDecorator(this, rig);
        }

        /// <summary>最后创建口的装饰器：转发全部视图组调用，Dispose 时把工厂的 <c>_last</c> 置空
        /// （先拆真 rig 再清引用——离场中断言读到 null 即"视图组已释放"）。</summary>
        private sealed class LastCreatedDecorator : IOfflineBattleViewGroup, IBattleViewAttachment
        {
            private readonly BattleViewGroupFactory _owner;
            private readonly BattleViewRig _rig;

            public LastCreatedDecorator(BattleViewGroupFactory owner, BattleViewRig rig)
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
