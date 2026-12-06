using System;
using LiteGame.App.Contracts;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation
{
    /// <summary>
    /// 声明式角色移动音效预设（ScriptableObject）：
    /// 策划/音频在 Inspector 中维护脚步声、起跳、落地与浮空风声 Clip 及步距/音量参数，
    /// <c>CharacterMovementAudioDriver</c> 只作为通用位移/离地状态播放器，调参或换音无需改代码。
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterMovementAudioPreset", menuName = "LiteGame/Battle/Character Movement Audio Preset")]
    public sealed class CharacterMovementAudioPreset : ScriptableObject
    {
        public const string DefaultAssetLocation = AssetKeys.Audio.CharacterMovementPreset;

        [Header("Footsteps")]
        [SerializeField] private AudioClip[] _footstepClips = Array.Empty<AudioClip>();
        [SerializeField, Min(0.3f)] private float _walkStepDistance = 1.65f;
        [SerializeField, Min(0.3f)] private float _runStepDistance = 2.15f;
        [SerializeField, Min(0.1f)] private float _runSpeedThreshold = 4.2f;
        [SerializeField, Min(0.05f)] private float _minMoveSpeed = 0.45f;
        [SerializeField, Range(0f, 1.5f)] private float _footstepVolume = 0.50f;
        [SerializeField, Range(0f, 1f)] private float _remoteVolumeScale = 0.55f;

        [Header("Jump & Landing")]
        [SerializeField] private AudioClip[] _jumpClips = Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1.5f)] private float _jumpVolume = 0.42f;
        [SerializeField] private AudioClip[] _landClips = Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1.5f)] private float _landVolume = 0.56f;
        [SerializeField, Min(0f)] private float _minAirborneForLandSeconds = 0.14f;

        [Header("Airborne Wind Loop")]
        [SerializeField] private AudioClip _airborneLoopClip;
        [SerializeField, Range(0f, 1f)] private float _airborneVolume = 0.16f;
        [SerializeField, Min(0f)] private float _airborneFadeIn = 0.12f;
        [SerializeField, Min(0f)] private float _airborneFadeOut = 0.10f;

        public AudioClip[] FootstepClips => _footstepClips;
        public float WalkStepDistance => _walkStepDistance;
        public float RunStepDistance => _runStepDistance;
        public float RunSpeedThreshold => _runSpeedThreshold;
        public float MinMoveSpeed => _minMoveSpeed;
        public float FootstepVolume => _footstepVolume;
        public float RemoteVolumeScale => _remoteVolumeScale;

        public AudioClip[] JumpClips => _jumpClips;
        public float JumpVolume => _jumpVolume;
        public AudioClip[] LandClips => _landClips;
        public float LandVolume => _landVolume;
        public float MinAirborneForLandSeconds => _minAirborneForLandSeconds;

        public AudioClip AirborneLoopClip => _airborneLoopClip;
        public float AirborneVolume => _airborneVolume;
        public float AirborneFadeIn => _airborneFadeIn;
        public float AirborneFadeOut => _airborneFadeOut;

        public static AudioClip PickRandom(AudioClip[] clips, ref int lastIndex)
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1)
            {
                lastIndex = 0;
                return clips[0];
            }

            int idx = UnityEngine.Random.Range(0, clips.Length);
            if (idx == lastIndex)
                idx = (idx + 1) % clips.Length;
            lastIndex = idx;
            return clips[idx];
        }
    }
}
