using System;
using LiteGame.HotFramework.UI.Anim;
using LiteGame.HotFramework.UI.Mvp;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Account.Login.Presentation
{
    /// <summary>登录页纯 View：仅持有 Prefab 控件绑定、转发交互信号到 PageEvents 并执行受控渲染。</summary>
    public sealed class Page_LoginView : PageViewBase, ILoginPageView
    {
        [SerializeField] private Button _guestLoginButton;
        [SerializeField] private Button _offlineButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private TMP_Text _guestLoginText;
        [SerializeField] private TMP_Text _settingsText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _versionText;

        private UIFxHandle _pulseHandle;

        public event Action GuestLoginClicked;
        public event Action OfflineClicked;
        public event Action SettingsClicked;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_guestLoginButton, nameof(_guestLoginButton), reportMissing);
            Required(_offlineButton, nameof(_offlineButton), reportMissing);
            Required(_settingsButton, nameof(_settingsButton), reportMissing);
            Required(_guestLoginText, nameof(_guestLoginText), reportMissing);
            Required(_settingsText, nameof(_settingsText), reportMissing);
            Required(_statusText, nameof(_statusText), reportMissing);
            Required(_titleText, nameof(_titleText), reportMissing);
            Required(_versionText, nameof(_versionText), reportMissing);
        }

        protected override void OnBindView()
        {
            Listen(_guestLoginButton.onClick, () => GuestLoginClicked?.Invoke());
            Listen(_offlineButton.onClick, () => OfflineClicked?.Invoke());
            Listen(_settingsButton.onClick, () => SettingsClicked?.Invoke());
        }

        protected override void OnUnbindView()
        {
            _pulseHandle?.Stop(complete: true);
            _pulseHandle = null;
        }

        public void SetStaticLabels(string version)
        {
            SetTextKey(_titleText, "UI.Login.Title");
            SetTextKey(_guestLoginText, "UI.Login.GuestEnter");
            SetTextKey(_settingsText, "Common.Settings");
            SetTextKey(_versionText, "Common.Version", version);
        }

        public void RenderBusyState(bool busy, bool configured)
        {
            _offlineButton.interactable = !busy;
            if (!configured)
            {
                _statusText.gameObject.SetActive(true);
                SetTextKey(_statusText, "UI.Login.NoServer");
                _guestLoginButton.interactable = false;
                return;
            }
            _guestLoginButton.interactable = !busy;
            _statusText.gameObject.SetActive(busy);
            if (busy) SetTextKey(_statusText, "UI.Login.Connecting");
        }

        public void ShowLoginFailed()
        {
            _statusText.gameObject.SetActive(true);
            SetTextKey(_statusText, "UI.Login.Failed");
        }

        public void PlaySubmitPulse()
        {
            if (_guestLoginButton == null) return;
            _pulseHandle?.Stop(complete: true);
            _pulseHandle = UIFx.Pulse(_guestLoginButton.targetGraphic);
        }
    }
}
