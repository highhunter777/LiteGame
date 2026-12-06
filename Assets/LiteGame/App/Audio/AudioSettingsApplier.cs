using System;
using LiteFramework.Core.Event;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using LiteGame.HotFramework.Audio;

namespace LiteGame.App.Audio
{
    /// <summary>
    /// 音频设置生效器：主音量 → 四组分组音量；订阅 <see cref="AudioSettingsChangedEvent"/> 领域事件生效。
    /// </summary>
    public sealed class AudioSettingsApplier : IDisposable
    {
        private readonly AudioService _audio;
        private readonly IEventSubscription _changedSub;

        public AudioSettingsApplier(AudioService audio, IEventBus events = null)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _changedSub = events?.Subscribe<AudioSettingsChangedEvent>(OnChanged);
        }

        /// <summary>幂等：同值重复应用不产生额外副作用（AudioService 侧设定值即覆盖）。</summary>
        public void Apply(GameSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            ApplyValues(settings.MasterVolume.Get(), settings.SoundEnabled.Get());
        }

        public void Dispose() => _changedSub?.Dispose();

        private void OnChanged(AudioSettingsChangedEvent evt)
        {
            if (evt == null) return;
            ApplyValues(evt.MasterVolume, evt.SoundEnabled);
        }

        private void ApplyValues(float master, bool sfx)
        {
            _audio.SetGroupVolume(AudioService.Group.Bgm, master);
            _audio.SetGroupVolume(AudioService.Group.Voice, master);
            _audio.SetGroupVolume(AudioService.Group.UI, master);
            _audio.SetGroupVolume(AudioService.Group.Effect, sfx ? master : 0f);
        }
    }
}
