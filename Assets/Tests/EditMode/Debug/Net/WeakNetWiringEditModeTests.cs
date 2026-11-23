using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using System;
using System.Collections.Generic;
using System.Reflection;
using LiteFramework;
using LiteNet.Transport;
using NUnit.Framework;


using LiteGame.Dev.Kernel;
using LiteGame.Dev.Tunables;
using LiteGame.Dev.WeakNet.Commands;
using LiteGame.Dev.WeakNet.Profile;
using LiteGame.Dev.WeakNet.Stats;
using LiteGame.Dev.WeakNet.Transport;
using LiteFramework.Core.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Services.Scene;

namespace LiteGame.Tests.EditMode
{
    /// <summary>弱网注入装配/写口/快照/曲线/静态状态守卫。</summary>
    public class WeakNetWiringEditModeTests
    {
        private sealed class FakeTransport : IClientTransport
        {
            public readonly List<(byte[] Data, bool Reliable)> Sent = new List<(byte[], bool)>();
            public bool Connected { get; private set; }
            public event Action OnConnected;
            public event Action<ArraySegment<byte>, bool> OnData;
            public event Action OnDisconnected;

            public void Connect(string address, int port) { Connected = true; OnConnected?.Invoke(); }
            public void Disconnect() { Connected = false; OnDisconnected?.Invoke(); }
            public void TickIncoming() { }
            public void TickOutgoing() { }
            public void Send(ArraySegment<byte> data, bool reliable)
            {
                byte[] copy = new byte[data.Count];
                Array.Copy(data.Array, data.Offset, copy, 0, data.Count);
                Sent.Add((copy, reliable));
            }
            public void Dispose() => Disconnect();
        }


        private sealed class SceneStub : ISceneService
        {
            public bool IsLoaded(string location) => false;
            public string SingleSceneName => null;
            public int AdditiveCount => 0;
            public IReadOnlyCollection<string> AdditiveLocations => Array.Empty<string>();
            public float Progress => 0;
            public Cysharp.Threading.Tasks.UniTask LoadSingleAsync(string location, System.Threading.CancellationToken ct = default) => Cysharp.Threading.Tasks.UniTask.CompletedTask;
            public Cysharp.Threading.Tasks.UniTask LoadAdditiveAsync(string location, System.Threading.CancellationToken ct = default) => Cysharp.Threading.Tasks.UniTask.CompletedTask;
            public Cysharp.Threading.Tasks.UniTask UnloadSingleAsync(System.Threading.CancellationToken ct = default) => Cysharp.Threading.Tasks.UniTask.CompletedTask;
            public Cysharp.Threading.Tasks.UniTask UnloadAdditiveAsync(string location, System.Threading.CancellationToken ct = default) => Cysharp.Threading.Tasks.UniTask.CompletedTask;
            public void ReleaseAll() { }
        }

        private sealed class ConflictHandler<T> : ICommandHandler<T> where T : ICommand
        {
            public CommandResult Execute(T command) => CommandResult.Success("original");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Dev装配_每个命令冲突均完整回滚_不替换原内核(int position)
        {
            var saved = global::LiteGame.Dev.Assembly.DevRuntime.Kernel;
            var bus = new CommandBus(true);
            using IDisposable conflict = position switch
            {
                0 => bus.Register(new ConflictHandler<SetWeakNetPresetCommand>()),
                1 => bus.Register(new ConflictHandler<global::LiteGame.Dev.NetDebug.ForceDisconnectCommand>()),
                2 => bus.Register(new ConflictHandler<global::LiteGame.Dev.NetDebug.ForceReconnectCommand>()),
                _ => bus.Register(new ConflictHandler<global::LiteGame.Dev.NetDebug.SetAutoReconnectSuppressedCommand>()),
            };
            Type original = bus.GetRegisteredInfos()[0].CommandType;
            var assembly = new global::LiteGame.Dev.Assembly.ClientDevAssembly();
            try
            {
                var error = Assert.Throws<InvalidOperationException>(() =>
                    assembly.Decorate(bus, assembly.CreateSession(host: null), new SceneStub(), null, null, new BattleLogContext(),
                        Array.Empty<IModuleStats>()));
                StringAssert.Contains(original.Name, error.Message);
                Assert.AreEqual(1, bus.GetRegisteredInfos().Count, "仅保留预登记处理器");
                Assert.AreEqual(original, bus.GetRegisteredInfos()[0].CommandType);
                Assert.AreSame(saved, global::LiteGame.Dev.Assembly.DevRuntime.Kernel);
                var transport = new FakeTransport();
                Assert.AreSame(transport, assembly.WrapTransport(false, transport), "失败装配不注入弱网");
            }
            finally { global::LiteGame.Dev.Assembly.DevRuntime.SetKernel(saved); }
        }

        [Test]
        public void Dev重装配_旧句柄与旧闭包不能操作新会话_新句柄释放清空()
        {
            var saved = global::LiteGame.Dev.Assembly.DevRuntime.Kernel;
            var bus = new CommandBus(true);
            var assembly = new global::LiteGame.Dev.Assembly.ClientDevAssembly();
            IDisposable first = null, second = null;
            try
            {
                var oldStats = new CommandBus(true);
                var newStats = new CommandBus(true);
                first = assembly.Decorate(bus, assembly.CreateSession(host: null), new SceneStub(), null, null,
                    new BattleLogContext(), new IModuleStats[] { oldStats });
                var oldKernel = global::LiteGame.Dev.Assembly.DevRuntime.Kernel;
                var oldView = oldKernel.Stats;
                Assert.AreSame(oldStats, oldView[0]);
                var oldWrap = assembly.WrapTransport;
                var firstInner = new FakeTransport();
                Assert.AreNotSame(firstInner, oldWrap(false, firstInner));
                second = assembly.Decorate(bus, assembly.CreateSession(host: null), new SceneStub(), null, null,
                    new BattleLogContext(), new IModuleStats[] { newStats });
                var current = global::LiteGame.Dev.Assembly.DevRuntime.Kernel;
                Assert.AreNotSame(oldKernel, current);
                Assert.IsEmpty(oldView);
                Assert.IsEmpty(oldKernel.Stats);
                Assert.AreSame(newStats, current.Stats[0]);
                Assert.IsNull(current.SimParams);
                foreach (DebugTunable tunable in current.Tunables)
                    Assert.IsFalse(tunable.Id.StartsWith("simparam.", StringComparison.Ordinal), "空覆写不提供判定参数组");
                first.Dispose();
                first.Dispose();
                Assert.AreSame(current, global::LiteGame.Dev.Assembly.DevRuntime.Kernel);
                Assert.AreEqual(8, bus.GetRegisteredInfos().Count);
                var oldInner = new FakeTransport();
                Assert.AreSame(oldInner, oldWrap(false, oldInner), "旧闭包不得绑定新弱网运行态");
                var newWrap = assembly.WrapTransport;
                var newInner = new FakeTransport();
                Assert.AreNotSame(newInner, newWrap(false, newInner));
                Assert.IsTrue(current.TrySetWeakNetPreset("lan", out string error), error);
                Assert.IsTrue(current.WeakNet.Enabled);
                Assert.AreEqual(typeof(SetWeakNetPresetCommand), bus.GetAuditLog()[0].CommandType);
                Assert.IsTrue(bus.GetAuditLog()[0].Ok);
                second.Dispose();
                second.Dispose();
                Assert.IsNull(global::LiteGame.Dev.Assembly.DevRuntime.Kernel);
                Assert.IsEmpty(current.Stats);
                Assert.IsEmpty(bus.GetRegisteredInfos());
                var releasedInner = new FakeTransport();
                Assert.AreSame(releasedInner, newWrap(false, releasedInner));
                Assert.IsFalse(current.WeakNet.Enabled, "释放时解除弱网活动传输");
            }
            finally
            {
                second?.Dispose(); first?.Dispose();
                global::LiteGame.Dev.Assembly.DevRuntime.SetKernel(saved);
            }
        }

        [Test]
        public void Dev调参_修改直接注入的同一覆写对象_不经容器()
        {
            var saved = global::LiteGame.Dev.Assembly.DevRuntime.Kernel;
            var bus = new CommandBus(true);
            var assembly = new global::LiteGame.Dev.Assembly.ClientDevAssembly();
            var overrides = new global::LiteGame.Battle.Combat.Config.Logic.SimParamsOverrides();
            try
            {
                using IDisposable decoration = assembly.Decorate(bus, assembly.CreateSession(host: null), new SceneStub(), null,
                    overrides, new BattleLogContext(), Array.Empty<IModuleStats>());
                var kernel = global::LiteGame.Dev.Assembly.DevRuntime.Kernel;
                Assert.AreSame(overrides, kernel.SimParams, "烘焙导出与调参使用同一对象");
                kernel.RebuildTunables();
                string id = "simparam." + global::LiteGame.Battle.Combat.Config.Logic.SimParamsOverrides.BodyRadiusColumn;
                Assert.IsTrue(kernel.TrySetTunable(id, 0.75f, out string error), error);
                Assert.IsTrue(overrides.TryGet(global::LiteGame.Battle.Combat.Config.Logic.SimParamsOverrides.BodyRadiusColumn, out float value));
                Assert.AreEqual(0.75f, value);
                Assert.IsTrue(kernel.ResetTunable(id, out error), error);
                Assert.IsFalse(overrides.HasAny);
            }
            finally { global::LiteGame.Dev.Assembly.DevRuntime.SetKernel(saved); }
        }
        [Test]
        public void Wrap_LeavesTestRoomUntouched()
        {
            var runtime = new WeakNetRuntime(() => 0);
            var transport = new FakeTransport();
            IClientTransport wrapped = WeakNetWiring.Wrap(testRoom: true, transport, runtime);
            Assert.AreSame(transport, wrapped);
        }

        [Test]
        public void Wrap_WrapsRealRoom_AndDisabledIsPassthrough()
        {
            var runtime = new WeakNetRuntime(() => 0);
            var inner = new FakeTransport();
            IClientTransport wrapped = WeakNetWiring.Wrap(testRoom: false, inner, runtime);
            Assert.IsInstanceOf<WeakNetClientTransport>(wrapped);
            wrapped.Send(new ArraySegment<byte>(new byte[] { 1, 2 }), true);
            Assert.AreEqual(1, inner.Sent.Count);
        }

        [Test]
        public void PresetCommand_IsAudited_AndUpdatesSnapshot()
        {
            var runtime = new WeakNetRuntime(() => 0);
            var commands = new CommandBus(true);
            using (commands.Register(new SetWeakNetPresetHandler(runtime), new CommandOptions(true, "弱网预设")))
            {
                var kernel = new DebugKernel(commands, null, new BattleLogContext(), new IDebugTunableProvider[] { new WeakNetDebugTunables(runtime) }, runtime);
                runtime.Wrap(new FakeTransport());
                Assert.IsTrue(kernel.TrySetWeakNetPreset("mobile", out string error), error);
                Assert.IsTrue(kernel.WeakNet.Enabled);
                Assert.AreEqual("mobile", kernel.WeakNet.Preset);
                Assert.Greater(commands.GetAuditLog().Count, 0);
            }
        }

        [Test]
        public void Snapshot_AppendLines_ContainsPresetAndCounters()
        {
            var runtime = new WeakNetRuntime(() => 0);
            runtime.TrySetPreset("lossy", out _);
            runtime.Wrap(new FakeTransport());
            var sb = new System.Text.StringBuilder();
            runtime.TakeSnapshot().AppendLines(sb);
            string text = sb.ToString();
            StringAssert.Contains("注入", text);
            StringAssert.Contains("lossy", text);
            StringAssert.Contains("seed=", text);
        }

        [Test]
        public void Snapshot_IsHiddenWithoutActiveTransport()
        {
            var runtime = new WeakNetRuntime(() => 0);
            runtime.TrySetPreset("lan", out _);
            Assert.IsFalse(runtime.TakeSnapshot().Enabled);
        }

        [Test]
        public void TestRoom_DetachesPreviousActiveTransport()
        {
            var runtime = new WeakNetRuntime(() => 0);
            var fake = new FakeTransport();
            runtime.TrySetPreset("lan", out _);
            runtime.Wrap(fake);
            Assert.IsTrue(runtime.TakeSnapshot().Enabled);
            WeakNetWiring.Wrap(testRoom: true, new FakeTransport(), runtime);
            Assert.IsFalse(runtime.TakeSnapshot().Enabled);
        }

        [Test]
        public void NetHistory_Uses4HzWindow_AndReportsRealSeconds()
        {
            var history = new NetHistory();
            for (int i = 0; i < 240; i++)
            {
                Assert.IsTrue(history.Sample(i * NetHistory.SampleIntervalMs, 40 + i % 5, 10));
            }
            Assert.AreEqual(240, history.Count);
            Assert.IsTrue(history.TryFormat(40, out string rttLine, out string lossLine));
            StringAssert.Contains("RTT 60s", rttLine);
            StringAssert.Contains("丢包 60s", lossLine);
        }

        [Test]
        public void NetHistory_ThrottlesTo4Hz()
        {
            var history = new NetHistory();
            Assert.IsTrue(history.Sample(0, 10, 0));
            Assert.IsFalse(history.Sample(100, 10, 0));
            Assert.IsTrue(history.Sample(250, 10, 0));
            Assert.AreEqual(2, history.Count);
        }

        [Test]
        public void WeakNetTypes_HaveNoPublicStaticMutableState()
        {
            Type[] types =
            {
                typeof(WeakNetRuntime), typeof(WeakNetPresets), typeof(WeakNetSnapshot),
                typeof(NetHistory), typeof(WeakNetClientTransport), typeof(WeakNetRandom),
            };
            foreach (Type type in types)
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    Assert.IsTrue(field.IsInitOnly || field.IsLiteral,
                        $"{type.Name}.{field.Name} 是 public static 可变状态");
                }
            }
        }
    }
}
