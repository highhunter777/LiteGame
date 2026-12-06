using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Loading;
using LiteGame.App.Config;
using LiteGame.App.Contracts;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using LiteGame.HotFramework.Audio;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Anim;
using LiteGame.HotFramework.UI.Audio;
using LiteGame.HotFramework.UI.Feedback;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;
using UnityEngine;

namespace LiteGame.App.UI
{
    /// <summary>客户端 UI 运行时组：构造即就绪（含导航、反馈、模态登记与默认音效预设），退出时按依赖逆序释放。</summary>
    internal sealed class UIRuntime : IDisposable
    {
        private readonly IContentService _content;
        private readonly IConfigService _config;
        private readonly GameSettings _settings;
        private readonly IEventBus _events;
        private readonly AudioService _audio;

        private ILocalizationService _locale;
        private IEventSubscription _languageSub;
        private AssetLease<UIAudioPreset> _audioPresetLease;
        private bool _disposed;

        internal UIRuntime(
            IContentService content,
            IConfigService config,
            GameSettings settings,
            IUIClock clock,
            IEventBus events,
            AudioService audio)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _audio = audio;

            Presenters = new UIPresenterRegistry();

            UIService ui = new UIService(Directory,
                loadPrefab: LoadPrefabLeaseAsync,
                transitionStrategy: new TacticalAdaptiveTransition(),
                localeProvider: GetLocale,
                showToast: text => (Feedback ?? throw new InvalidOperationException("反馈服务尚未装配")).ShowToast(text),
                events: _events,
                playUiAudio: PlayUiAudio,
                presenters: Presenters);

            try
            {
                UI = ui;
                ui.AddBackInterceptor(() =>
                {
                    if (ui.IsModalOpen) return false;
                    return ui.TryGetBackTarget(out int topId)
                        && (topId == PageIds.Page_Lobby || topId == PageIds.Page_Login);
                });
                ui.PlatformBack = () => ui.BackAsync();
                ClockDriver = new DotweenUIClockDriver(clock ?? throw new ArgumentNullException(nameof(clock)));
                Feedback = new FeedbackService(ui, FeedbackConfiguration.Create());

                UI.RegisterModal(Feedback.ErrorFormId);
                UI.RegisterModal(Feedback.ConfirmFormId);

                _languageSub = _events.Subscribe<LanguageSettingsChangedEvent>(evt =>
                {
                    if (!_disposed && evt != null) GetLocale()?.SetLocale(evt.Language);
                });

                if (_audio != null)
                    LoadDefaultAudioPresetAsync().ForgetLogged("UIRuntime.audioPreset");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal UIService UI { get; private set; }
        internal UIPresenterRegistry Presenters { get; }
        internal FeedbackService Feedback { get; private set; }
        internal DotweenUIClockDriver ClockDriver { get; private set; }
        internal UIPageDirectory Directory => UIPageDirectory.Instance;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _languageSub?.Dispose();
            _languageSub = null;
            using var feedback = Feedback;
            UIService ui = UI;
            UI = null;
            try { ui?.Dispose(); }
            finally
            {
                if (ui != null) ui.PlatformBack = null;
                Feedback = null;
                ClockDriver = null;
                _locale = null;
                _audioPresetLease?.Dispose();
                _audioPresetLease = null;
            }
        }

        private async UniTask LoadDefaultAudioPresetAsync()
        {
            try
            {
                AssetLease<UIAudioPreset> lease = await _content.AcquireAsync<UIAudioPreset>(UIAudioPreset.DefaultAssetLocation);
                if (_disposed)
                {
                    lease?.Dispose();
                    return;
                }
                _audioPresetLease?.Dispose();
                _audioPresetLease = lease;
            }
            catch (Exception ex)
            {
                Log.Warning($"UI 默认音效预设加载失败，UI 音效静默降级：{ex.Message}", GameLogTags.View);
            }
        }

        private void PlayUiAudio(UISoundKind kind, UIAudioPreset overridePreset)
        {
            if (_disposed || _audio == null || _audio.IsShutdown || kind == UISoundKind.None) return;
            UIAudioPreset preset = overridePreset != null ? overridePreset : _audioPresetLease?.Asset;
            if (preset == null) return;
            AudioClip clip = preset.Resolve(kind);
            if (clip == null) return;
            _audio.Play(AudioService.Group.UI, clip, preset.Volume);
        }

        private ILocalizationService GetLocale()
        {
            if (_locale == null)
            {
                var catalog = new LocalizationCatalog(LanguageOptions.Default, LanguageOptions.Default);
                foreach (cfg.LTextEntry row in _config.Tables.TbLText.DataList)
                {
                    if (row == null || string.IsNullOrEmpty(row.Key)) continue;
                    catalog.Add(row.Key, LanguageOptions.Default, row.Zh ?? string.Empty);
                    catalog.Add(row.Key, LanguageOptions.English, row.En ?? string.Empty);
                }
                var locale = new LocalizationService(catalog,
                    _settings.Language.Get(), DevBuildFacts.IsDevelopment, _events);
                locale.OnMissingKey = key => Log.Warning($"LText 缺 key:{key}", GameLogTags.LText);
                _locale = locale;
            }
            return _locale;
        }

        private async UniTask<IUIPrefabLease> LoadPrefabLeaseAsync(string location, CancellationToken ct)
        {
            var lease = await _content.AcquireAsync<GameObject>(location, ct: ct);
            return new ContentPrefabLease(lease);
        }
    }

    /// <summary>反馈页面与默认中文文案。</summary>
    public static class FeedbackConfiguration
    {
        public static FeedbackOptions Create()
            => new FeedbackOptions(
                PageIds.Tmp_Dialog_201, PageIds.Tmp_Dialog_206, PageIds.Tmp_Loading, PageIds.Tmp_Toast,
                loadingMessage: "加载中…", retryText: "重试", confirmText: "确认", exitText: "退出");
    }
}
