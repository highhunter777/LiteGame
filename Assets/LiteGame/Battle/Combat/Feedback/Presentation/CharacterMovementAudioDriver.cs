using System;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteGame.HotFramework.Audio;
using LiteSim.Pipeline;
using UnityEngine;

namespace LiteGame.Battle.Combat.Feedback.Presentation
{
    /// <summary>
    /// 通用角色移动音效表现组件：
    /// 消费 <see cref="CharacterMovementAudioPreset"/> 声明式预设与 <see cref="BattleEntityView"/> 表现事实，
    /// 按水平位移累计步距播脚步声（本地 2D / 远端 3D），并在离地/滞空/落地切换时播放起跳、浮空风声循环与落地音。
    /// </summary>
    public sealed class CharacterMovementAudioDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Audio;
        public int Order => 20;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        private const int MovementPriority = -1;
        private const float TeleportThresholdMeters = 2.5f;

        private readonly AudioService _audio;
        private readonly BattleEntityView _view;
        private readonly CharacterMovementAudioPreset _preset;

        private readonly bool[] _initialized = new bool[SimConstants.MaxEntities];
        private readonly Vector3[] _prevPos = new Vector3[SimConstants.MaxEntities];
        private readonly float[] _stepAccum = new float[SimConstants.MaxEntities];
        private readonly bool[] _wasGrounded = new bool[SimConstants.MaxEntities];
        private readonly float[] _airborneSeconds = new float[SimConstants.MaxEntities];
        private readonly int[] _airborneHandles = new int[SimConstants.MaxEntities];
        private readonly int[] _lastFootstepIndex = new int[SimConstants.MaxEntities];
        private readonly int[] _lastJumpIndex = new int[SimConstants.MaxEntities];
        private readonly int[] _lastLandIndex = new int[SimConstants.MaxEntities];
        private bool _disposed;

        public CharacterMovementAudioDriver(AudioService audio, BattleEntityView view, CharacterMovementAudioPreset preset)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _view = view;
            _preset = preset;
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                _wasGrounded[i] = true;
                _lastFootstepIndex[i] = -1;
                _lastJumpIndex[i] = -1;
                _lastLandIndex[i] = -1;
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (_disposed || _view == null || _preset == null || _audio.IsShutdown) return;
            float dt = deltaSeconds > 0f ? deltaSeconds : Time.deltaTime;

            for (int slot = 0; slot < SimConstants.MaxEntities; slot++)
            {
                if (!_view.TryGetView(slot, out GameObject go) || go == null || _view.IsDead(slot))
                {
                    ResetSlot(slot);
                    continue;
                }

                Vector3 pos = go.transform.position;
                bool grounded = _view.IsGrounded(slot);
                bool climbing = _view.IsClimbing(slot);
                bool isLocal = _view.IsLocalSlot(slot);

                if (!_initialized[slot])
                {
                    _initialized[slot] = true;
                    _prevPos[slot] = pos;
                    _wasGrounded[slot] = grounded;
                    _stepAccum[slot] = 0f;
                    _airborneSeconds[slot] = 0f;
                    if (!grounded && !climbing && isLocal)
                        EnsureAirborneLoop(slot);
                    continue;
                }

                float dx = pos.x - _prevPos[slot].x;
                float dz = pos.z - _prevPos[slot].z;
                float horizDist = Mathf.Sqrt(dx * dx + dz * dz);
                _prevPos[slot] = pos;

                if (horizDist > TeleportThresholdMeters)
                {
                    _stepAccum[slot] = 0f;
                    _wasGrounded[slot] = grounded;
                    if (grounded || climbing) StopAirborneLoop(slot);
                    continue;
                }

                if (_wasGrounded[slot] && !grounded && !climbing)
                {
                    _airborneSeconds[slot] = 0f;
                    _stepAccum[slot] = 0f;
                    PlayOneShot(slot, isLocal, pos, _preset.JumpClips, ref _lastJumpIndex[slot], _preset.JumpVolume);
                    if (isLocal) EnsureAirborneLoop(slot);
                }
                else if (!grounded && !climbing)
                {
                    _airborneSeconds[slot] += dt;
                    if (isLocal) EnsureAirborneLoop(slot);
                }
                else if (!_wasGrounded[slot] && grounded)
                {
                    StopAirborneLoop(slot);
                    if (_airborneSeconds[slot] >= _preset.MinAirborneForLandSeconds)
                        PlayOneShot(slot, isLocal, pos, _preset.LandClips, ref _lastLandIndex[slot], _preset.LandVolume);
                    _airborneSeconds[slot] = 0f;
                    _stepAccum[slot] = 0f;
                }
                else if (climbing)
                {
                    StopAirborneLoop(slot);
                    _airborneSeconds[slot] = 0f;
                }

                if (grounded && !climbing)
                {
                    float speed = dt > 0.0001f ? horizDist / dt : 0f;
                    float stepInterval = speed >= _preset.RunSpeedThreshold
                        ? _preset.RunStepDistance
                        : _preset.WalkStepDistance;
                    if (speed >= _preset.MinMoveSpeed)
                    {
                        _stepAccum[slot] += horizDist;
                        if (_stepAccum[slot] >= stepInterval)
                        {
                            _stepAccum[slot] = Mathf.Repeat(_stepAccum[slot], stepInterval);
                            PlayOneShot(slot, isLocal, pos, _preset.FootstepClips, ref _lastFootstepIndex[slot], _preset.FootstepVolume);
                        }
                    }
                    else
                    {
                        _stepAccum[slot] = Mathf.Min(_stepAccum[slot], stepInterval * 0.4f);
                    }
                }

                _wasGrounded[slot] = grounded;
            }
        }

        private void PlayOneShot(int slot, bool isLocal, Vector3 pos, AudioClip[] clips, ref int lastIndex, float baseVolume)
        {
            if (baseVolume <= 0f) return;
            AudioClip clip = CharacterMovementAudioPreset.PickRandom(clips, ref lastIndex);
            if (clip == null) return;

            if (isLocal)
                _audio.Play(AudioService.Group.Effect, clip, baseVolume, loop: false, priority: MovementPriority);
            else
                _audio.Play3D(AudioService.Group.Effect, clip, pos, baseVolume * _preset.RemoteVolumeScale, priority: MovementPriority);
        }

        private void EnsureAirborneLoop(int slot)
        {
            if (_airborneHandles[slot] != 0 || _preset.AirborneLoopClip == null || _preset.AirborneVolume <= 0f)
                return;
            _airborneHandles[slot] = _audio.Play(AudioService.Group.Effect, _preset.AirborneLoopClip,
                _preset.AirborneVolume, loop: true, priority: MovementPriority, fadeIn: _preset.AirborneFadeIn);
        }

        private void StopAirborneLoop(int slot)
        {
            int handle = _airborneHandles[slot];
            if (handle == 0) return;
            _airborneHandles[slot] = 0;
            if (!_audio.IsShutdown)
                _audio.Stop(handle, fadeOut: _preset.AirborneFadeOut);
        }

        private void ResetSlot(int slot)
        {
            StopAirborneLoop(slot);
            _initialized[slot] = false;
            _stepAccum[slot] = 0f;
            _airborneSeconds[slot] = 0f;
            _wasGrounded[slot] = true;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _airborneHandles.Length; i++)
                StopAirborneLoop(i);
            Array.Clear(_initialized, 0, _initialized.Length);
            Array.Clear(_stepAccum, 0, _stepAccum.Length);
            Array.Clear(_airborneSeconds, 0, _airborneSeconds.Length);
        }
    }
}
