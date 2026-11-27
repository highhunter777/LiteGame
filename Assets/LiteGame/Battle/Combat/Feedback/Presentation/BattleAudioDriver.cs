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
    /// 对局音效驱动（帧事件路由 HitFeedbackDispatcher 的消费者）：
    /// 按武器表解析开火音与切枪音（本地 2D / 远端 3D），并承接命中、爆头与死亡音效。
    /// </summary>
    public sealed class BattleAudioDriver : IHitFeedbackConsumer, IDisposable
    {
        public const string FireClipLocation = "Assets/ShareResource/Sound/Weapon/Fire/sfx_gun_fire_rifle_01.wav";
        public const string HitClipLocation = "Assets/ShareResource/Sound/Impact/Hit/sfx_hit_generic_01.wav";
        public const string CritClipLocation = "Assets/ShareResource/Sound/Impact/Hit/sfx_hit_flesh_01.mp3";
        public const string DeathClipLocation = "Assets/ShareResource/Sound/Character/Vocal/sfx_char_death_01.wav";

        public const string LocalFireVoice = "gun_fire_local";
        public const string RemoteFireVoicePrefix = "gun_fire_remote_";
        public const int LocalFirePriority = 1;

        private readonly AudioService _audio;
        private readonly AudioClip _fire;
        private readonly AudioClip _hit;
        private readonly AudioClip _crit;
        private readonly AudioClip _death;
        private readonly BattleEntityView _view;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly Func<string, AudioClip> _clipResolver;
        private readonly bool[] _wasSwitching = new bool[SimConstants.MaxEntities];
        private bool _disposed;

        private readonly Dictionary<string, int> _voices = new Dictionary<string, int>(8);

        public int RoutedCount { get; private set; }

        public BattleAudioDriver(AudioService audio, AudioClip fire, AudioClip hit, AudioClip crit, AudioClip death,
            BattleEntityView view = null, WeaponPresentationCatalog weaponPresentation = null,
            Func<string, AudioClip> clipResolver = null)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _fire = fire;
            _hit = hit;
            _crit = crit;
            _death = death;
            _view = view;
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
            _clipResolver = clipResolver;
        }

        /// <summary>轮询槽位切枪态上升沿，播放目标武器的表配切枪机械音。</summary>
        public void Tick()
        {
            if (_disposed || _view == null || _clipResolver == null) return;

            for (int slot = 0; slot < _wasSwitching.Length; slot++)
            {
                bool switching = !_view.IsDead(slot) && _view.IsSwitchingWeapon(slot);
                if (switching && !_wasSwitching[slot])
                    PlayEquipSfx(slot);
                _wasSwitching[slot] = switching;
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
                        Track(LocalFireVoice, _audio.PlayRetrigger(AudioService.Group.Effect, LocalFireVoice, fireClip,
                            priority: LocalFirePriority));
                    else if (ctx.Slot >= 0)
                        Track(RemoteFireVoicePrefix + ctx.Slot, _audio.PlayRetrigger(AudioService.Group.Effect,
                            RemoteFireVoicePrefix + ctx.Slot, fireClip, 0.6f, position: ctx.WorldPos));
                    else
                        _audio.Play3D(AudioService.Group.Effect, fireClip, ctx.WorldPos, 0.6f);
                    break;

                case FrameEventKind.Crit:
                    RoutedCount++;
                    if (_crit != null) _audio.Play3D(AudioService.Group.Effect, _crit, ctx.WorldPos, 0.9f);
                    break;

                case FrameEventKind.Hit:
                    RoutedCount++;
                    if (_hit != null) _audio.Play3D(AudioService.Group.Effect, _hit, ctx.WorldPos, 0.9f);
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
                && _weaponPresentation.TryGet(defId, out WeaponVisualSpec spec)
                && !string.IsNullOrEmpty(spec.FireSfxLocation))
            {
                AudioClip clip = _clipResolver(spec.FireSfxLocation);
                if (clip != null) return clip;
            }
            return _fire;
        }

        private void PlayEquipSfx(int slot)
        {
            if (!_view.TryGetWeaponDefId(slot, out int defId)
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

        private void Track(string voiceKey, int handle)
        {
            if (handle != 0) _voices[voiceKey] = handle;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var pair in _voices) _audio.Stop(pair.Value);
            _voices.Clear();
            Array.Clear(_wasSwitching, 0, _wasSwitching.Length);
        }
    }
}
