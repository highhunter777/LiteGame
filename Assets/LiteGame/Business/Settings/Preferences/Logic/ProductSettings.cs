using System;
using System.Collections.Generic;
using LiteFramework.Core.Event;
using LiteFramework.Services.Settings;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using UnityEngine;

namespace LiteGame.Business.Settings.Preferences.Logic
{
    /// <summary>
    /// 设置门面本体：四组设置的读写，跨模块生效（音频/视角/语言）经事件总线领域队列广播。
    /// </summary>
    public sealed class ProductSettings : ISettingsPagePort
    {
        /// <summary>UI 画质档数（低/中/高）；GameSettings.Quality 值域 0..3，UI 只暴露 0..2。</summary>
        public const int UIQualityTiers = GraphicsSettingsApplier.UIQualityTiers;

        private readonly GameSettings _settings;
        private readonly SettingService _store;
        private readonly IEventBus _events;
        private readonly GraphicsSettingsApplier _graphics;
        private readonly DisplaySettingsApplier _display;
        private readonly LookPreferences _look;
        private readonly bool _isMobilePlatform;

        private IReadOnlyList<DisplayResolution> _resolutionSnapshot;   // 一次页面会话内复用（Screen.resolutions 每次都分配）

        /// <param name="look">视角偏好单实例（订阅 <see cref="LookPreferencesChangedEvent"/> 同步刷新）。</param>
        public ProductSettings(GameSettings settings, SettingService store, IEventBus events, LookPreferences look = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _graphics = new GraphicsSettingsApplier();
            _display = new DisplaySettingsApplier();
            _look = look;
            _isMobilePlatform = Application.isMobilePlatform;
            ApplyAll();
        }

        /// <summary>对局视图装配时注入的视角偏好实例。</summary>
        public LookPreferences Look => _look;

        // ---- 音频 ----。

        public float Volume => _settings.MasterVolume.Get();

        public void SetVolume(float value01)
        {
            _settings.MasterVolume.Set(value01);            // 值域 clamp 在 Setting<float> 内（0..1）
            PublishAudioChanged();
        }

        public bool SoundEnabled => _settings.SoundEnabled.Get();

        public void SetSoundEnabled(bool on)
        {
            _settings.SoundEnabled.Set(on);
            PublishAudioChanged();
        }

        // ---- 图形 ----。

        /// <summary>UI 画质档（0=低 / 1=中 / 2=高）。</summary>
        public int Quality => _graphics.Quality(_settings);

        public void SetQuality(int tier) => _graphics.SetQuality(_settings, tier);

        // ---- 显示 ----。

        /// <summary>当前平台是否支持窗口类设置（模式/分辨率/垂直同步）；移动端为 false。</summary>
        public bool SupportsWindowSettings => _display.SupportsWindowSettings;

        /// <summary>显示模式（0 独占全屏 / 1 无边框 / 2 窗口）。</summary>
        public int DisplayMode => DisplayOptions.SnapMode(_settings.DisplayMode.Get());

        public void SetDisplayMode(int mode) => _display.SetMode(_settings, mode);

        public int ResolutionCount()
        {
            _resolutionSnapshot = _display.Resolutions();
            return _resolutionSnapshot.Count;
        }

        public string ResolutionLabel(int index)
        {
            if (_resolutionSnapshot == null) _resolutionSnapshot = _display.Resolutions();
            return index >= 0 && index < _resolutionSnapshot.Count ? _resolutionSnapshot[index].Label : string.Empty;
        }

        /// <summary>当前分辨率列表下标；-1 = 未指定（窗口用默认尺寸）。</summary>
        public int ResolutionIndex => _display.IndexOf(_settings);

        public void SetResolutionIndex(int index)
        {
            _display.SetResolutionIndex(_settings, index);
            _resolutionSnapshot = null;
        }

        public int FrameRateOptionCount => FrameRateOptions.For(_isMobilePlatform).Count;

        public int FrameRateOption(int index)
        {
            IReadOnlyList<int> options = FrameRateOptions.For(_isMobilePlatform);
            return index >= 0 && index < options.Count ? options[index] : FrameRateOptions.DefaultFor(_isMobilePlatform);
        }

        public int FrameRate => _settings.FrameRate.Get();

        public void SetFrameRate(int cap) => _display.SetFrameRate(_settings, cap);

        public int VSync => DisplayOptions.SnapVSync(_settings.VSync.Get());

        public void SetVSync(int value) => _display.SetVSync(_settings, value);

        // ---- 控制 ----。

        public float LookSensitivity => _settings.LookSensitivity.Get();

        public void SetLookSensitivity(float multiplier)
        {
            _settings.LookSensitivity.Set(multiplier);      // 值域 clamp 在 Setting<float> 内
            PublishLookChanged();
        }

        public float AdsSensitivity => _settings.AdsSensitivity.Get();

        public void SetAdsSensitivity(float multiplier)
        {
            _settings.AdsSensitivity.Set(multiplier);
            PublishLookChanged();
        }

        public bool InvertLookY => _settings.InvertLookY.Get();

        public void SetInvertLookY(bool on)
        {
            _settings.InvertLookY.Set(on);
            PublishLookChanged();
        }

        public int AdsMode => ControlOptions.SnapAdsMode(_settings.AdsMode.Get());

        public void SetAdsMode(int mode)
        {
            _settings.AdsMode.Set(ControlOptions.SnapAdsMode(mode));
            PublishLookChanged();
        }

        public int ShoulderSide => ControlOptions.SnapShoulderSide(_settings.ShoulderSide.Get());

        public void SetShoulderSide(int side)
        {
            _settings.ShoulderSide.Set(ControlOptions.SnapShoulderSide(side));
            PublishLookChanged();
        }

        // ---- 常规 ----。

        public string Language => _settings.Language.Get();

        public void SetLanguage(string language)
        {
            _settings.Language.Set(language);
            PublishLanguageChanged();
        }

        /// <summary>上次停留的页签（0..4；越界由 <see cref="GameSettings.LastTab"/> 钳制）。</summary>
        public int LastTab => _settings.LastTab.Get();

        public void SetLastTab(int index) => _settings.LastTab.Set(index);

        /// <summary>全部设置回默认并立即应用（跨模块消费方经领域事件刷新）。</summary>
        public void ResetDefaults()
        {
            _settings.ResetAll();
            ApplyAll();
            PublishLanguageChanged();
        }

        /// <summary>落盘（SettingService 脏标记协议——未改则零写入）。设置页 OnHide / 退出路径调用。</summary>
        public void Save() => _store.SaveIfDirty();

        /// <summary>全量应用（构造与恢复默认共用；顺序固定——画质档 → 显示，垂直同步依赖档位）。</summary>
        private void ApplyAll()
        {
            _graphics.Apply(_settings);
            _display.Apply(_settings);
            PublishAudioChanged();
            PublishLookChanged();
        }

        private void PublishAudioChanged()
        {
            if (!_events.IsDisposed)
                _events.PublishDomain(new AudioSettingsChangedEvent(_settings.MasterVolume.Get(), _settings.SoundEnabled.Get()));
        }

        private void PublishLookChanged()
        {
            if (!_events.IsDisposed)
                _events.PublishDomain(new LookPreferencesChangedEvent(
                    _settings.LookSensitivity.Get(), _settings.AdsSensitivity.Get(),
                    _settings.InvertLookY.Get(), AdsMode == ControlOptions.AdsModeToggle,
                    ShoulderSide == ControlOptions.ShoulderLeft));
        }

        private void PublishLanguageChanged()
        {
            if (!_events.IsDisposed)
                _events.PublishDomain(new LanguageSettingsChangedEvent(_settings.Language.Get()));
        }
    }
}
