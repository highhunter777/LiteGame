using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Pointer = UnityEngine.InputSystem.Pointer;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LiteGame.Tests.UI.PlayMode
{
    [Category("Contract")]
    public sealed class PlayModeInputLeaseRegressionTests
    {
        private static string[] Devices() => InputSystem.devices.Select(d => $"{d.deviceId}:{d.enabled}:{d.native}").ToArray();

        [Test]
        public void OwnedDevicesAndCurrentAreRestoredAndDisposeIsIdempotent()
        {
            var before = Devices();
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var pointer = Pointer.current;
            var lease = new PlayModeInputLease();
            try
            {
                lease.IsolateNativePointers();
                var fakeMouse = lease.AddDevice<Mouse>("LeaseRegressionMouse");
                var fakeKeyboard = lease.AddDevice<Keyboard>("LeaseRegressionKeyboard");
                fakeMouse.MakeCurrent();
                fakeKeyboard.MakeCurrent();
            }
            finally { lease.Dispose(); }
            lease.Dispose();
            CollectionAssert.AreEqual(before, Devices());
            Assert.AreSame(keyboard, Keyboard.current);
            Assert.AreSame(mouse, Mouse.current);
            Assert.AreSame(pointer, Pointer.current);
            Assert.Throws<ObjectDisposedException>(() => lease.AddDevice<Mouse>());
        }

        [Test]
        public void CleanupFailureStillRestoresDevicesAndPreservesForeignFake()
        {
            var foreign = InputSystem.AddDevice<Mouse>("ForeignRegressionMouse");
            try
            {
                var before = Devices();
                var lease = new PlayModeInputLease();
                lease.IsolateNativePointers();
                lease.AddDevice<Mouse>("OwnedRegressionMouse");
                lease.OnCleanup(() => throw new InvalidOperationException("expected cleanup failure"));
                Assert.Throws<AggregateException>(lease.Dispose);
                lease.Dispose();
                CollectionAssert.AreEqual(before, Devices());
                Assert.IsTrue(foreign.added);
                Assert.IsTrue(foreign.enabled);
                Assert.AreSame(foreign, Mouse.current);
            }
            finally { InputSystem.RemoveDevice(foreign); }
        }

        [Test]
        public void NativeStateEventsCannotStealCurrentDuringFrontendIsolation()
        {
            var native = InputSystem.devices.OfType<Mouse>().FirstOrDefault(d => d.native && d.enabled);
            Assert.IsNotNull(native, "本机回归需要真实Mouse设备");
            var originalPosition = native.position.ReadValue();
            using var baseline = new PlayModeInputLease();
            var foreign = baseline.AddDevice<Mouse>("PostIsolationForeignMouse");
            try
            {
                using (var lease = new PlayModeInputLease())
                {
                    lease.IsolateNativePointers();
                    var owned = lease.AddDevice<Mouse>("IsolatedCurrentRegressionMouse");
                    owned.MakeCurrent();
                    InputSystem.QueueStateEvent(native, new UnityEngine.InputSystem.LowLevel.MouseState
                        { position = new UnityEngine.Vector2(321f, 654f) });
                    InputSystem.Update();
                    Assert.AreSame(owned, Mouse.current, "仍发送的native事件不得夺回current");
                    Assert.AreSame(owned, Pointer.current);
                }
                foreign.MakeCurrent();
                InputSystem.QueueStateEvent(native, new UnityEngine.InputSystem.LowLevel.MouseState
                    { position = new UnityEngine.Vector2(123f, 456f) });
                InputSystem.Update();
                Assert.IsTrue(native.enabled);
                Assert.AreSame(native, Mouse.current, "Dispose必须解绑filter，让真实设备事件重新到达");
                Assert.AreEqual(new UnityEngine.Vector2(123f, 456f), native.position.ReadValue());
                Assert.IsTrue(foreign.added);
            }
            finally
            {
                InputSystem.QueueStateEvent(native, new UnityEngine.InputSystem.LowLevel.MouseState
                    { position = originalPosition });
                InputSystem.Update();
            }
        }

        [Test]
        public void AlreadyDisabledNativeDeviceRemainsDisabled()
        {
            var native = InputSystem.devices.FirstOrDefault(d => d is Pointer && d.native && d.enabled);
            Assert.IsNotNull(native, "本机回归需要真实Pointer设备");
            InputSystem.DisableDevice(native, keepSendingEvents: true);
            try
            {
                var before = Devices();
                using (var lease = new PlayModeInputLease()) lease.IsolateNativePointers();
                CollectionAssert.AreEqual(before, Devices());
                Assert.IsFalse(native.enabled);
            }
            finally { InputSystem.EnableDevice(native); }
        }

        [Test]
        public void PlayExitFallbackRestoresAbandonedLease()
        {
            var before = Devices();
            var lease = new PlayModeInputLease();
            try
            {
                lease.IsolateNativePointers();
                lease.AddDevice<Mouse>("AbandonedRegressionMouse");
                typeof(PlayModeInputLease).GetMethod("OnPlayModeStateChanged", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(lease, new object[] { UnityEditor.PlayModeStateChange.ExitingPlayMode });
                CollectionAssert.AreEqual(before, Devices());
            }
            finally { lease.Dispose(); }
        }

        [UnityTest]
        public IEnumerator ScopeSynchronousFallbackAfterFirstYieldDisposesCoreExactlyOnce()
        {
            var before = Devices();
            var scope = new PlayModeTestScope(nameof(ScopeSynchronousFallbackAfterFirstYieldDisposesCoreExactlyOnce));
            int cleanups = 0;
            var token = scope.Core.CancellationToken;
            scope.Core.OnCleanup(() => cleanups++);
            var lease = scope.Core.Track(new PlayModeInputLease());
            lease.IsolateNativePointers();
            lease.AddDevice<Mouse>("InterruptedScopeMouse");
            var ownedObject = scope.CreateGameObject("InterruptedScopeObject");
            var cleanup = scope.DisposeAsync();
            try
            {
                Assert.IsTrue(cleanup.MoveNext(), "先发起异步清理，停在首yield");
                Assert.AreEqual(0, cleanups);
                scope.Dispose();
                Assert.IsTrue(token.IsCancellationRequested);
                Assert.AreEqual(1, cleanups);
                Assert.IsFalse(cleanup.MoveNext());
                scope.Dispose();
                Assert.AreEqual(1, cleanups);
                CollectionAssert.AreEqual(before, Devices());
                yield return null;
                Assert.IsTrue(ownedObject == null, "异步发起的实际Unity对象必须已销毁");
                Assert.AreEqual(0, scope.LiveCount);
            }
            finally { (cleanup as IDisposable)?.Dispose(); scope.Dispose(); }
        }
    }
}
