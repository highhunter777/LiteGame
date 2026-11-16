using LiteGame.App.Diagnostics.Logging;
using LiteGame.Battle.Session.Runtime;
using LiteGame.Battle.View.Assembly;
using LiteGame.Battle.View.Entities;
using LiteSim.Combat.Config;
using LiteGame.Battle.Session;
using LiteGame.Battle.Animation.Config;
using LiteGame.App.Content.Config;
using LiteGame.Battle.Feedback;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using Google.Protobuf;
using LiteFramework;
using LiteFramework.Adapters.Unity.AnimationBackends.Animator;
using LiteFramework.Services.Animation.Definition;
using LiteGame.Battle.Camera;
using LiteGame.Battle.Input;
using LiteGame.Battle.Session.Network;
using LiteGame.Battle.Session.Simulation;

using LiteGame.Battle.Camera;
using LiteGame.Battle.View;

using LiteGame.Battle.Hud.Model;
using LiteGame.Battle.View;
using LiteGame.Modules.Config;
using LiteNet.Transport;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Determinism;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Weapons;
using LiteSync.Protocol;
using LiteSync.Protocol.Proto;
using NUnit.Framework;
using UnityEngine;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Version;
using LiteSim.Match;
using LiteSim.World;
using LiteSync.Client.Prediction;


namespace LiteGame.Tests.EditMode.Battle.Lifetime
{
    public sealed class BattleViewLifetimeEditModeTests
    {
        private const float FrameSeconds = 1f / 60f;
        private readonly List<GameObject> _templates = new List<GameObject>();
        private CursorLockMode _cursorLock;
        private bool _cursorVisible;

        [SetUp]
        public void CaptureCursor()
        {
            _cursorLock = Cursor.lockState;
            _cursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        [TearDown]
        public void ReleaseTestObjects()
        {
            foreach (GameObject go in _templates) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _templates.Clear();
            Cursor.lockState = _cursorLock;
            Cursor.visible = _cursorVisible;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowThawFailure(Exception failure) { if (failure != null) throw failure; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowCameraFailure(Exception failure) { if (failure != null) throw failure; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowOverlayFailure(Exception failure) { if (failure != null) throw failure; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowLeaseFailure(Exception failure) { if (failure != null) throw failure; }

        private sealed class Device : IIntentSource, ILookDevice
        {
            public string Name => nameof(Device);
            public Vector2 LookDelta => Vector2.zero;
            public bool ShoulderSwapPressed => false;
            public bool FreeLookHeld => true;
            public readonly List<bool> Frozen = new List<bool>();
            public Exception ThawFailure;
            public Action OnThaw;
            public IntentSample Sample(in SimVector3 localPos) => new IntentSample(new SimInputFrame { AimPointX = 3f });
            public void SetAimFrozen(bool frozen)
            {
                Frozen.Add(frozen);
                if (frozen) return;
                OnThaw?.Invoke();
                ThrowThawFailure(ThawFailure);
            }
        }

        private sealed class CameraPort : ICameraService
        {
            public readonly List<bool> Aiming = new List<bool>();
            public Exception Failure;
            public Action OnAiming;
            public bool HasFocus => false;
            public Vector3 Focus => Vector3.zero;
            public float LookYaw => 0f;
            public float LookPitch => 0f;
            public void Follow(in Vector3 target, in Quaternion facing, float deltaSeconds) { }
            public void SetAiming(bool aiming) { Aiming.Add(aiming); OnAiming?.Invoke(); ThrowCameraFailure(Failure); }
            public void SetAimPoint(in Vector3 point, bool hasPoint) { }
            public void ToggleShoulder() { }
            public void SetLookAngles(float yawRad, float pitchRad) { }
            public void AddLookDelta(float yawDelta, float pitchDelta) { }
            public void Reset() { }
            public bool EnsureReady() => true;
            public void Shutdown() { }
        }

        private sealed class Overlay : IBattleDevOverlay
        {
            public Exception Failure;
            public Action OnDetach;
            public int AttachCalls, DetachCalls;
            public void Attach(RollbackSim sim, long localEntityId, Func<MatchTestRules> rulesOf,
                InputService input, Action<IHitFeedbackConsumer> register) => AttachCalls++;
            public void TickPreSample() { }
            public void Detach() { DetachCalls++; OnDetach?.Invoke(); ThrowOverlayFailure(Failure); }
        }

        private sealed class Content : IContentService
        {
            public GameObject EntityTemplate, HudTemplate;
            public readonly List<string> Released = new List<string>();
            public Exception EntityReleaseFailure, HudReleaseFailure;
            public Action OnRelease;
            public bool IsInitialized => true;
            public UniTask InitializeAsync(CancellationToken ct = default) => UniTask.CompletedTask;
            public IReadOnlyList<string> ListAssetPathsByTag(string tag) => Array.Empty<string>();
            public UniTask<AssetLease<T>> AcquireAsync<T>(string location, ContentGeneration generation = default,
                CancellationToken ct = default) where T : class
            {
                T asset = null;
                if (typeof(T) == typeof(GameObject) && location == BattleViewAssets.EntityPrefab) asset = EntityTemplate as T;
                if (typeof(T) == typeof(GameObject) && location == BattleHudView.PrefabLocation) asset = HudTemplate as T;
                if (asset == null) throw new InvalidOperationException("content unavailable: " + location);
                return UniTask.FromResult(new AssetLease<T>(location, asset, _ =>
                {
                    Released.Add(location);
                    OnRelease?.Invoke();
                    ThrowLeaseFailure(location == BattleViewAssets.EntityPrefab ? EntityReleaseFailure : HudReleaseFailure);
                }));
            }
            public void Dispose() { }
            public UniTask ShutdownAsync(CancellationToken ct = default) => UniTask.CompletedTask;
        }

        private GameObject Template(string name)
        {
            var go = new GameObject(name);
            _templates.Add(go);
            return go;
        }

        private static T Observe<T>(object owner, string field)
        {
            FieldInfo info = owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(info, field);
            return (T)info.GetValue(owner);
        }

        private static void AssertLookDetached(BattleLookController look)
        {
            Assert.IsNull(look.AimPoint);
            foreach (string field in new[] { "_view", "_lookDevice", "_lookDeltaOf", "_shoulderSwapOf", "_aimPointOf" })
                Assert.IsNull(Observe<object>(look, field), field);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            Assert.IsTrue(Cursor.visible);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FreeLookDisposeAttemptsEveryStageAndPreservesOriginalFailure(int failures)
        {
            var device = new Device();
            var input = new InputService();
            input.SetSource(device);
            input.SampleOnRenderFrame(default);
            var camera = new CameraPort();
            var world = new SimWorldState();
            long id = world.Spawn(new EntitySlot { Hp = 100 }, out int slot);
            var view = new SimView(world, new WeaponTable(), null, (path, parent) => Template("look-body"));
            view.AlignLocal(id);
            view.Tick(FrameSeconds);
            Assert.IsTrue(view.HasLocalDisplay);
            var look = new BattleLookController(input, camera);
            try
            {
                look.Attach(view);
                look.Tick(FrameSeconds);
                CollectionAssert.AreEqual(new[] { true }, device.Frozen);
                Assert.AreEqual(new Vector3(3f, 0f, 0f), look.AimPoint.Value);
                camera.Aiming.Clear();
                var thawFailure = new ApplicationException("thaw failed");
                var cameraFailure = new ApplicationException("camera failed");
                device.ThawFailure = (failures & 1) != 0 ? thawFailure : null;
                camera.Failure = (failures & 2) != 0 ? cameraFailure : null;
                if (failures == 0) Assert.DoesNotThrow(look.Dispose);
                else
                {
                    var actual = Assert.Throws<ApplicationException>(look.Dispose);
                    Assert.AreSame(device.ThawFailure ?? camera.Failure, actual);
                    StringAssert.Contains(device.ThawFailure != null ? nameof(ThrowThawFailure) : nameof(ThrowCameraFailure), actual.StackTrace);
                    if (failures == 3) Assert.AreSame(cameraFailure, actual.Data[nameof(CameraAimBlendDriver)]);
                }
                CollectionAssert.AreEqual(new[] { true, false }, device.Frozen);
                CollectionAssert.AreEqual(new[] { false }, camera.Aiming);
                AssertLookDetached(look);
                Assert.DoesNotThrow(look.Dispose);
                CollectionAssert.AreEqual(new[] { true, false }, device.Frozen);
                Assert.AreEqual(1, camera.Aiming.Count);
            }
            finally
            {
                device.ThawFailure = camera.Failure = null;
                device.OnThaw = camera.OnAiming = null;
                look.Dispose();
            }
        }

        [Test]
        public void LookDisposeReentryFromCameraDoesNotResetTwice()
        {
            var camera = new CameraPort();
            var look = new BattleLookController(null, camera);
            camera.OnAiming = () => { camera.OnAiming = null; look.Dispose(); };
            try
            {
                Assert.DoesNotThrow(look.Dispose);
                CollectionAssert.AreEqual(new[] { false }, camera.Aiming);
                AssertLookDetached(look);
                look.Dispose();
                Assert.AreEqual(1, camera.Aiming.Count);
            }
            finally { camera.OnAiming = null; look.Dispose(); }
        }

        private sealed class Transport : IClientTransport
        {
            public bool Connected { get; private set; }
            public event Action OnConnected;
            public event Action<ArraySegment<byte>, bool> OnData;
            public event Action OnDisconnected;
            public void Connect(string address, int port) { Connected = true; OnConnected?.Invoke(); }
            public void Disconnect() { if (!Connected) return; Connected = false; OnDisconnected?.Invoke(); }
            public void TickIncoming() { }
            public void TickOutgoing() { }
            public void Send(ArraySegment<byte> data, bool reliable) { }
            public void Dispose() => Disconnect();
            public void Deliver(IMessage message, PacketType type)
                => OnData?.Invoke(new ArraySegment<byte>(PacketCodec.Encode(type, message)), true);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void AttachedRigDisposesRemainingPhasesAfterOverlayOrCameraFailure(int failures)
        {
            bool published = CombatConfig.TryGetLoaded(out CombatValues previous);
            IReadOnlyList<AnimationProfileRow> rows = AnimationProfileConfig.Rows;
            try
            {
                CombatConfig.Publish(CombatValues.Default);
                AnimationProfileConfig.Publish(AnimationProfileTableMapper.ToRows(ConfigTableFileSource.Load(ConfigService.DataDir).Tbanimationprofile));
                using var account = new ClientScope("view-account");
                var wire = new Transport();
                using var battle = new BattleClient("127.0.0.1", 17777, "view-lifetime", "test", BuildHash.Value, wire);
                var map = SimMapBuilder.Build(0f, 100f, 100f, Array.Empty<SimObstacle>(), 0,
                    new[] { new SimVector3(0f, 0f, 0f), new SimVector3(10f, 0f, 0f) }, 2);
                using var context = new BattleContext(battle, account, new BattleLogContext(), map: map);
                wire.Deliver(new JoinAck { PlayerId = 0 }, PacketType.JoinAck);
                wire.Deliver(new StartGame { Seed = 1, ConfigHash = CombatConfigDigest.WithTestRules(0u, false, false) }, PacketType.StartGame);
                var input = new InputService();
                var camera = new CameraPort();
                var overlay = new Overlay();
                var rig = new BattleViewRig(new Content(), input, camera, account, devOverlay: overlay,
                    animationBackendFactory: new AnimatorAnimationBackendFactory());
                GameObject productRoot = Observe<GameObject>(rig, "_viewRootGo");
                ClientScope scope = Observe<ClientScope>(rig, "_viewScope");
                try
                {
                    rig.Attach(context);
                    Assert.IsTrue(rig.IsBuilt);
                    Assert.AreSame(input, Observe<BattleInputPipeline>(context, "_inputs").Input);
                    Assert.AreEqual(1, overlay.AttachCalls);
                    Assert.IsNotNull(rig.Feedback.Dispatcher);
                    camera.Aiming.Clear();
                    overlay.Failure = (failures & 1) != 0 ? new ApplicationException("overlay failed") : null;
                    camera.Failure = (failures & 2) != 0 ? new ApplicationException("camera failed") : null;
                    if (failures == 0) Assert.DoesNotThrow(rig.Dispose);
                    else
                    {
                        var actual = Assert.Throws<ApplicationException>(rig.Dispose);
                        Assert.AreSame(overlay.Failure ?? camera.Failure, actual);
                        StringAssert.Contains(overlay.Failure != null ? nameof(ThrowOverlayFailure) : nameof(ThrowCameraFailure), actual.StackTrace);
                        if (failures == 3) Assert.AreSame(camera.Failure, actual.Data[nameof(BattleLookController)]);
                    }
                    Assert.AreEqual(1, overlay.DetachCalls);
                    CollectionAssert.AreEqual(new[] { false }, camera.Aiming);
                    Assert.IsNull(rig.Feedback.Dispatcher);
                    Assert.IsNull(rig.View.View);
                    Assert.IsFalse(rig.IsBuilt);
                    Assert.IsNull(Observe<BattleInputPipeline>(context, "_inputs").Input);
                    Assert.IsNull(Observe<object>(rig, "_context"));
                    Assert.IsNull(Observe<object>(rig, "_devOverlay"));
                    Assert.IsNull(Observe<object>(rig, "_viewRootGo"));
                    Assert.IsNull(Observe<object>(rig, "_viewRoot"));
                    Assert.IsTrue(productRoot == null, "产品根应已销毁");
                    Assert.IsTrue(scope.IsDisposed);
                    Assert.IsTrue(scope.Token.IsCancellationRequested);
                    Assert.AreEqual(0, scope.OwnedCount);
                    Assert.AreEqual(0, scope.DisposeFailures.Count);
                    Assert.DoesNotThrow(rig.Dispose);
                    Assert.AreEqual(1, overlay.DetachCalls);
                    Assert.AreEqual(1, camera.Aiming.Count);
                }
                finally
                {
                    overlay.Failure = camera.Failure = null;
                    overlay.OnDetach = camera.OnAiming = null;
                    try { rig.Dispose(); }
                    finally
                    {
                        if (productRoot != null) UnityEngine.Object.DestroyImmediate(productRoot);
                        scope.Dispose();
                    }
                }
            }
            finally
            {
                AnimationProfileConfig.Publish(rows);
                if (published) CombatConfig.Publish(previous);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PartialLoadDisposeKeepsScopeLifoAndFailureReporting(bool failRelease)
        {
            var content = new Content { EntityTemplate = Template("entity-template"), HudTemplate = Template("hud-template") };
            content.HudTemplate.AddComponent<BattleHudView>();
            using var account = new ClientScope("view-account");
            var camera = new CameraPort();
            var overlay = new Overlay();
            var rig = new BattleViewRig(content, null, camera, account, devOverlay: overlay);
            GameObject productRoot = Observe<GameObject>(rig, "_viewRootGo");
            ClientScope scope = Observe<ClientScope>(rig, "_viewScope");
            BattleViewAssets assets = Observe<BattleViewAssets>(rig, "_assets");
            try
            {
                Assert.Throws<InvalidOperationException>(() => rig.LoadAsync(CancellationToken.None).GetAwaiter().GetResult());
                GameObject hud = assets.HudInstance;
                Assert.IsNotNull(hud);
                Assert.AreNotSame(content.HudTemplate, hud);
                Assert.IsNotNull(assets.PrefabLease);
                Assert.IsNotNull(assets.HudLease);
                Assert.AreEqual(2, scope.OwnedCount);
                var hudFailure = new ApplicationException("hud lease failed");
                var entityFailure = new ApplicationException("entity lease failed");
                content.HudReleaseFailure = failRelease ? hudFailure : null;
                content.EntityReleaseFailure = failRelease ? entityFailure : null;
                overlay.OnDetach = () => { overlay.OnDetach = null; rig.Dispose(); };
                content.OnRelease = () => { content.OnRelease = null; rig.Dispose(); };
                Assert.DoesNotThrow(rig.Dispose, "scope 按既有契约收集释放错误，不升级为 Rig 抛错");
                Assert.AreEqual(1, overlay.DetachCalls);
                Assert.AreEqual(1, camera.Aiming.Count);
                CollectionAssert.AreEqual(new[] { BattleHudView.PrefabLocation, BattleViewAssets.EntityPrefab }, content.Released);
                Assert.IsTrue(hud == null);
                Assert.IsTrue(productRoot == null);
                Assert.IsTrue(content.HudTemplate != null && content.EntityTemplate != null, "产品释放不销毁测试内容模板");
                Assert.IsNull(assets.HudInstance);
                Assert.IsNull(assets.HudView);
                Assert.IsNull(assets.Prefab);
                Assert.IsNull(assets.PrefabLease);
                Assert.IsNull(assets.HudLease);
                Assert.IsTrue(scope.IsDisposed);
                Assert.AreEqual(0, scope.OwnedCount);
                if (failRelease)
                {
                    CollectionAssert.AreEqual(new[] { hudFailure, entityFailure }, scope.DisposeFailures);
                    StringAssert.Contains(nameof(ThrowLeaseFailure), hudFailure.StackTrace);
                    StringAssert.Contains(nameof(ThrowLeaseFailure), entityFailure.StackTrace);
                }
                else Assert.AreEqual(0, scope.DisposeFailures.Count);
                Assert.DoesNotThrow(rig.Dispose);
                Assert.AreEqual(2, content.Released.Count);
                Assert.AreEqual(1, overlay.DetachCalls);
                Assert.AreEqual(1, camera.Aiming.Count);
            }
            finally
            {
                overlay.OnDetach = content.OnRelease = null;
                content.HudReleaseFailure = content.EntityReleaseFailure = null;
                try { rig.Dispose(); }
                finally
                {
                    if (assets.HudInstance != null) UnityEngine.Object.DestroyImmediate(assets.HudInstance);
                    if (productRoot != null) UnityEngine.Object.DestroyImmediate(productRoot);
                    scope.Dispose();
                }
            }
        }
    }
}
