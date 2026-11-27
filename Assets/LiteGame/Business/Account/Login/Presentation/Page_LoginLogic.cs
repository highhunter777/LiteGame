using LiteGame.App.Contracts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LiteGame.HotFramework.UI.Anim;
using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.HotFramework.UI.Navigation;

namespace LiteGame.Business.Account.Login.Presentation
{
    /// <summary>游客登录、离线训练及设置入口。</summary>
    public sealed class Page_LoginLogic : PageLogicBase
    {
        [SerializeField] private Button _guestLoginButton;
        [SerializeField] private Button _offlineButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private TMP_Text _guestLoginText;
        [SerializeField] private TMP_Text _settingsText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _versionText;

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

        private LoginPageServices Context => RequireContext<LoginPageServices>();
        private IAccountLogin Meta => Context.Account;

        private bool _busy;

        protected override void OnShow(IUIData data)
        {
            var services = Form?.PageContext as LoginPageServices;
            if (services == null) return;
            SetTextKey(_titleText, "UI.Login.Title");
            SetTextKey(_guestLoginText, "UI.Login.GuestEnter");
            SetTextKey(_settingsText, "Common.Settings");
            SetTextKey(_versionText, "Common.Version", services.Account.Version);
            SetBusy(false);
            OnButtonClick(_guestLoginButton, Login);
            OnButtonClick(_offlineButton, () => Replace(PageIds.Page_Offline));
            OnButtonClick(_settingsButton, () => Go(PageIds.Page_Settings));
        }

        /// <summary>忙碌/配置态：未配置 = 常驻 NoServer 且禁钮；在途 = 禁钮 + Connecting。</summary>
        private void SetBusy(bool busy)
        {
            _busy = busy;
            _offlineButton.interactable = !busy;
            IAccountLogin meta = Meta;
            if (!meta.IsConfigured)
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

        private void Login() => LoginAsync().ForgetLogged("Page_Login");

        private async UniTask LoginAsync()
        {
            IAccountLogin meta = Meta;
            if (_busy || !meta.IsConfigured) return;

            SetBusy(true);
            UIFx.Pulse(_guestLoginButton.targetGraphic);
            int generation = Form.DisplayGeneration;

            try
            {
                var result = await meta.GuestLoginAsync(Form.DisplayToken);
                if (!Form.IsDisplayCurrent(generation)) return;
                if (result.Ok)
                {
                    await Nav.ReplaceAsync(PageIds.Page_Lobby);
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                if (Form.IsDisplayCurrent(generation)) SetBusy(false);
                return;
            }
            catch (Exception ex)
            {
                Log.Error("登录或打开大厅失败:" + ex.Message, GameLogTags.Meta);
            }
            if (!Form.IsDisplayCurrent(generation)) return;

            SetBusy(false);
            _statusText.gameObject.SetActive(true);
            SetTextKey(_statusText, "UI.Login.Failed");
            ShowToast(Locale != null ? Locale.Get("UI.Login.Failed") : "UI.Login.Failed");
        }

        protected override void OnPageHide() => _busy = false;
    }

    public sealed class LoginPageServices : PageServices
    {
        public LoginPageServices(UINavigationController nav, UIService ui, IAccountLogin account) : base(nav, ui)
        {
            Account = account ?? throw new ArgumentNullException(nameof(account));
        }
        public IAccountLogin Account { get; }

        public static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, IAccountLogin account)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Login, new LoginPageServices(nav, ui, account));
        }
    }
}
