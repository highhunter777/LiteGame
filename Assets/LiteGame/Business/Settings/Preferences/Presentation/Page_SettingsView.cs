using System;
using System.Collections.Generic;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Settings.Preferences.Presentation
{
    /// <summary>设置页纯 View：控件绑定、交互信号转发到 PageEvents 与五页签受控渲染。</summary>
    public sealed class Page_SettingsView : PageViewBase, ISettingsPageView
    {
        private static readonly string[] TabTextKeys =
        {
            "UI.Settings.Tab.Audio", "UI.Settings.Tab.Graphics", "UI.Settings.Tab.Display",
            "UI.Settings.Tab.Control", "UI.Settings.Tab.General",
        };

        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _exitMatchButton;
        [SerializeField] private Button _resetDefaultsButton;
        [SerializeField] private RectTransform _audioPanelContainer;
        [SerializeField] private RectTransform _controlPanelContainer;
        [SerializeField] private RectTransform _displayPanelContainer;
        [SerializeField] private RectTransform _generalPanelContainer;
        [SerializeField] private RectTransform _graphicsPanelContainer;
        [SerializeField] private Dropdown _adsModeDropdown;
        [SerializeField] private Dropdown _displayModeDropdown;
        [SerializeField] private Dropdown _frameRateDropdown;
        [SerializeField] private Dropdown _languageDropdown;
        [SerializeField] private Dropdown _qualityDropdown;
        [SerializeField] private Dropdown _resolutionDropdown;
        [SerializeField] private Dropdown _shoulderSideDropdown;
        [SerializeField] private Dropdown _vSyncDropdown;
        [SerializeField] private Slider _adsSensitivitySlider;
        [SerializeField] private Slider _lookSensitivitySlider;
        [SerializeField] private Slider _volumeSlider;
        [SerializeField] private ToggleTabGroup _settingsTabs;
        [SerializeField] private Toggle _invertLookYToggle;
        [SerializeField] private Toggle _soundToggle;
        [SerializeField] private TMP_Text _accountText;
        [SerializeField] private TMP_Text _adsModeText;
        [SerializeField] private TMP_Text _adsSensitivityText;
        [SerializeField] private TMP_Text _adsSensitivityValueText;
        [SerializeField] private TMP_Text _closeText;
        [SerializeField] private TMP_Text _displayModeText;
        [SerializeField] private TMP_Text _exitMatchText;
        [SerializeField] private TMP_Text _frameRateText;
        [SerializeField] private TMP_Text _invertLookYText;
        [SerializeField] private TMP_Text _languageText;
        [SerializeField] private TMP_Text _lookSensitivityText;
        [SerializeField] private TMP_Text _lookSensitivityValueText;
        [SerializeField] private TMP_Text _qualityText;
        [SerializeField] private TMP_Text _resetDefaultsText;
        [SerializeField] private TMP_Text _resolutionText;
        [SerializeField] private TMP_Text _serverAddressText;
        [SerializeField] private TMP_Text _shoulderSideText;
        [SerializeField] private TMP_Text _soundText;
        [SerializeField] private TMP_Text _tabAudioText;
        [SerializeField] private TMP_Text _tabControlText;
        [SerializeField] private TMP_Text _tabDisplayText;
        [SerializeField] private TMP_Text _tabGeneralText;
        [SerializeField] private TMP_Text _tabGraphicsText;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _vSyncText;
        [SerializeField] private TMP_Text _versionText;
        [SerializeField] private TMP_Text _volumeText;

        public event Action<int> TabSelected;
        public event Action<float> VolumeChanged;
        public event Action<bool> SoundChanged;
        public event Action<int> QualityChanged;
        public event Action<int> DisplayModeChanged;
        public event Action<int> ResolutionChanged;
        public event Action<int> FrameRateChanged;
        public event Action<int> VSyncChanged;
        public event Action<float> LookSensitivityChanged;
        public event Action<float> AdsSensitivityChanged;
        public event Action<bool> InvertLookYChanged;
        public event Action<int> AdsModeChanged;
        public event Action<int> ShoulderSideChanged;
        public event Action<int> LanguageChanged;
        public event Action ResetDefaultsClicked;
        public event Action ExitMatchClicked;
        public event Action CloseClicked;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_closeButton, nameof(_closeButton), reportMissing);
            Required(_exitMatchButton, nameof(_exitMatchButton), reportMissing);
            Required(_resetDefaultsButton, nameof(_resetDefaultsButton), reportMissing);
            Required(_audioPanelContainer, nameof(_audioPanelContainer), reportMissing);
            Required(_controlPanelContainer, nameof(_controlPanelContainer), reportMissing);
            Required(_displayPanelContainer, nameof(_displayPanelContainer), reportMissing);
            Required(_generalPanelContainer, nameof(_generalPanelContainer), reportMissing);
            Required(_graphicsPanelContainer, nameof(_graphicsPanelContainer), reportMissing);
            Required(_adsModeDropdown, nameof(_adsModeDropdown), reportMissing);
            Required(_displayModeDropdown, nameof(_displayModeDropdown), reportMissing);
            Required(_frameRateDropdown, nameof(_frameRateDropdown), reportMissing);
            Required(_languageDropdown, nameof(_languageDropdown), reportMissing);
            Required(_qualityDropdown, nameof(_qualityDropdown), reportMissing);
            Required(_resolutionDropdown, nameof(_resolutionDropdown), reportMissing);
            Required(_shoulderSideDropdown, nameof(_shoulderSideDropdown), reportMissing);
            Required(_vSyncDropdown, nameof(_vSyncDropdown), reportMissing);
            Required(_adsSensitivitySlider, nameof(_adsSensitivitySlider), reportMissing);
            Required(_lookSensitivitySlider, nameof(_lookSensitivitySlider), reportMissing);
            Required(_volumeSlider, nameof(_volumeSlider), reportMissing);
            Required(_settingsTabs, nameof(_settingsTabs), reportMissing);
            Required(_invertLookYToggle, nameof(_invertLookYToggle), reportMissing);
            Required(_soundToggle, nameof(_soundToggle), reportMissing);
            Required(_accountText, nameof(_accountText), reportMissing);
            Required(_adsModeText, nameof(_adsModeText), reportMissing);
            Required(_adsSensitivityText, nameof(_adsSensitivityText), reportMissing);
            Required(_adsSensitivityValueText, nameof(_adsSensitivityValueText), reportMissing);
            Required(_closeText, nameof(_closeText), reportMissing);
            Required(_displayModeText, nameof(_displayModeText), reportMissing);
            Required(_exitMatchText, nameof(_exitMatchText), reportMissing);
            Required(_frameRateText, nameof(_frameRateText), reportMissing);
            Required(_invertLookYText, nameof(_invertLookYText), reportMissing);
            Required(_languageText, nameof(_languageText), reportMissing);
            Required(_lookSensitivityText, nameof(_lookSensitivityText), reportMissing);
            Required(_lookSensitivityValueText, nameof(_lookSensitivityValueText), reportMissing);
            Required(_qualityText, nameof(_qualityText), reportMissing);
            Required(_resetDefaultsText, nameof(_resetDefaultsText), reportMissing);
            Required(_resolutionText, nameof(_resolutionText), reportMissing);
            Required(_serverAddressText, nameof(_serverAddressText), reportMissing);
            Required(_shoulderSideText, nameof(_shoulderSideText), reportMissing);
            Required(_soundText, nameof(_soundText), reportMissing);
            Required(_tabAudioText, nameof(_tabAudioText), reportMissing);
            Required(_tabControlText, nameof(_tabControlText), reportMissing);
            Required(_tabDisplayText, nameof(_tabDisplayText), reportMissing);
            Required(_tabGeneralText, nameof(_tabGeneralText), reportMissing);
            Required(_tabGraphicsText, nameof(_tabGraphicsText), reportMissing);
            Required(_titleText, nameof(_titleText), reportMissing);
            Required(_vSyncText, nameof(_vSyncText), reportMissing);
            Required(_versionText, nameof(_versionText), reportMissing);
            Required(_volumeText, nameof(_volumeText), reportMissing);
        }

        protected override void OnBindView()
        {
            void OnTabChanged(int index) => TabSelected?.Invoke(index);
            _settingsTabs.OnTabChanged += OnTabChanged;
            TrackUnbind(() => _settingsTabs.OnTabChanged -= OnTabChanged);

            Listen(_volumeSlider.onValueChanged, v => VolumeChanged?.Invoke(v));
            Listen(_soundToggle.onValueChanged, on => SoundChanged?.Invoke(on));
            Listen(_qualityDropdown.onValueChanged, i => QualityChanged?.Invoke(i));
            Listen(_displayModeDropdown.onValueChanged, i => DisplayModeChanged?.Invoke(i));
            Listen(_resolutionDropdown.onValueChanged, i => ResolutionChanged?.Invoke(i));
            Listen(_frameRateDropdown.onValueChanged, i => FrameRateChanged?.Invoke(i));
            Listen(_vSyncDropdown.onValueChanged, i => VSyncChanged?.Invoke(i));
            Listen(_lookSensitivitySlider.onValueChanged, v => LookSensitivityChanged?.Invoke(v));
            Listen(_adsSensitivitySlider.onValueChanged, v => AdsSensitivityChanged?.Invoke(v));
            Listen(_invertLookYToggle.onValueChanged, on => InvertLookYChanged?.Invoke(on));
            Listen(_adsModeDropdown.onValueChanged, i => AdsModeChanged?.Invoke(i));
            Listen(_shoulderSideDropdown.onValueChanged, i => ShoulderSideChanged?.Invoke(i));
            Listen(_languageDropdown.onValueChanged, i => LanguageChanged?.Invoke(i));
            Listen(_resetDefaultsButton.onClick, () => ResetDefaultsClicked?.Invoke());
            Listen(_exitMatchButton.onClick, () => ExitMatchClicked?.Invoke());
            Listen(_closeButton.onClick, () => CloseClicked?.Invoke());
        }

        public void SetStaticLabels(string version)
        {
            SetTextKey(_titleText, "Common.Settings");
            SetTextKey(_closeText, "Common.Close");
            SetTextKey(_tabAudioText, TabTextKeys[0]);
            SetTextKey(_tabGraphicsText, TabTextKeys[1]);
            SetTextKey(_tabDisplayText, TabTextKeys[2]);
            SetTextKey(_tabControlText, TabTextKeys[3]);
            SetTextKey(_tabGeneralText, TabTextKeys[4]);
            SetTextKey(_volumeText, "UI.Settings.Volume");
            SetTextKey(_soundText, "UI.Settings.Sound");
            SetTextKey(_qualityText, "UI.Settings.Quality");
            SetTextKey(_displayModeText, "UI.Settings.DisplayMode");
            SetTextKey(_resolutionText, "UI.Settings.Resolution");
            SetTextKey(_frameRateText, "UI.Settings.FrameRate");
            SetTextKey(_vSyncText, "UI.Settings.VSync");
            SetTextKey(_lookSensitivityText, "UI.Settings.LookSensitivity");
            SetTextKey(_adsSensitivityText, "UI.Settings.AdsSensitivity");
            SetTextKey(_invertLookYText, "UI.Settings.InvertLookY");
            SetTextKey(_adsModeText, "UI.Settings.AdsMode");
            SetTextKey(_shoulderSideText, "UI.Settings.ShoulderSide");
            SetTextKey(_languageText, "UI.Settings.Language");
            SetTextKey(_resetDefaultsText, "UI.Settings.ResetDefaults");
            SetTextKey(_versionText, "Common.Version", version ?? string.Empty);
        }

        public void SetReadOnlyFacts(string accountId, string serverUrl)
        {
            bool hasAccount = !string.IsNullOrEmpty(accountId);
            _accountText.gameObject.SetActive(hasAccount);
            if (hasAccount) SetTextKey(_accountText, "UI.Settings.Account", accountId);

            bool hasServer = !string.IsNullOrEmpty(serverUrl);
            _serverAddressText.gameObject.SetActive(hasServer);
            if (hasServer) SetTextKey(_serverAddressText, "UI.Settings.Server", serverUrl);
        }

        public void SetExitMatchState(bool visible, string exitKey, bool interactable)
        {
            _exitMatchButton.gameObject.SetActive(visible);
            _exitMatchButton.interactable = interactable;
            if (visible && !string.IsNullOrEmpty(exitKey))
                SetTextKey(_exitMatchText, exitKey);
        }

        public void SelectTab(int oneBasedTab, bool updateTabGroupSilent)
        {
            _audioPanelContainer.gameObject.SetActive(oneBasedTab == 1);
            _graphicsPanelContainer.gameObject.SetActive(oneBasedTab == 2);
            _displayPanelContainer.gameObject.SetActive(oneBasedTab == 3);
            _controlPanelContainer.gameObject.SetActive(oneBasedTab == 4);
            _generalPanelContainer.gameObject.SetActive(oneBasedTab == 5);
            if (updateTabGroupSilent)
                _settingsTabs.SelectSilent(oneBasedTab - 1);
        }

        public void SetDisplayLocks(bool locked)
        {
            _displayModeDropdown.interactable = !locked;
            _vSyncDropdown.interactable = !locked;
            if (locked) _resolutionDropdown.interactable = false;
        }

        public void RenderDropdownOptions(in SettingsDropdownOptionsState options)
        {
            SetDropdownOptions(_qualityDropdown, options.Quality);
            SetDropdownOptions(_displayModeDropdown, options.DisplayModes);
            SetDropdownOptions(_vSyncDropdown, options.VSync);
            SetDropdownOptions(_adsModeDropdown, options.AdsModes);
            SetDropdownOptions(_shoulderSideDropdown, options.ShoulderSides);
            SetDropdownOptions(_frameRateDropdown, options.FrameRates);
            SetDropdownOptions(_languageDropdown, options.Languages);
            _languageDropdown.SetValueWithoutNotify(options.SelectedLanguageIndex);
        }

        public void RenderResolutionOptions(IReadOnlyList<string> options, int selectedIndex, bool interactable)
        {
            SetDropdownOptions(_resolutionDropdown, options);
            _resolutionDropdown.SetValueWithoutNotify(selectedIndex);
            _resolutionDropdown.interactable = interactable;
        }

        public void RenderControlValues(in SettingsControlValuesState values)
        {
            _volumeSlider.SetValueWithoutNotify(values.Volume);
            _soundToggle.SetIsOnWithoutNotify(values.SoundEnabled);
            _qualityDropdown.SetValueWithoutNotify(values.QualityIndex);
            _displayModeDropdown.SetValueWithoutNotify(values.DisplayModeIndex);
            _frameRateDropdown.SetValueWithoutNotify(values.FrameRateIndex);
            _vSyncDropdown.SetValueWithoutNotify(values.VSyncIndex);
            _lookSensitivitySlider.SetValueWithoutNotify(values.LookSensitivity);
            _adsSensitivitySlider.SetValueWithoutNotify(values.AdsSensitivity);
            _invertLookYToggle.SetIsOnWithoutNotify(values.InvertLookY);
            _adsModeDropdown.SetValueWithoutNotify(values.AdsModeIndex);
            _shoulderSideDropdown.SetValueWithoutNotify(values.ShoulderSideIndex);
            RenderSensitivityLabels(values.LookSensitivityLabel, values.AdsSensitivityLabel);
        }

        public void RenderSensitivityLabels(string lookLabel, string adsLabel)
        {
            SetText(_lookSensitivityValueText, lookLabel);
            SetText(_adsSensitivityValueText, adsLabel);
        }
    }
}
