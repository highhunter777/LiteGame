using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LiteGame.HotFramework.UI.Widgets;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using System;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.HotFramework.UI.Navigation;
using LiteFramework.Adapters.Unity;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;

namespace LiteGame.Business.Settings.Preferences.Presentation
{
    /// <summary>设置页：五页签（音频/图形/显示/控制/常规），即改即生效、关闭落盘、对局中锁显示类。</summary>
    public sealed class Page_SettingsLogic : PageLogicBase
    {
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

        private SettingsPageServices Context => RequireContext<SettingsPageServices>();
        private ISettingsPagePort Settings => Context.Settings;
        private IAccountLogin Meta => Context.Account;
        private IConfirmDialog Confirm => Context.Confirm;

        private static readonly string[] QualityKeys =
            { "UI.Settings.Quality.Low", "UI.Settings.Quality.Medium", "UI.Settings.Quality.High" };
        private static readonly string[] TabTextKeys =
        {
            "UI.Settings.Tab.Audio", "UI.Settings.Tab.Graphics", "UI.Settings.Tab.Display",
            "UI.Settings.Tab.Control", "UI.Settings.Tab.General",
        };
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

        private bool _exitable;
        private bool _leaving;
        private int _tab = 1;

        protected override void OnShow(IUIData data)
        {
            if (Services == null)
            {
                ApplyNoServicesState();
                return;
            }

            PushStaticTexts();
            var pageData = data as SettingsPageData;
            _exitable = pageData != null && pageData.BattleExit;
            _leaving = false;
            _exitMatchButton.gameObject.SetActive(_exitable);
            if (_exitable)
            {
                SetTextKey(_exitMatchText, string.IsNullOrEmpty(pageData.ExitKey) ? "UI.Settings.Exit" : pageData.ExitKey);
                OnButtonClick(_exitMatchButton, ConfirmExit);
            }

            PushReadOnlyFacts();
            ISettingsPagePort settings = Settings;
            _tab = settings.LastTab + 1;
            if (_tab < 1 || _tab > TabCount) _tab = 1;
            ApplyTab(_tab);
            _settingsTabs.SelectSilent(_tab - 1);

            PushAllOptions();
            RefreshControls();

            ListenForTabChanges();
            Listen(_volumeSlider.onValueChanged, value => settings.SetVolume(value));
            Listen(_soundToggle.onValueChanged, on => settings.SetSoundEnabled(on));
            Listen(_qualityDropdown.onValueChanged, index => settings.SetQuality(index));
            Listen(_displayModeDropdown.onValueChanged, index =>
            {
                settings.SetDisplayMode(DisplayModeValues[index]);
                RefreshResolutionRow();
            });
            Listen(_resolutionDropdown.onValueChanged, index => settings.SetResolutionIndex(index));
            Listen(_frameRateDropdown.onValueChanged, index => settings.SetFrameRate(settings.FrameRateOption(index)));
            Listen(_vSyncDropdown.onValueChanged, index => settings.SetVSync(VSyncValues[index]));
            Listen(_lookSensitivitySlider.onValueChanged, value =>
            {
                settings.SetLookSensitivity(value);
                PushSensitivityText();
            });
            Listen(_adsSensitivitySlider.onValueChanged, value =>
            {
                settings.SetAdsSensitivity(value);
                PushSensitivityText();
            });
            Listen(_invertLookYToggle.onValueChanged, on => settings.SetInvertLookY(on));
            Listen(_adsModeDropdown.onValueChanged, index => settings.SetAdsMode(AdsModeValues[index]));
            Listen(_shoulderSideDropdown.onValueChanged, index => settings.SetShoulderSide(ShoulderSideValues[index]));
            Listen(_languageDropdown.onValueChanged, index =>
            {
                settings.SetLanguage(LanguageOptions.CodeAt(index));
                Locale?.SetLocale(settings.Language);
                PushAllOptions();                          // 新语言下重建全部下拉文本
            });
            OnButtonClick(_resetDefaultsButton, ConfirmReset);
            OnButtonClick(_closeButton, CloseWithSave);

            bool locked = _exitable;
            _displayModeDropdown.interactable = !locked;
            _vSyncDropdown.interactable = !locked;
            if (locked) _resolutionDropdown.interactable = false;
        }

        /// <summary>无装配面（页面上下文未注入）：设置控件全部禁用、页签仍可切换，关闭键保留——不抛。</summary>
        private void ApplyNoServicesState()
        {
            _tab = 1;
            ApplyTab(_tab);
            Selectable[] controls =
            {
                _volumeSlider, _soundToggle, _qualityDropdown, _displayModeDropdown, _resolutionDropdown,
                _frameRateDropdown, _vSyncDropdown, _lookSensitivitySlider, _adsSensitivitySlider,
                _invertLookYToggle, _adsModeDropdown, _shoulderSideDropdown, _languageDropdown, _resetDefaultsButton,
            };
            foreach (Selectable control in controls) control.interactable = false;
            _settingsTabs.SelectSilent(0);
            ListenForTabChanges();
            OnButtonClick(_closeButton, CloseWithSave);
        }

        private void PushStaticTexts()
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
            SetTextKey(_versionText, "Common.Version", Services != null ? Meta.Version : string.Empty);
        }

        private void PushReadOnlyFacts()
        {
            string account = Meta.AccountId;
            _accountText.gameObject.SetActive(!string.IsNullOrEmpty(account));
            if (!string.IsNullOrEmpty(account)) SetTextKey(_accountText, "UI.Settings.Account", account);

            string server = Meta.ServerUrl;
            _serverAddressText.gameObject.SetActive(!string.IsNullOrEmpty(server));
            if (!string.IsNullOrEmpty(server)) SetTextKey(_serverAddressText, "UI.Settings.Server", server);
        }

        private void ListenForTabChanges()
        {
            void Changed(int index) => OnTab(index + 1);
            _settingsTabs.OnTabChanged += Changed;
            TrackListener(() => _settingsTabs.OnTabChanged -= Changed);
        }

        private void OnTab(int index)
        {
            _tab = index;
            ApplyTab(index);
            if (Services != null) Settings.SetLastTab(index - 1);
        }

        private void ApplyTab(int index)
        {
            _audioPanelContainer.gameObject.SetActive(index == 1);
            _graphicsPanelContainer.gameObject.SetActive(index == 2);
            _displayPanelContainer.gameObject.SetActive(index == 3);
            _controlPanelContainer.gameObject.SetActive(index == 4);
            _generalPanelContainer.gameObject.SetActive(index == 5);
        }

        /// <summary>下拉项文本：语言切换后整批重建（下拉是引擎组件，不随 LText 自动刷新）。</summary>
        private void PushAllOptions()
        {
            var quality = new string[QualityKeys.Length];
            for (int i = 0; i < QualityKeys.Length; i++) quality[i] = Text(QualityKeys[i]);
            SetDropdownOptions(_qualityDropdown, quality);

            var modes = new string[DisplayModeKeys.Length];
            for (int i = 0; i < DisplayModeKeys.Length; i++) modes[i] = Text(DisplayModeKeys[i]);
            SetDropdownOptions(_displayModeDropdown, modes);

            var vsync = new string[VSyncKeys.Length];
            for (int i = 0; i < VSyncKeys.Length; i++) vsync[i] = Text(VSyncKeys[i]);
            SetDropdownOptions(_vSyncDropdown, vsync);

            var adsModes = new string[AdsModeKeys.Length];
            for (int i = 0; i < AdsModeKeys.Length; i++) adsModes[i] = Text(AdsModeKeys[i]);
            SetDropdownOptions(_adsModeDropdown, adsModes);

            var shoulders = new string[ShoulderSideKeys.Length];
            for (int i = 0; i < ShoulderSideKeys.Length; i++) shoulders[i] = Text(ShoulderSideKeys[i]);
            SetDropdownOptions(_shoulderSideDropdown, shoulders);

            PushFrameRateOptions();
            RefreshResolutionRow();

            var locales = new string[LanguageOptions.Count];
            for (int i = 0; i < LanguageOptions.Count; i++) locales[i] = Text(LanguageOptions.LabelKeyAt(i));
            SetDropdownOptions(_languageDropdown, locales);
            _languageDropdown.SetValueWithoutNotify(LanguageOptions.IndexOf(Settings.Language));
        }

        private void PushFrameRateOptions()
        {
            ISettingsPagePort settings = Settings;
            int count = settings.FrameRateOptionCount;
            var options = new string[count];
            for (int i = 0; i < count; i++)
            {
                int cap = settings.FrameRateOption(i);
                options[i] = cap == 0 ? Text("UI.Settings.FrameRate.Unlimited")
                                      : cap.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            SetDropdownOptions(_frameRateDropdown, options);
        }

        /// <summary>分辨率行：仅窗口模式可改；全屏/无边框显示"跟随显示器"并置灰。</summary>
        private void RefreshResolutionRow()
        {
            ISettingsPagePort settings = Settings;
            if (settings.DisplayMode != WindowedMode)
            {
                SetDropdownOptions(_resolutionDropdown, new[] { Text("UI.Settings.Resolution.FollowDisplay") });
                _resolutionDropdown.SetValueWithoutNotify(0);
                _resolutionDropdown.interactable = false;
                return;
            }

            int count = settings.ResolutionCount();
            var options = new string[count];
            for (int i = 0; i < count; i++) options[i] = settings.ResolutionLabel(i);
            SetDropdownOptions(_resolutionDropdown, options);
            int index = settings.ResolutionIndex;
            _resolutionDropdown.SetValueWithoutNotify(index >= 0 ? index : 0);
            _resolutionDropdown.interactable = !_exitable;
        }

        private void PushSensitivityText()
        {
            ISettingsPagePort settings = Settings;
            SetText(_lookSensitivityValueText, Percent(settings.LookSensitivity));
            SetText(_adsSensitivityValueText, Percent(settings.AdsSensitivity));
        }

        private static string Percent(float value)
            => ((int)(value * 100f + 0.5f)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";

        private void RefreshControls()
        {
            ISettingsPagePort settings = Settings;
            _volumeSlider.SetValueWithoutNotify(settings.Volume);
            _soundToggle.SetIsOnWithoutNotify(settings.SoundEnabled);
            _qualityDropdown.SetValueWithoutNotify(settings.Quality);
            _displayModeDropdown.SetValueWithoutNotify(IndexOf(DisplayModeValues, settings.DisplayMode, 1));
            RefreshResolutionRow();
            _frameRateDropdown.SetValueWithoutNotify(FrameRateIndex(settings));
            _vSyncDropdown.SetValueWithoutNotify(IndexOf(VSyncValues, settings.VSync, 0));
            _lookSensitivitySlider.SetValueWithoutNotify(settings.LookSensitivity);
            _adsSensitivitySlider.SetValueWithoutNotify(settings.AdsSensitivity);
            _invertLookYToggle.SetIsOnWithoutNotify(settings.InvertLookY);
            _adsModeDropdown.SetValueWithoutNotify(IndexOf(AdsModeValues, settings.AdsMode, 0));
            _shoulderSideDropdown.SetValueWithoutNotify(IndexOf(ShoulderSideValues, settings.ShoulderSide, 0));
            PushSensitivityText();
        }

        private int FrameRateIndex(ISettingsPagePort s)
        {
            int current = s.FrameRate;
            int count = s.FrameRateOptionCount;
            for (int i = 0; i < count; i++) if (s.FrameRateOption(i) == current) return i;
            return 0;
        }

        private static int IndexOf(int[] list, int value, int fallback)
        {
            for (int i = 0; i < list.Length; i++) if (list[i] == value) return i;
            return fallback;
        }

        private string Text(string key) => Locale != null ? Locale.Get(key) : key;

        private void ConfirmReset() => ConfirmResetAsync().ForgetLogged("Page_Settings.reset");

        private async UniTask ConfirmResetAsync()
        {
            IConfirmDialog confirm = Confirm;
            int generation = Form.DisplayGeneration;
            bool ok = await confirm.ShowAsync(Text("UI.Settings.ResetConfirmTitle"),
                Text("UI.Settings.ResetConfirmMessage"), Text("Common.Confirm"), Text("Common.Cancel"));
            if (!ok || !Form.IsDisplayCurrent(generation)) return;
            Settings.ResetDefaults();
            Locale?.SetLocale(Settings.Language);
            PushAllOptions();
            RefreshControls();
        }

        private void ConfirmExit() => ConfirmExitAsync().ForgetLogged("Page_Settings.exit");

        /// <summary>确认退出后提交离场请求，由当前对局流程清理资源并恢复页面。</summary>
        private async UniTask ConfirmExitAsync()
        {
            if (_leaving) return;
            _leaving = true;
            _exitMatchButton.interactable = false;
            IConfirmDialog confirm = Confirm;
            int generation = Form.DisplayGeneration;
            bool ok = await confirm.ShowAsync(Text("UI.Settings.ExitConfirmTitle"),
                Text("UI.Settings.ExitConfirmMessage"), Text("Common.Confirm"), Text("Common.Cancel"));
            if (!Form.IsDisplayCurrent(generation)) return;
            _leaving = false;
            _exitMatchButton.interactable = true;
            if (!ok) return;
            Context.LeaveMatch();
        }

        private void CloseWithSave()
        {
            if (Services != null) Settings.Save();
            CloseSelf();
        }

        protected override void OnPageHide()
        {
            if (Services != null) Settings.Save();         // Back/ESC 关闭同径落盘
            _leaving = false;
        }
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

    public sealed class SettingsPageServices : PageServices
    {
        private readonly IBattleTerminator _battleTerminator;

        public SettingsPageServices(UINavigationController nav, UIService ui, ISettingsPagePort settings,
            IAccountLogin account, IConfirmDialog confirm, IBattleTerminator battleTerminator) : base(nav, ui)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Account = account ?? throw new ArgumentNullException(nameof(account));
            Confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
            _battleTerminator = battleTerminator ?? throw new ArgumentNullException(nameof(battleTerminator));
        }

        public static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav, UIService ui,
            ISettingsPagePort settings, IAccountLogin account, IConfirmDialog confirm, IBattleTerminator battleTerminator)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Settings,
                new SettingsPageServices(nav, ui, settings, account, confirm, battleTerminator));
            ui.RegisterModal(PageIds.Page_Settings);
        }

        public ISettingsPagePort Settings { get; }
        public IAccountLogin Account { get; }
        public IConfirmDialog Confirm { get; }

        public void LeaveMatch() => _battleTerminator.LeaveMatch();
    }
}
