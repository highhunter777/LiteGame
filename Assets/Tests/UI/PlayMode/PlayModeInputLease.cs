using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace LiteGame.Tests.UI.PlayMode
{
    /// <summary>Owns test-created devices and restores input on teardown, Play exit or assembly reload.</summary>
    internal sealed class PlayModeInputLease : IDisposable
    {
        private readonly List<Action> _cleanup = new List<Action>();
        private bool _disposed;

        internal PlayModeInputLease()
        {
            var keyboard = Keyboard.current;
            var touchscreen = Touchscreen.current;
            var mouse = Mouse.current;
            var pointer = Pointer.current;
            OnCleanup(() => { if (pointer != null && pointer.added) pointer.MakeCurrent(); });
            OnCleanup(() => { if (mouse != null && mouse.added) mouse.MakeCurrent(); });
            OnCleanup(() => { if (touchscreen != null && touchscreen.added) touchscreen.MakeCurrent(); });
            OnCleanup(() => { if (keyboard != null && keyboard.added) keyboard.MakeCurrent(); });
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
        }

        internal T AddDevice<T>(string name = null) where T : InputDevice
        {
            ThrowIfDisposed();
            var device = InputSystem.AddDevice<T>(name);
            _cleanup.Add(() => { if (device.added) InputSystem.RemoveDevice(device); });
            return device;
        }

        internal void OnCleanup(Action cleanup)
        {
            ThrowIfDisposed();
            if (cleanup == null) throw new ArgumentNullException(nameof(cleanup));
            _cleanup.Add(cleanup);
        }

        internal PlayModeInputLease IsolateNativePointers()
        {
            ThrowIfDisposed();
            var isolation = new PlayModeInputLease();
            _cleanup.Add(isolation.Dispose);
            try
            {
                var isolatedDevices = new HashSet<InputDevice>();
                foreach (var device in InputSystem.devices)
                {
                    if (!(device is Pointer) || !device.native || !device.enabled) continue;
                    isolation.OnCleanup(() => { if (device.added) InputSystem.EnableDevice(device); });
                    InputSystem.DisableDevice(device, keepSendingEvents: true);
                    isolatedDevices.Add(device);
                }
                Action<InputEventPtr, InputDevice> suppressNativeState = (inputEvent, device) =>
                {
                    if (isolatedDevices.Contains(device)
                        && (inputEvent.IsA<StateEvent>() || inputEvent.IsA<DeltaStateEvent>()))
                        inputEvent.handled = true;
                };
                InputSystem.onEvent += suppressNativeState;
                isolation.OnCleanup(() => InputSystem.onEvent -= suppressNativeState);
                return isolation;
            }
            catch
            {
                isolation.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
#endif
            List<Exception> failures = null;
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                try { _cleanup[i](); }
                catch (Exception failure) { (failures ??= new List<Exception>()).Add(failure); }
            }
            _cleanup.Clear();
            if (failures != null) throw new AggregateException("Test input cleanup failed.", failures);
        }

#if UNITY_EDITOR
        private void OnPlayModeStateChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) Dispose();
        }
#endif

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(PlayModeInputLease));
        }
    }
}
