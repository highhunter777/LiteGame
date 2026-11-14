using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using LiteFramework;
using UnityEngine;
using LiteGame;
using LiteGame.Modules.Battle;
using LiteGame.Modules.Dev;
using LiteGame.Modules.Input;
using LiteNet.Transport;

using LiteGame.Adapters.Dev;
using LiteGame.Adapters.Dev.Debug.WeakNet;
using LiteGame.Modules.Battle.SubModules.CombatSubModule.Abstractions;
using LiteGame.Adapters.Dev.Commands;
using LiteGame.Adapters.Dev.Debug.Diagnostics;
using LiteGame.Adapters.Dev.Debug.Kernel;
using LiteGame.Adapters.Dev.Debug.NetDebug;
using LiteGame.Adapters.Dev.Debug.Session;
using LiteGame.Adapters.Dev.Debug.Tunables;
using LiteGame.Adapters.Dev.Debug.WeakNet.Commands;
using LiteGame.Adapters.Dev.Debug.WeakNet.Profile;
using LiteGame.Adapters.Dev.Debug.WeakNet.Transport;
using LiteGame.Modules.Dev.Abstractions;

namespace LiteGame.Adapters.Dev.Assembly
{
    /// <summary>
    /// 开发装配实现：构造会话、GM 命令、弱网与调试内核，并提供传输包装、诊断和对局叠加层。
    /// </summary>
    public sealed class DevAssemblyImpl : IDevAssembly
    {
        private readonly DevBattleDiagnostics _diagnostics = new DevBattleDiagnostics();
        private WeakNetRuntime _weakNet;
        private Decoration _decoration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindHooks() => DevHooks.Bind(new DevAssemblyImpl());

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

        public IDevSession CreateSession() => new DevSession();

        public ILocalTransportFactory LocalTransport => DevLocalTransportFactory.Instance;

        public IBattleDevDiagnostics BattleDiagnostics => _diagnostics;

        public IBattleDevOverlay CreateBattleOverlay() => new DevBattleOverlay();

        public void InjectRuntimeTuners(GameObject host, IWorldClock worldClock, IUIClock uiClock,
            EventBus events, CommandBus commands)
        {
            if (host == null) return;
            host.GetComponent<DebugRuntimeTuner>()
                ?.Inject(worldClock, uiClock, events, commands);
        }

        public Func<bool, IClientTransport, IClientTransport> WrapTransport
        {
            get
            {
                Decoration decoration = _decoration;
                WeakNetRuntime weakNet = _weakNet;
                return (testRoom, transport) => WeakNetWiring.Wrap(testRoom, transport,
                    decoration != null && !decoration.IsDisposed ? weakNet : null);
            }
        }

        public IDisposable Decorate(CommandBus commands, IDevSession session, ISceneService scenes,
            IInputService input, LiteGame.Modules.Config.SimParamsOverrides simParams)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (scenes == null) throw new ArgumentNullException(nameof(scenes));
            _decoration?.Dispose();

            var decoration = new Decoration(this, commands, session, scenes, input, simParams);
            _decoration = decoration;
            _weakNet = decoration.WeakNet;
            DevRuntime.SetKernel(decoration.Kernel);
            return decoration;
        }

        /// <summary>装饰句柄：正常关闭保持既有命令顺序，装配失败按注册逆序回滚。</summary>
        private sealed class Decoration : IDisposable
        {
            private readonly DevAssemblyImpl _owner;
            private IDisposable _gmSceneCommands;
            private IDisposable _weakNetCommand;
            private IDisposable _disconnectCommand;
            private IDisposable _reconnectCommand;
            private IDisposable _suppressReconnectCommand;

            public WeakNetRuntime WeakNet { get; }
            public DebugKernel Kernel { get; }
            public bool IsDisposed { get; private set; }

            public Decoration(DevAssemblyImpl owner, CommandBus commands, IDevSession session,
                ISceneService scenes, IInputService input, LiteGame.Modules.Config.SimParamsOverrides simParams)
            {
                _owner = owner;
                try
                {
                    _gmSceneCommands = GMSceneCommands.RegisterAll(commands, scenes);
                    WeakNet = new WeakNetRuntime();
                    var networkDebug = new NetworkDebug(WeakNet,
                        () => LiteGame.Adapters.Dev.Debug.Diagnostics.BattleDiagnostics.Current?.DebugPort,
                        () => LiteGame.Adapters.Dev.Debug.Diagnostics.BattleDiagnostics.Current?.DebugBattle);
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
                        WeakNet,
                    };
                    if (simParams != null) tunableProviders.Add(new SimParamsDebugTunables(simParams));
                    Kernel = new DebugKernel(commands, input, tunableProviders, WeakNet, networkDebug, session, simParams);
                }
                catch
                {
                    try { DisposeCore(rollback: true); }
                    catch (Exception failure) { Log.Error(failure, "开发装饰回滚失败"); }
                    throw;
                }
            }

            public void Dispose() => DisposeCore(rollback: false);

            private void DisposeCore(bool rollback)
            {
                if (IsDisposed) return;
                IsDisposed = true;
                Exception failure = null;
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
                    _owner._weakNet = null;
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
