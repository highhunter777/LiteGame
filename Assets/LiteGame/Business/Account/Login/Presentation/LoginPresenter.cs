using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.Business.Account.Login.Presentation
{
    public interface ILoginPageView : IUIPageView
    {
        event Action GuestLoginClicked;
        event Action OfflineClicked;
        event Action SettingsClicked;
        void SetStaticLabels(string version);
        void RenderBusyState(bool busy, bool configured);
        void ShowLoginFailed();
        void PlaySubmitPulse();
    }

    /// <summary>登录页纯 C# Presenter：订阅视图事件，调用 IAccountLogin 并驱动导航与表现。</summary>
    public sealed class LoginPresenter : PagePresenterBase<ILoginPageView>
    {
        private readonly IAccountLogin _account;
        private bool _busy;

        public LoginPresenter(IAccountLogin account)
        {
            _account = account ?? throw new ArgumentNullException(nameof(account));
        }

        protected override void OnShow(IUIData data)
        {
            _busy = false;
            View.SetStaticLabels(_account.Version);
            View.RenderBusyState(busy: false, configured: _account.IsConfigured);

            View.GuestLoginClicked += OnGuestSubmit;
            View.OfflineClicked += OnOfflineClicked;
            View.SettingsClicked += OnSettingsClicked;
            TrackUnbind(() =>
            {
                View.GuestLoginClicked -= OnGuestSubmit;
                View.OfflineClicked -= OnOfflineClicked;
                View.SettingsClicked -= OnSettingsClicked;
            });
        }

        protected override void OnHide()
        {
            _busy = false;
        }

        private void OnGuestSubmit() => LoginAsync().ForgetLogged("LoginPresenter");

        private void OnOfflineClicked() => Replace(PageIds.Page_Offline);

        private void OnSettingsClicked() => Go(PageIds.Page_Settings);

        private async UniTask LoginAsync()
        {
            if (_busy || !_account.IsConfigured) return;

            _busy = true;
            View.RenderBusyState(busy: true, configured: true);
            View.PlaySubmitPulse();
            int generation = DisplayGeneration;

            try
            {
                var result = await _account.GuestLoginAsync(DisplayToken);
                if (!IsDisplayCurrent(generation)) return;
                if (result.Ok)
                {
                    await RequireNav().ReplaceAsync(PageIds.Page_Lobby);
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                if (IsDisplayCurrent(generation))
                {
                    _busy = false;
                    View.RenderBusyState(busy: false, configured: _account.IsConfigured);
                }
                return;
            }
            catch (Exception ex)
            {
                Log.Error("登录或打开大厅失败:" + ex.Message, GameLogTags.Meta);
            }

            if (!IsDisplayCurrent(generation)) return;
            _busy = false;
            View.RenderBusyState(busy: false, configured: _account.IsConfigured);
            View.ShowLoginFailed();
            ShowToast(Translate("UI.Login.Failed"));
        }
    }
}
