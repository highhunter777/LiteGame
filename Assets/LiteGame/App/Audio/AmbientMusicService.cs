using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Presentation;
using LiteFramework.Services.Content.Loading;
using LiteGame.App.Contracts;
using LiteGame.App.Flow.Stages;
using LiteGame.HotFramework.Audio;
using UnityEngine;

namespace LiteGame.App.Audio
{
    /// <summary>
    /// 通用大厅 BGM 与局内环境音表现组件：
    /// 挂载于 App <see cref="PresentationHost"/>，订阅 <see cref="ProcedureStageChangedEvent"/> 与
    /// <see cref="BattleMapLoadedEvent"/>，消费 <see cref="AmbientMusicPreset"/> 声明式预设并复用
    /// <see cref="AudioService.Group.Bgm"/> 双代理交叉淡切。
    /// </summary>
    public sealed class AmbientMusicService : PresentationComponentBase
    {
        private readonly AudioService _audio;
        private readonly IContentService _content;

        private AssetLease<AmbientMusicPreset> _defaultPresetLease;
        private AmbientMusicPreset _preset;
        private AudioClip _activeClip;
        private int _activeHandle;
        private ProcedureId _currentStage;
        private int _currentMapId;
        private bool _hasOverride;
        private AmbientTrackSpec _overrideTrack;

        public AmbientMusicService(AudioService audio, IContentService content,
            ProcedureId initialStage = ProcedureId.Main, int initialMapId = 0)
            : base(PresentationPhase.Audio, order: 0)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _currentStage = initialStage;
            _currentMapId = initialMapId;
        }

        /// <summary>当前生效的声明式预设（可能仍在异步加载中）。</summary>
        public AmbientMusicPreset ActivePreset => _preset;

        protected override void OnAttach()
        {
            Subscribe<ProcedureStageChangedEvent>(OnStageChanged);
            Subscribe<BattleMapLoadedEvent>(OnBattleMapLoaded);
            LoadDefaultPresetAsync().ForgetLogged("AmbientMusicService.loadPreset");
        }

        /// <summary>运行时切换为另一份声明式预设（立即交叉淡切，并保持对该预设的热调监听）。</summary>
        public void SetPreset(AmbientMusicPreset preset)
        {
            if (IsDisposed) return;
            AttachPreset(preset);
        }

        /// <summary>运行时临时切歌（如音乐盒选曲或特殊阶段配乐）；调用 <see cref="ClearOverride"/> 恢复预设驱动。</summary>
        public void PlayOverride(AudioClip clip, float volume = 0.3f, float? fadeIn = null, float? fadeOut = null)
        {
            if (IsDisposed || _audio.IsShutdown) return;
            _hasOverride = true;
            _overrideTrack = new AmbientTrackSpec { Enabled = clip != null, Clip = clip, Volume = Mathf.Clamp01(volume) };
            ApplyTrack(_overrideTrack, fadeIn ?? DefaultFadeIn(), fadeOut ?? DefaultFadeOut());
        }

        /// <summary>清除运行时临时切歌，交叉淡切回当前阶段/地图对应的预设音轨。</summary>
        public void ClearOverride()
        {
            if (IsDisposed || !_hasOverride) return;
            _hasOverride = false;
            _overrideTrack = default;
            RefreshTrack();
        }

        private async UniTask LoadDefaultPresetAsync()
        {
            AssetLease<AmbientMusicPreset> lease = null;
            try
            {
                lease = await _content.AcquireAsync<AmbientMusicPreset>(AmbientMusicPreset.DefaultAssetLocation);
            }
            catch (Exception ex)
            {
                lease?.Dispose();
                Log.Warning($"BGM/环境音预设加载失败（{AmbientMusicPreset.DefaultAssetLocation}），背景音轨降级：{ex.Message}", GameLogTags.View);
                return;
            }

            if (IsDisposed || _audio.IsShutdown || lease == null || lease.Asset == null)
            {
                lease?.Dispose();
                return;
            }

            _defaultPresetLease = lease;
            if (_preset == null)
                AttachPreset(lease.Asset);
        }

        private void AttachPreset(AmbientMusicPreset preset)
        {
            if (ReferenceEquals(_preset, preset))
            {
                RefreshTrack();
                return;
            }

            if (_preset != null)
                _preset.Changed -= OnPresetChanged;

            _preset = preset;
            if (_preset != null)
                _preset.Changed += OnPresetChanged;

            RefreshTrack();
        }

        private void OnStageChanged(ProcedureStageChangedEvent evt)
        {
            if (IsDisposed || evt == null) return;
            _currentStage = (ProcedureId)evt.StageId;
            RefreshTrack();
        }

        private void OnBattleMapLoaded(BattleMapLoadedEvent evt)
        {
            if (IsDisposed || evt == null) return;
            _currentMapId = evt.MapId;
            if (_currentStage == ProcedureId.Battle)
                RefreshTrack();
        }

        private void OnPresetChanged()
        {
            if (IsDisposed || _hasOverride) return;
            RefreshTrack();
        }

        private void RefreshTrack()
        {
            if (IsDisposed || _audio.IsShutdown) return;

            if (_hasOverride)
            {
                ApplyTrack(_overrideTrack, DefaultFadeIn(), DefaultFadeOut());
                return;
            }

            if (_preset == null)
            {
                StopActive(DefaultFadeOut());
                return;
            }

            AmbientTrackSpec desired = default;
            if (_currentStage == ProcedureId.Main)
                desired = _preset.ResolveLobbyTrack();
            else if (_currentStage == ProcedureId.Battle)
                desired = _preset.ResolveBattleTrack(_currentMapId);

            ApplyTrack(desired, _preset.FadeInSeconds, _preset.FadeOutSeconds);
        }

        private void ApplyTrack(AmbientTrackSpec spec, float fadeIn, float fadeOut)
        {
            if (!spec.Enabled || spec.Clip == null || spec.Volume <= 0f)
            {
                StopActive(fadeOut);
                return;
            }

            if (ReferenceEquals(_activeClip, spec.Clip) && _activeHandle != 0)
            {
                _audio.SetHandleVolume(_activeHandle, spec.Volume);
                return;
            }

            int oldHandle = _activeHandle;
            _activeClip = spec.Clip;
            _activeHandle = _audio.Play(AudioService.Group.Bgm, spec.Clip, spec.Volume, loop: true, priority: 0, fadeIn: fadeIn);
            if (oldHandle != 0)
                _audio.Stop(oldHandle, fadeOut: fadeOut);
        }

        private void StopActive(float fadeOut)
        {
            if (_activeHandle != 0 && !_audio.IsShutdown)
                _audio.Stop(_activeHandle, fadeOut: fadeOut);
            _activeHandle = 0;
            _activeClip = null;
        }

        private float DefaultFadeIn() => _preset != null ? _preset.FadeInSeconds : 1.2f;
        private float DefaultFadeOut() => _preset != null ? _preset.FadeOutSeconds : 0.8f;

        protected override void OnDispose()
        {
            if (_preset != null)
                _preset.Changed -= OnPresetChanged;
            _preset = null;
            if (_activeHandle != 0 && !_audio.IsShutdown)
                _audio.Stop(_activeHandle);
            _activeHandle = 0;
            _activeClip = null;
            _defaultPresetLease?.Dispose();
            _defaultPresetLease = null;
        }
    }
}
