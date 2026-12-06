using System;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.Business.Settings.Preferences.Presentation
{
    public readonly struct SettingsDropdownOptionsState
    {
        public readonly IReadOnlyList<string> Quality;
        public readonly IReadOnlyList<string> DisplayModes;
        public readonly IReadOnlyList<string> VSync;
        public readonly IReadOnlyList<string> AdsModes;
        public readonly IReadOnlyList<string> ShoulderSides;
        public readonly IReadOnlyList<string> FrameRates;
        public readonly IReadOnlyList<string> Languages;
        public readonly int SelectedLanguageIndex;

        public SettingsDropdownOptionsState(
            IReadOnlyList<string> quality,
            IReadOnlyList<string> displayModes,
            IReadOnlyList<string> vSync,
            IReadOnlyList<string> adsModes,
            IReadOnlyList<string> shoulderSides,
            IReadOnlyList<string> frameRates,
            IReadOnlyList<string> languages,
            int selectedLanguageIndex)
        {
            Quality = quality;
            DisplayModes = displayModes;
            VSync = vSync;
            AdsModes = adsModes;
            ShoulderSides = shoulderSides;
            FrameRates = frameRates;
            Languages = languages;
            SelectedLanguageIndex = selectedLanguageIndex;
        }
    }

    public readonly struct SettingsControlValuesState
    {
        public readonly float Volume;
        public readonly bool SoundEnabled;
        public readonly int QualityIndex;
        public readonly int DisplayModeIndex;
        public readonly int FrameRateIndex;
        public readonly int VSyncIndex;
        public readonly float LookSensitivity;
        public readonly float AdsSensitivity;
        public readonly string LookSensitivityLabel;
        public readonly string AdsSensitivityLabel;
        public readonly bool InvertLookY;
        public readonly int AdsModeIndex;
        public readonly int ShoulderSideIndex;

        public SettingsControlValuesState(
            float volume,
            bool soundEnabled,
            int qualityIndex,
            int displayModeIndex,
            int frameRateIndex,
            int vSyncIndex,
            float lookSensitivity,
            float adsSensitivity,
            string lookSensitivityLabel,
            string adsSensitivityLabel,
            bool invertLookY,
            int adsModeIndex,
            int shoulderSideIndex)
        {
            Volume = volume;
            SoundEnabled = soundEnabled;
            QualityIndex = qualityIndex;
            DisplayModeIndex = displayModeIndex;
            FrameRateIndex = frameRateIndex;
            VSyncIndex = vSyncIndex;
            LookSensitivity = lookSensitivity;
            AdsSensitivity = adsSensitivity;
            LookSensitivityLabel = lookSensitivityLabel;
            AdsSensitivityLabel = adsSensitivityLabel;
            InvertLookY = invertLookY;
            AdsModeIndex = adsModeIndex;
            ShoulderSideIndex = shoulderSideIndex;
        }
    }

    public interface ISettingsPageView : IUIPageView
    {
        event Action<int> TabSelected;
        event Action<float> VolumeChanged;
        event Action<bool> SoundChanged;
        event Action<int> QualityChanged;
        event Action<int> DisplayModeChanged;
        event Action<int> ResolutionChanged;
        event Action<int> FrameRateChanged;
        event Action<int> VSyncChanged;
        event Action<float> LookSensitivityChanged;
        event Action<float> AdsSensitivityChanged;
        event Action<bool> InvertLookYChanged;
        event Action<int> AdsModeChanged;
        event Action<int> ShoulderSideChanged;
        event Action<int> LanguageChanged;
        event Action ResetDefaultsClicked;
        event Action ExitMatchClicked;
        event Action CloseClicked;

        void SetStaticLabels(string version);
        void SetReadOnlyFacts(string accountId, string serverUrl);
        void SetExitMatchState(bool visible, string exitKey, bool interactable);
        void SelectTab(int oneBasedTab, bool updateTabGroupSilent);
        void SetDisplayLocks(bool locked);
        void RenderDropdownOptions(in SettingsDropdownOptionsState options);
        void RenderResolutionOptions(IReadOnlyList<string> options, int selectedIndex, bool interactable);
        void RenderControlValues(in SettingsControlValuesState values);
        void RenderSensitivityLabels(string lookLabel, string adsLabel);
    }

    /// <summary>设置页纯 C# Presenter：承接五页签设置读写、确认弹窗编排、对局锁定与退出落盘。</summary>
    public sealed class SettingsPresenter : PagePresenterBase<ISettingsPageView>
    {
        private static readonly string[] QualityKeys =
            { "UI.Settings.Quality.Low", "UI.Settings.Quality.Medium", "UI.Settings.Quality.High" };
        private static readonly int[] DisplayModeValues = { 0, 1, 2 };
        private static readonly string[] DisplayModeKeys =
        {
            "UI.Settings.DisplayMode.Fullscreen", "UI.Settings.DisplayMode.Borderless", "UI.Settings.DisplayMode.Windowed",
        };
        private static readonly int[] VSyncValues = { -1, 1, 0 };
        private static readonly string[] VSyncKeys = { "UI.Settings.FollowPreset", "Common.On", "Common.Off" };
        private static readonly int[] AdsModeValues = { 0, 1 };
        private static readonly string[] AdsModeKeys = { "UI.Settings.AdsMode.Hold", "UI.Settings.AdsMode.Toggle" };
        private static readonly int[] ShoulderSideValues = { 0, 1 };
        private static readonly string[] ShoulderSideKeys = { "UI.Settings.ShoulderSide.Right", "UI.Settings.ShoulderSide.Left" };

        private const int TabCount = 5;
        private const int WindowedMode = 2;

        private readonly ISettingsPagePort _settings;
        private readonly IAccountLogin _account;
        private readonly IConfirmDialog _confirm;
        private readonly IBattleTerminator _terminator;

        private bool _exitable;
        private bool _leaving;

        public SettingsPresenter(ISettingsPagePort settings, IAccountLogin account,
            IConfirmDialog confirm, IBattleTerminator terminator)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _account = account ?? throw new ArgumentNullException(nameof(account));
            _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
            _terminator = terminator ?? throw new ArgumentNullException(nameof(terminator));
        }

        protected override void OnShow(IUIData data)
        {
            View.SetStaticLabels(_account.Version);

            var pageData = data as SettingsPageData;
            _exitable = pageData != null && pageData.BattleExit;
            _leaving = false;
            string exitKey = pageData != null && !string.IsNullOrEmpty(pageData.ExitKey)
                ? pageData.ExitKey
                : "UI.Settings.Exit";
            View.SetExitMatchState(_exitable, exitKey, interactable: true);
            View.SetReadOnlyFacts(_account.AccountId, _account.ServerUrl);

            int tab = _settings.LastTab + 1;
            if (tab < 1 || tab > TabCount) tab = 1;
            View.SelectTab(tab, updateTabGroupSilent: true);

            PushAllOptions();
            RefreshControls();
            View.SetDisplayLocks(_exitable);

            Action<float> onVolume = v => _settings.SetVolume(v);
            Action<bool> onSound = on => _settings.SetSoundEnabled(on);
            Action<int> onQuality = i => _settings.SetQuality(i);
            Action<int> onResolution = i => _settings.SetResolutionIndex(i);
            Action<int> onFrameRate = i => _settings.SetFrameRate(_settings.FrameRateOption(i));
            Action<int> onVSync = i => _settings.SetVSync(VSyncValues[i]);
            Action<bool> onInvertY = on => _settings.SetInvertLookY(on);
            Action<int> onAdsMode = i => _settings.SetAdsMode(AdsModeValues[i]);
            Action<int> onShoulder = i => _settings.SetShoulderSide(ShoulderSideValues[i]);
            Action onReset = () => ConfirmResetAsync().ForgetLogged("SettingsPresenter.reset");
            Action onExit = () => ConfirmExitAsync().ForgetLogged("SettingsPresenter.exit");

            View.TabSelected += OnTabSelected;
            View.VolumeChanged += onVolume;
            View.SoundChanged += onSound;
            View.QualityChanged += onQuality;
            View.DisplayModeChanged += OnDisplayModeChanged;
            View.ResolutionChanged += onResolution;
            View.FrameRateChanged += onFrameRate;
            View.VSyncChanged += onVSync;
            View.LookSensitivityChanged += OnLookSensitivityChanged;
            View.AdsSensitivityChanged += OnAdsSensitivityChanged;
            View.InvertLookYChanged += onInvertY;
            View.AdsModeChanged += onAdsMode;
            View.ShoulderSideChanged += onShoulder;
            View.LanguageChanged += OnLanguageSelected;
            View.ResetDefaultsClicked += onReset;
            View.ExitMatchClicked += onExit;
            View.CloseClicked += CloseWithSave;

            TrackUnbind(() =>
            {
                View.TabSelected -= OnTabSelected;
                View.VolumeChanged -= onVolume;
                View.SoundChanged -= onSound;
                View.QualityChanged -= onQuality;
                View.DisplayModeChanged -= OnDisplayModeChanged;
                View.ResolutionChanged -= onResolution;
                View.FrameRateChanged -= onFrameRate;
                View.VSyncChanged -= onVSync;
                View.LookSensitivityChanged -= OnLookSensitivityChanged;
                View.AdsSensitivityChanged -= OnAdsSensitivityChanged;
                View.InvertLookYChanged -= onInvertY;
                View.AdsModeChanged -= onAdsMode;
                View.ShoulderSideChanged -= onShoulder;
                View.LanguageChanged -= OnLanguageSelected;
                View.ResetDefaultsClicked -= onReset;
                View.ExitMatchClicked -= onExit;
                View.CloseClicked -= CloseWithSave;
            });
        }

        protected override void OnHide()
        {
            _settings.Save();
            _leaving = false;
        }

        protected override void OnLanguageChanged()
        {
            PushAllOptions();
        }

        private void OnTabSelected(int tabIndex)
        {
            int oneBased = tabIndex + 1;
            if (oneBased < 1 || oneBased > TabCount) oneBased = 1;
            View.SelectTab(oneBased, updateTabGroupSilent: false);
            _settings.SetLastTab(oneBased - 1);
        }

        private void OnDisplayModeChanged(int index)
        {
            if (index < 0 || index >= DisplayModeValues.Length) return;
            _settings.SetDisplayMode(DisplayModeValues[index]);
            RefreshResolutionRow();
        }

        private void OnLookSensitivityChanged(float value)
        {
            _settings.SetLookSensitivity(value);
            View.RenderSensitivityLabels(Percent(_settings.LookSensitivity), Percent(_settings.AdsSensitivity));
        }

        private void OnAdsSensitivityChanged(float value)
        {
            _settings.SetAdsSensitivity(value);
            View.RenderSensitivityLabels(Percent(_settings.LookSensitivity), Percent(_settings.AdsSensitivity));
        }

        private void OnLanguageSelected(int index)
        {
            _settings.SetLanguage(LanguageOptions.CodeAt(index));
            Locale?.SetLocale(_settings.Language);
            PushAllOptions();
        }

        private void PushAllOptions()
        {
            var quality = TranslateKeys(QualityKeys);
            var modes = TranslateKeys(DisplayModeKeys);
            var vsync = TranslateKeys(VSyncKeys);
            var adsModes = TranslateKeys(AdsModeKeys);
            var shoulders = TranslateKeys(ShoulderSideKeys);

            int fpsCount = _settings.FrameRateOptionCount;
            var frameRates = new string[fpsCount];
            for (int i = 0; i < fpsCount; i++)
            {
                int cap = _settings.FrameRateOption(i);
                frameRates[i] = cap == 0
                    ? Translate("UI.Settings.FrameRate.Unlimited")
                    : cap.ToString(CultureInfo.InvariantCulture);
            }

            var locales = new string[LanguageOptions.Count];
            for (int i = 0; i < LanguageOptions.Count; i++)
                locales[i] = Translate(LanguageOptions.LabelKeyAt(i));

            View.RenderDropdownOptions(new SettingsDropdownOptionsState(
                quality, modes, vsync, adsModes, shoulders, frameRates, locales,
                LanguageOptions.IndexOf(_settings.Language)));
            RefreshResolutionRow();
        }

        private void RefreshResolutionRow()
        {
            if (_settings.DisplayMode != WindowedMode)
            {
                View.RenderResolutionOptions(
                    new[] { Translate("UI.Settings.Resolution.FollowDisplay") },
                    selectedIndex: 0,
                    interactable: false);
                return;
            }

            int count = _settings.ResolutionCount();
            var options = new string[count];
            for (int i = 0; i < count; i++) options[i] = _settings.ResolutionLabel(i);
            int index = _settings.ResolutionIndex;
            View.RenderResolutionOptions(options, index >= 0 ? index : 0, interactable: !_exitable);
        }

        private void RefreshControls()
        {
            View.RenderControlValues(new SettingsControlValuesState(
                volume: _settings.Volume,
                soundEnabled: _settings.SoundEnabled,
                qualityIndex: _settings.Quality,
                displayModeIndex: IndexOf(DisplayModeValues, _settings.DisplayMode, 1),
                frameRateIndex: FrameRateIndex(),
                vSyncIndex: IndexOf(VSyncValues, _settings.VSync, 0),
                lookSensitivity: _settings.LookSensitivity,
                adsSensitivity: _settings.AdsSensitivity,
                lookSensitivityLabel: Percent(_settings.LookSensitivity),
                adsSensitivityLabel: Percent(_settings.AdsSensitivity),
                invertLookY: _settings.InvertLookY,
                adsModeIndex: IndexOf(AdsModeValues, _settings.AdsMode, 0),
                shoulderSideIndex: IndexOf(ShoulderSideValues, _settings.ShoulderSide, 0)));
            RefreshResolutionRow();
        }

        private async UniTask ConfirmResetAsync()
        {
            int generation = DisplayGeneration;
            bool ok = await _confirm.ShowAsync(
                Translate("UI.Settings.ResetConfirmTitle"),
                Translate("UI.Settings.ResetConfirmMessage"),
                Translate("Common.Confirm"),
                Translate("Common.Cancel"));
            if (!ok || !IsDisplayCurrent(generation)) return;

            _settings.ResetDefaults();
            Locale?.SetLocale(_settings.Language);
            PushAllOptions();
            RefreshControls();
        }

        private async UniTask ConfirmExitAsync()
        {
            if (_leaving) return;
            _leaving = true;
            View.SetExitMatchState(_exitable, null, interactable: false);
            int generation = DisplayGeneration;
            bool ok = await _confirm.ShowAsync(
                Translate("UI.Settings.ExitConfirmTitle"),
                Translate("UI.Settings.ExitConfirmMessage"),
                Translate("Common.Confirm"),
                Translate("Common.Cancel"));
            if (!IsDisplayCurrent(generation)) return;
            _leaving = false;
            View.SetExitMatchState(_exitable, null, interactable: true);
            if (!ok) return;
            _terminator.LeaveMatch();
        }

        private void CloseWithSave()
        {
            _settings.Save();
            CloseSelf();
        }

        private string[] TranslateKeys(string[] keys)
        {
            var result = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++) result[i] = Translate(keys[i]);
            return result;
        }

        private int FrameRateIndex()
        {
            int current = _settings.FrameRate;
            int count = _settings.FrameRateOptionCount;
            for (int i = 0; i < count; i++)
                if (_settings.FrameRateOption(i) == current) return i;
            return 0;
        }

        private static int IndexOf(int[] list, int value, int fallback)
        {
            for (int i = 0; i < list.Length; i++)
                if (list[i] == value) return i;
            return fallback;
        }

        private static string Percent(float value)
            => ((int)(value * 100f + 0.5f)).ToString(CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>设置页导航数据：对局中打开（battleExit）= 显示类置灰并给退场钮；exitKey 覆盖退场文案。</summary>
    public sealed class SettingsPageData : IUIData
    {
        public readonly bool BattleExit;
        public readonly string ExitKey;

        public SettingsPageData(bool battleExit, string exitKey = null)
        {
            BattleExit = battleExit;
            ExitKey = exitKey;
        }
    }
}
