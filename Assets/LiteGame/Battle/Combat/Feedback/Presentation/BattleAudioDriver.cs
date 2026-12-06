using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteGame.App.Contracts;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteSim.Combat.Events;
using LiteSim.Pipeline;
using System;
using System.Collections.Generic;
using UnityEngine;
using LiteGame.HotFramework.Audio;

namespace LiteGame.Battle.Combat.Feedback.Presentation
{
    /// <summary>
    /// 对局音效表现组件：订阅 Match EventBus 的 <see cref="HitFeedbackContext"/> 信号，
    /// 按武器表解析开火音与切枪音（本地 2D / 远端 3D），按 <see cref="WeaponReloadAudioPreset"/> 通用驱动分段换弹音效，
    /// 并承接命中、爆头与死亡音效。
    /// </summary>
    public sealed class BattleAudioDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Audio;
        public int Order => 10;

        public void Attach(IEventBus events, SubscriptionBag subscriptions)
        {
            if (events != null && !events.IsDisposed && subscriptions != null)
                events.SubscribeSignal<HitFeedbackContext>(subscriptions, OnHitFeedback);
        }
        public const string FireClipLocation = AssetKeys.Audio.DefaultFireClip;
        public const string HitClipLocation = AssetKeys.Audio.DefaultHitClip;
        public const string CritClipLocation = AssetKeys.Audio.DefaultCritClip;
        public const string DeathClipLocation = AssetKeys.Audio.DefaultDeathClip;

        public const int LocalFireVoiceKey = 1;
        public static int RemoteFireVoiceKey(int slot) => 1000 + slot;
        public const int LocalFirePriority = 1;

        private readonly AudioService _audio;
        private readonly AudioClip _fire;
        private readonly AudioClip _hit;
        private readonly AudioClip _crit;
        private readonly AudioClip _death;
        private readonly BattleEntityView _view;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly Func<string, AudioClip> _clipResolver;
        private readonly WeaponReloadAudioPreset _reloadPreset;

        private readonly bool[] _wasSwitching = new bool[SimConstants.MaxEntities];
        private readonly bool[] _wasReloading = new bool[SimConstants.MaxEntities];
        private readonly float[] _reloadElapsed = new float[SimConstants.MaxEntities];
        private readonly float[] _reloadDuration = new float[SimConstants.MaxEntities];
        private readonly int[] _reloadNextCueIndex = new int[SimConstants.MaxEntities];
        private readonly int[] _reloadHandles = new int[SimConstants.MaxEntities];
        private readonly ReloadAudioCue[][] _reloadActiveCues = new ReloadAudioCue[SimConstants.MaxEntities][];
        private bool _disposed;

        private readonly Dictionary<int, int> _voices = new Dictionary<int, int>(8);

        public int RoutedCount { get; private set; }

        public BattleAudioDriver(AudioService audio, AudioClip fire, AudioClip hit, AudioClip crit, AudioClip death,
            BattleEntityView view = null, WeaponPresentationCatalog weaponPresentation = null,
            Func<string, AudioClip> clipResolver = null, WeaponReloadAudioPreset reloadPreset = null)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _fire = fire;
            _hit = hit;
            _crit = crit;
            _death = death;
            _view = view;
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
            _clipResolver = clipResolver;
            _reloadPreset = reloadPreset;
        }

        /// <summary>轮询槽位切枪态与换弹态，按表配切枪音与 <see cref="WeaponReloadAudioPreset"/> 通用播放分段换弹音效（打断即停）。</summary>
        public void Tick(float deltaSeconds = 0f)
        {
            if (_disposed || _view == null) return;
            float dt = deltaSeconds > 0f ? deltaSeconds : Time.deltaTime;

            for (int slot = 0; slot < _wasSwitching.Length; slot++)
            {
                bool dead = _view.IsDead(slot);
                bool switching = !dead && _view.IsSwitchingWeapon(slot);
                if (switching && !_wasSwitching[slot])
                    PlayEquipSfx(slot);
                _wasSwitching[slot] = switching;

                bool reloading = !dead && _view.IsReloading(slot);
                if (reloading && !_wasReloading[slot])
                {
                    _reloadElapsed[slot] = 0f;
                    _reloadDuration[slot] = _view.TryGetReloadSeconds(slot, out float dur) && dur > 0.05f ? dur : 1.5f;
                    _reloadNextCueIndex[slot] = 0;
                    _reloadActiveCues[slot] = ResolveReloadCues(slot);
                    AdvanceReloadCues(slot, 0f);
                }
                else if (reloading)
                {
                    _reloadElapsed[slot] += dt;
                    float progress = Mathf.Clamp01(_reloadElapsed[slot] / _reloadDuration[slot]);
                    AdvanceReloadCues(slot, progress);
                }
                else if (_wasReloading[slot])
                {
                    if (_reloadHandles[slot] != 0 && _reloadElapsed[slot] < _reloadDuration[slot] * 0.88f)
                        _audio.Stop(_reloadHandles[slot]);
                    _reloadHandles[slot] = 0;
                    _reloadNextCueIndex[slot] = 0;
                    _reloadElapsed[slot] = 0f;
                    _reloadActiveCues[slot] = null;
                }
                _wasReloading[slot] = reloading;
            }
        }

        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (_disposed) return;

            switch (ctx.Kind)
            {
                case FrameEventKind.Fire:
                    RoutedCount++;
                    AudioClip fireClip = ResolveFireClip(ctx.Slot);
                    if (fireClip == null) return;
                    if (ctx.LocalRole == HitLocalRole.Caused)
                        Track(LocalFireVoiceKey, _audio.PlayRetrigger(AudioService.Group.Effect, LocalFireVoiceKey, fireClip,
                            priority: LocalFirePriority));
                    else if (ctx.Slot >= 0)
                    {
                        int remoteKey = RemoteFireVoiceKey(ctx.Slot);
                        Track(remoteKey, _audio.PlayRetrigger(AudioService.Group.Effect,
                            remoteKey, fireClip, 0.6f, position: ctx.WorldPos));
                    }
                    else
                        _audio.Play3D(AudioService.Group.Effect, fireClip, ctx.WorldPos, 0.6f);
                    break;

                case FrameEventKind.Crit:
                    RoutedCount++;
                    if (_crit != null)
                    {
                        if (ctx.LocalRole == HitLocalRole.Caused)
                            _audio.Play(AudioService.Group.Effect, _crit, 0.85f, priority: LocalFirePriority);
                        else
                            _audio.Play3D(AudioService.Group.Effect, _crit, ctx.WorldPos, 0.6f);
                    }
                    break;

                case FrameEventKind.Hit:
                    RoutedCount++;
                    if (_hit != null)
                    {
                        if (ctx.LocalRole == HitLocalRole.Caused)
                            _audio.Play(AudioService.Group.Effect, _hit, 0.72f, priority: LocalFirePriority);
                        else
                            _audio.Play3D(AudioService.Group.Effect, _hit, ctx.WorldPos, 0.55f);
                    }
                    break;

                case FrameEventKind.Death:
                    RoutedCount++;
                    if (_death != null) _audio.Play3D(AudioService.Group.Effect, _death, ctx.WorldPos);
                    break;
            }
        }

        private AudioClip ResolveFireClip(int slot)
        {
            if (_view != null && _clipResolver != null && slot >= 0
                && _view.TryGetWeaponDefId(slot, out int defId)
                && _weaponPresentation.TryGet(defId, out WeaponVisualSpec spec))
            {
                if (!string.IsNullOrEmpty(spec.FireSfxLocation))
                {
                    AudioClip clip = _clipResolver(spec.FireSfxLocation);
                    if (clip != null) return clip;
                }
                if (string.Equals(spec.Archetype, "melee", StringComparison.OrdinalIgnoreCase))
                    return null;
            }
            return _fire;
        }

        private void PlayEquipSfx(int slot)
        {
            if (_clipResolver == null
                || !_view.TryGetWeaponDefId(slot, out int defId)
                || !_weaponPresentation.TryGet(defId, out WeaponVisualSpec spec)
                || string.IsNullOrEmpty(spec.EquipSfxLocation))
                return;

            AudioClip clip = _clipResolver(spec.EquipSfxLocation);
            if (clip == null) return;

            if (_view.IsLocalSlot(slot))
                _audio.Play(AudioService.Group.Effect, clip, 0.85f);
            else if (_view.TryGetView(slot, out GameObject go) && go != null)
                _audio.Play3D(AudioService.Group.Effect, clip, go.transform.position, 0.55f);
        }

        private ReloadAudioCue[] ResolveReloadCues(int slot)
        {
            if (_reloadPreset == null) return null;
            string archetype = null;
            if (_view.TryGetWeaponDefId(slot, out int defId)
                && _weaponPresentation.TryGet(defId, out WeaponVisualSpec spec))
                archetype = spec.Archetype;
            return _reloadPreset.ResolveCues(archetype);
        }

        private void AdvanceReloadCues(int slot, float progress)
        {
            ReloadAudioCue[] cues = _reloadActiveCues[slot];
            if (cues == null || cues.Length == 0) return;

            while (_reloadNextCueIndex[slot] < cues.Length && progress >= cues[_reloadNextCueIndex[slot]].NormalizedTime)
            {
                ReloadAudioCue cue = cues[_reloadNextCueIndex[slot]++];
                if (cue.Clip == null) continue;
                float scale = cue.VolumeScale > 0f ? cue.VolumeScale : 1f;
                if (_reloadHandles[slot] != 0) _audio.Stop(_reloadHandles[slot]);
                if (_view.IsLocalSlot(slot))
                    _reloadHandles[slot] = _audio.Play(AudioService.Group.Effect, cue.Clip, 0.85f * scale);
                else if (_view.TryGetView(slot, out GameObject go) && go != null)
                    _reloadHandles[slot] = _audio.Play3D(AudioService.Group.Effect, cue.Clip, go.transform.position, 0.55f * scale);
            }
        }

        private void Track(int voiceKey, int handle)
        {
            if (handle != 0) _voices[voiceKey] = handle;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var pair in _voices) _audio.Stop(pair.Value);
            _voices.Clear();
            for (int i = 0; i < _reloadHandles.Length; i++)
                if (_reloadHandles[i] != 0) _audio.Stop(_reloadHandles[i]);
            Array.Clear(_reloadHandles, 0, _reloadHandles.Length);
            Array.Clear(_wasSwitching, 0, _wasSwitching.Length);
            Array.Clear(_wasReloading, 0, _wasReloading.Length);
            Array.Clear(_reloadElapsed, 0, _reloadElapsed.Length);
            Array.Clear(_reloadDuration, 0, _reloadDuration.Length);
            Array.Clear(_reloadNextCueIndex, 0, _reloadNextCueIndex.Length);
            Array.Clear(_reloadActiveCues, 0, _reloadActiveCues.Length);
        }
    }
}
