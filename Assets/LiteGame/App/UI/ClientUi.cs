using LiteGame.App.Contracts;
using LiteGame.HotFramework.UI.Pages;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Services.Content.Loading;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Anim;
using LiteGame.HotFramework.UI.Navigation;
using LiteGame.HotFramework.UI.Feedback;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.App.Content.Config;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using UnityEngine;
using System.IO;

namespace LiteGame.App.UI
{
    internal sealed class ClientUi : IDisposable
    {
        private readonly IContentService _content;
        private readonly IConfigService _config;
        private readonly GameSettings _settings;
        private readonly IUIClock _clock;
        private readonly IEventBus _events;
        private ILocalizationService _locale;
        private IEventSubscription _languageSub;
        private Func<int, PageServices> _pageContextFor;
        private bool _buildStarted;
        private bool _disposed;

        internal ClientUi(IContentService content, IConfigService config, GameSettings settings, IUIClock clock, IEventBus events)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _events = events ?? throw new ArgumentNullException(nameof(events));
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
                transitionStrategy: new TacticalAdaptiveTransition(),
                localeProvider: GetLocale,
                pageContextProvider: info => _pageContextFor?.Invoke(info.Id),
                showToast: text => (Feedback ?? throw new InvalidOperationException("反馈服务尚未装配")).ShowToast(text),
                events: _events);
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
            _languageSub = _events.Subscribe<LanguageSettingsChangedEvent>(evt =>
            {
                if (!_disposed && evt != null) GetLocale()?.SetLocale(evt.Language);
            });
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
            _languageSub?.Dispose();
            _languageSub = null;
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

    /// <summary>反馈页面与默认中文文案；调用方文案和页面作者文案继续由原通路提供。</summary>
    public static class FeedbackConfiguration
    {
        public static FeedbackOptions Create()
            => new FeedbackOptions(
                PageIds.Tmp_Dialog_201, PageIds.Tmp_Dialog_206, PageIds.Tmp_Loading, PageIds.Tmp_Toast,
                loadingMessage: "加载中…", retryText: "重试", confirmText: "确认", exitText: "退出");
    }

    public sealed class UIPageDirectory : IPageCatalog
    {
        private const string SharedDialogPrefab = "Assets/ShareResource/UI/Screens/Tmp_Dialog.prefab";

        public static UIPageDirectory Instance { get; } = new UIPageDirectory();

        public IReadOnlyList<PageDefinition> All { get; } = Array.AsReadOnly(new[]
        {
            Page(PageIds.Page_Login, "Assets/LiteGame/Business/Account/Login/Content/Page_Login.prefab", 0, true),
            Page(PageIds.Page_Lobby, "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Lobby.prefab", 0, true),
            Page(PageIds.Page_Room, "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Room.prefab", 0, true),
            Page(PageIds.Page_Result, "Assets/LiteGame/Battle/Settlement/Content/Page_Result.prefab", 0, true),
            Page(PageIds.Page_Settings, "Assets/LiteGame/Business/Settings/Preferences/Content/Page_Settings.prefab", 1, true),
            Page(PageIds.Page_Records, "Assets/LiteGame/Business/Lobby/Records/Content/Page_Records.prefab", 1, true),
            Page(PageIds.Page_Offline, "Assets/LiteGame/Battle/ShootingRange/Content/Page_Offline.prefab", 1, true),
            Page(PageIds.Tmp_Dialog_201, SharedDialogPrefab, 3, false),
            Page(PageIds.Tmp_Loading, "Assets/ShareResource/UI/Screens/Tmp_Loading.prefab", 3, false),
            Page(PageIds.Tmp_Toast, "Assets/ShareResource/UI/Screens/Tmp_Toast.prefab", 3, false),
            Page(PageIds.Tmp_BaselineB, SharedDialogPrefab, 2, true),
            Page(PageIds.Tmp_Dialog_206, SharedDialogPrefab, 1, false),
        });

        private UIPageDirectory() { }

        public PageDefinition Get(int id)
        {
            foreach (PageDefinition page in All)
                if (page.Id == id) return page;
            throw new KeyNotFoundException($"页面未登记：{id}");
        }

        private static PageDefinition Page(int id, string prefab, int layer, bool fullScreen) => new PageDefinition
        {
            Id = id,
            Name = Path.GetFileNameWithoutExtension(prefab),
            Location = prefab,
            Layer = layer,
            FullScreen = fullScreen,
        };
    }
}
