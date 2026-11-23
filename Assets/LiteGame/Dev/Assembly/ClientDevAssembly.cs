using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.World.View.Presentation.Assembly;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using LiteFramework;
using UnityEngine;
using LiteGame;
using LiteGame.App.Startup.Development;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteNet.Transport;

using LiteGame.Battle.Dev;

using LiteGame.Dev.Commands;
using LiteGame.Battle.Dev.Diagnostics;
using LiteGame.Dev.Kernel;
using LiteGame.Dev.LocalTest;
using LiteGame.Dev.NetDebug;
using LiteGame.Battle.Dev.Session;
using LiteGame.Battle.Dev.Tunables;
using LiteGame.Dev.Tunables;
using LiteGame.Dev.WeakNet.Commands;
using LiteGame.Dev.WeakNet.Profile;
using LiteGame.Dev.WeakNet.Transport;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Entity;
using LiteFramework.Services.Scene;
using LiteGame.Dev.Probes;
using LiteGame.HotFramework.UI.Runtime;
using LiteSim.Combat.Config;
using LiteSim.Map;
using LiteSim.Weapons;
using LiteSim.World;


namespace LiteGame.Dev.Assembly
{
    /// <summary>
    /// 开发装配实现：构造会话、GM 命令、弱网与调试内核，并提供传输包装、诊断和对局叠加层。
    /// </summary>
    public sealed class ClientDevAssembly : IDevAssembly
    {
        private readonly DevBattleDiagnostics _diagnostics = new DevBattleDiagnostics();
        private Decoration _decoration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindHooks() => DevHooks.Bind(new ClientDevAssembly());

#if UNITY_EDITOR
        /// <summary>编辑器常驻绑定：EditMode 用例/编辑器工具不经 PlayMode 也要拿到开发装配（域重载后重绑）。</summary>
        [UnityEditor.InitializeOnLoadMethod]
        private static void BindInEditor() => BindHooks();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHooks()
        {
            DevHooks.Unbind();
            DevRuntime.Reset();
        }

        public DevStartupConfig StartupConfig { get; private set; }

        public IDevSession CreateSession(GameObject host)
        {
            StartupConfig = host != null ? host.GetComponent<DevStartupConfig>() : null;
            return new DevSession(StartupConfig);
        }

        public IBattleDevDiagnostics BattleDiagnostics => _diagnostics;

        public LocalBattleSimulationFactory CreateLocalBattleSimulation => CreateLoopback;

        private static ILocalBattleSimulation CreateLoopback(SimWorldState initialState, SimMapData map,
            in CombatValues values, WeaponTable weapons, LocalBattleRequest request, long localEntityId)
            => new LoopbackSimulation(initialState, map, in values, weapons, request, localEntityId);

        public IBattleDevOverlay CreateBattleOverlay() => new DevBattleOverlay();

        public void InjectRuntimeTuners(GameObject host, IWorldClock worldClock, IUIClock uiClock,
            EventBus events, CommandBus commands)
        {
            DebugRuntimeTuner tuner = host != null ? host.GetComponent<DebugRuntimeTuner>() : null;
            if (tuner != null && _decoration == null)
                throw new InvalidOperationException("开发装饰须先于宿主调节器装配");

            _decoration?.AttachRuntimeTuner(tuner, worldClock, uiClock, events, commands);
        }

        public Func<bool, IClientTransport, IClientTransport> WrapTransport
        {
            get
            {
                Decoration decoration = _decoration;
                WeakNetRuntime weakNet = decoration?.WeakNet;
                return (testRoom, transport) => WeakNetWiring.Wrap(testRoom, transport,
                    decoration != null && !decoration.IsDisposed ? weakNet : null);
            }
        }

        public void ArmProbes(EntityService entities, PrefabLeaseCache leases, InputService input, UIService ui)
        {
            MemoryLoopProbe.TryArm(entities, leases);
            InputModalProbe.TryArm(input, ui);
        }

        public IDisposable Decorate(CommandBus commands, IDevSession session, ISceneService scenes,
            InputService input, global::LiteGame.Battle.Combat.Config.Logic.SimParamsOverrides simParams,
            BattleLogContext battleLogContext, IReadOnlyList<IModuleStats> stats)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (scenes == null) throw new ArgumentNullException(nameof(scenes));
            if (stats == null) throw new ArgumentNullException(nameof(stats));
            _decoration?.Dispose();

            var decoration = new Decoration(this, commands, session, scenes, input, simParams, battleLogContext, stats);
            _decoration = decoration;
            DevRuntime.SetKernel(decoration.Kernel);
            return decoration;
        }

        /// <summary>装饰句柄：正常关闭保持既有命令顺序，装配失败按注册逆序回滚。</summary>
        private sealed class Decoration : IDisposable
        {
            private readonly ClientDevAssembly _owner;
            private IDisposable _gmSceneCommands;
            private IDisposable _weakNetCommand;
            private IDisposable _disconnectCommand;
            private IDisposable _reconnectCommand;
            private IDisposable _suppressReconnectCommand;
            private DebugRuntimeTuner _runtimeTuner;

            public WeakNetRuntime WeakNet { get; }
            public DebugKernel Kernel { get; }
            public bool IsDisposed { get; private set; }

            public Decoration(ClientDevAssembly owner, CommandBus commands, IDevSession session,
                ISceneService scenes, InputService input, global::LiteGame.Battle.Combat.Config.Logic.SimParamsOverrides simParams,
                BattleLogContext battleLogContext, IReadOnlyList<IModuleStats> stats)
            {
                _owner = owner;
                try
                {
                    _gmSceneCommands = GMSceneCommands.RegisterAll(commands, scenes);
                    WeakNet = new WeakNetRuntime();
                    var networkDebug = new NetworkDebug(WeakNet,
                        () => global::LiteGame.Battle.Dev.Diagnostics.BattleDiagnostics.Current?.DebugPort);
                    _weakNetCommand = commands.Register(new SetWeakNetPresetHandler(WeakNet),
                        new CommandOptions(gmOnly: true, description: "切换弱网预设（none/lan/mobile/lossy）"));
                    _disconnectCommand = commands.Register(new ForceDisconnectHandler(networkDebug),
                        new CommandOptions(gmOnly: true, description: "强制断线（调试：断后走自动重连）"));
                    _reconnectCommand = commands.Register(new ForceReconnectHandler(networkDebug),
                        new CommandOptions(gmOnly: true, description: "强制重连（仅 SuspectedLost 相位有效）"));
                    _suppressReconnectCommand = commands.Register(new SetAutoReconnectSuppressedHandler(networkDebug),
                        new CommandOptions(gmOnly: true, description: "抑制/恢复自动重连（断线停在 SuspectedLost）"));

                    // 持枪目录在对局装载后才存在，对局外不提供伪造的持枪数值。
                    var tunableProviders = new List<IDebugTunableProvider>
                    {
                        new FeatureDebugTunables(session),
                        new WeaponDebugTunables(session),
                        new WeakNetDebugTunables(WeakNet),
                    };
                    if (simParams != null) tunableProviders.Add(new SimParamsDebugTunables(simParams));
                    Kernel = new DebugKernel(commands, input, battleLogContext, tunableProviders, WeakNet,
                        networkDebug, session, simParams, stats);
                }
                catch
                {
                    try { DisposeCore(rollback: true); }
                    catch (Exception failure) { Log.Error(failure, "开发装饰回滚失败"); }
                    throw;
                }
            }

            public void AttachRuntimeTuner(DebugRuntimeTuner tuner, IWorldClock worldClock, IUIClock uiClock,
                EventBus events, CommandBus commands)
            {
                ReleaseRuntimeTuner();
                if (tuner == null) return;

                tuner.Inject(worldClock, uiClock, events, commands);
                _runtimeTuner = tuner;
                Kernel.SetRuntimeTuner(tuner);
            }

            private void ReleaseRuntimeTuner()
            {
                DebugRuntimeTuner tuner = _runtimeTuner;
                _runtimeTuner = null;
                Kernel?.SetRuntimeTuner(null);
                if (tuner != null) tuner.Uninject();
            }

            public void Dispose() => DisposeCore(rollback: false);

            private void DisposeCore(bool rollback)
            {
                if (IsDisposed) return;
                IsDisposed = true;
                Exception failure = null;
                try { ReleaseRuntimeTuner(); }
                catch (Exception error) { failure = error; }
                Kernel?.ClearSources();
                if (rollback)
                {
                    Release(ref _suppressReconnectCommand, ref failure);
                    Release(ref _reconnectCommand, ref failure);
                    Release(ref _disconnectCommand, ref failure);
                    Release(ref _weakNetCommand, ref failure);
                }
                else
                {
                    Release(ref _weakNetCommand, ref failure);
                    Release(ref _disconnectCommand, ref failure);
                    Release(ref _reconnectCommand, ref failure);
                    Release(ref _suppressReconnectCommand, ref failure);
                }
                Release(ref _gmSceneCommands, ref failure);
                WeakNet?.Detach();
                if (ReferenceEquals(_owner._decoration, this))
                {
                    _owner._decoration = null;
                }
                if (Kernel != null && ReferenceEquals(DevRuntime.Kernel, Kernel)) DevRuntime.Reset();
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }

            private static void Release(ref IDisposable resource, ref Exception failure)
            {
                IDisposable owned = resource;
                resource = null;
                try { owned?.Dispose(); }
                catch (Exception error) { failure ??= error; }
            }
        }
    }

    /// <summary>开发侧运行期读口（投影件取调试内核；随装配装饰句柄收口）。</summary>
    public static class DevRuntime
    {
        /// <summary>调试内核（DevHud/GM 页/控制台的数据面；未装配 = null）。</summary>
        public static DebugKernel Kernel { get; private set; }

        public static void SetKernel(DebugKernel kernel) => Kernel = kernel;

        public static void Reset() => Kernel = null;
    }
}
