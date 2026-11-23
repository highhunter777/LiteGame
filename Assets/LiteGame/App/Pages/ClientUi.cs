using LiteGame.App.Contracts.Diagnostics;
using LiteGame.HotFramework.UI.Pages;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Logging;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Localization;
using LiteFramework.Services.UI.Anim;
using LiteFramework.Services.UI.Dialog;
using LiteFramework.Services.UI.Feedback;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteGame.App.Content.Config;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using UnityEngine;

namespace LiteGame.App.Pages
{
    internal sealed class ClientUi : IDisposable
    {
        private readonly IContentService _content;
        private readonly IConfigService _config;
        private readonly GameSettings _settings;
        private readonly IUIClock _clock;
        private ILocalizationService _locale;
        private Func<int, PageServices> _pageContextFor;
        private bool _buildStarted;
        private bool _disposed;

        internal ClientUi(IContentService content, IConfigService config, GameSettings settings, IUIClock clock)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        internal UIService UI { get; private set; }
        internal UINavigationController Nav { get; private set; }
        internal DialogService Dialogs { get; private set; }
        internal FeedbackService Feedback { get; private set; }
        internal DotweenUIClockDriver ClockDriver { get; private set; }
        internal ToastTicker ToastTicker { get; private set; }
        internal ConfirmDialogRouter ConfirmRouter { get; private set; }
        internal UIPageDirectory Directory => UIPageDirectory.Instance;

        /// <summary>调用方在构造前登记本实例的释放责任，并通过 <paramref name="ensureAvailable"/> 检查宿主状态。</summary>
        internal void Build(CancellationToken ct, Action<CancellationToken> ensureAvailable)
        {
            ThrowIfDisposed();
            if (ensureAvailable == null) throw new ArgumentNullException(nameof(ensureAvailable));
            if (_buildStarted) throw new InvalidOperationException("客户端 UI 已开始构造");
            _buildStarted = true;
            EnsureAvailable(ct, ensureAvailable);

            ConfirmRouter = new ConfirmDialogRouter();

            var ui = new UIService(Directory,
                loadPrefab: LoadPrefabLeaseAsync,
                transitionStrategy: new FadeSlideTransition(),
                localeProvider: GetLocale,
                pageContextProvider: info => _pageContextFor?.Invoke(info.Id),
                showToast: text => (Feedback ?? throw new InvalidOperationException("反馈服务尚未装配")).ShowToast(text));
            // 构造日志可能重入关服。尚未发布的服务由当前构造步骤回收。
            try { EnsureAvailable(ct, ensureAvailable); }
            catch { ui.Dispose(); throw; }
            UI = ui;
            var nav = new UINavigationController(ui);
            Nav = nav;
            ui.Focus.PlatformBack = () => nav.BackAsync();
            ClockDriver = new DotweenUIClockDriver(_clock);
            Dialogs = new DialogService(ui, nav: nav);
            var feedback = new FeedbackService(ui, Dialogs, nav, FeedbackConfiguration.Create());
            Feedback = feedback;
            ToastTicker = new ToastTicker(() => feedback.ToastHost);
            ConfirmRouter.Bind((title, message, okText, cancelText)
                => feedback.ConfirmAsync(title, message, okText, cancelText));
        }

        internal void RegisterModals()
        {
            EnsureBuilt();
            UI.RegisterModal(Feedback.ErrorFormId);
            UI.RegisterModal(Feedback.ConfirmFormId);
        }

        internal void BindPageContexts(IReadOnlyDictionary<int, PageServices> contexts)
        {
            EnsureBuilt();
            if (contexts == null) throw new ArgumentNullException(nameof(contexts));
            var fallback = new PageServices(Nav, UI);
            _pageContextFor = id => contexts.TryGetValue(id, out var context) ? context : fallback;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            // 页面关闭会通知弹窗服务。反馈服务须保持到页面关完。
            using var dialogs = Dialogs;
            using var feedback = Feedback;
            var ui = UI;
            UI = null;
            try { ui?.Dispose(); }
            finally
            {
                if (ui != null) ui.Focus.PlatformBack = null;
                ConfirmRouter?.Unbind();
                ConfirmRouter = null;
                Nav = null;
                Dialogs = null;
                Feedback = null;
                ClockDriver = null;
                ToastTicker = null;
                _pageContextFor = null;
                _locale = null;
            }
        }

        private void EnsureBuilt()
        {
            ThrowIfDisposed();
            if (Feedback == null) throw new InvalidOperationException("客户端 UI 尚未装配");
        }

        private void EnsureAvailable(CancellationToken ct, Action<CancellationToken> ensureAvailable)
        {
            ct.ThrowIfCancellationRequested();
            ensureAvailable(ct);
            ThrowIfDisposed();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ClientUi));
        }

        // 页面首次消费在 Preload 后。语言切换订阅者依赖同一个服务实例。
        private ILocalizationService GetLocale()
        {
            if (_locale == null)
            {
                var locale = new LocalizationService(LTextCatalog.Build(_config.Tables),
                    _settings.Language.Get(), DevBuildFacts.IsDevelopment);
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
}
