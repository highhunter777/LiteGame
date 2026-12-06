using System;
using System.Threading;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Audio;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.HotFramework.UI.Mvp
{
    /// <summary>挂载于父页面 Presenter 下的子区块 Presenter 生命周期契约。</summary>
    public interface IUISubPresenter : IDisposable
    {
        void Bind(UIForm form, IEventBus appEvents,
            ILocalizationService locale, UIService ui);
        void BindLocale(ILocalizationService locale);
        void OnShow();
        void OnUpdate(float deltaTime);
        void OnHide();
        void OnLanguageChanged();
    }

    /// <summary>
    /// 轻量纯 C# 子 Presenter 基类：共享父页面的 <see cref="AppEvents"/>、
    /// 导航器与展示周期，拥有独立 <see cref="SubscriptionBag"/>，在父页隐藏或释放时自动退订与清理。
    /// </summary>
    public abstract class SubPresenterBase : IUISubPresenter
    {
        private SubscriptionBag _displaySubs;
        private bool _disposed;

        protected UIForm Form { get; private set; }
        protected IEventBus AppEvents { get; private set; }
        protected ILocalizationService Locale { get; private set; }
        protected UIService Nav { get; private set; }
        protected bool IsDisposed => _disposed;
        protected int DisplayGeneration => Form?.DisplayGeneration ?? 0;
        protected CancellationToken DisplayToken => Form?.DisplayToken ?? CancellationToken.None;

        void IUISubPresenter.Bind(UIForm form, IEventBus appEvents,
            ILocalizationService locale, UIService ui)
        {
            if (_disposed) throw new ObjectDisposedException(GetType().Name);
            Form = form ?? throw new ArgumentNullException(nameof(form));
            AppEvents = appEvents;
            Locale = locale;
            Nav = ui;
        }

        void IUISubPresenter.BindLocale(ILocalizationService locale) => Locale = locale;

        void IUISubPresenter.OnShow()
        {
            if (_disposed) return;
            ClearSubscriptions();
            _displaySubs = new SubscriptionBag();
            OnShow();
        }

        void IUISubPresenter.OnUpdate(float deltaTime)
        {
            if (!_disposed) OnUpdate(deltaTime);
        }

        void IUISubPresenter.OnHide()
        {
            try
            {
                if (!_disposed) OnHide();
            }
            finally
            {
                ClearSubscriptions();
            }
        }

        void IUISubPresenter.OnLanguageChanged()
        {
            if (!_disposed) OnLanguageChanged();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { OnDispose(); }
            finally
            {
                ClearSubscriptions();
                Form = null;
                AppEvents = null;
                Locale = null;
                Nav = null;
            }
        }

        protected abstract void OnShow();
        protected virtual void OnUpdate(float deltaTime) { }
        protected virtual void OnHide() { }
        protected virtual void OnLanguageChanged() { }
        protected virtual void OnDispose() { }

        protected void TrackUnbind(Action unbind)
        {
            if (unbind == null) return;
            _displaySubs ??= new SubscriptionBag();
            _displaySubs.Add(new ActionUnbind(unbind));
        }

        protected IEventSubscription OnDomainEvent<TEvent>(Action<TEvent> handler)
            where TEvent : class
        {
            if (AppEvents == null || AppEvents.IsDisposed) return null;
            _displaySubs ??= new SubscriptionBag();
            return AppEvents.Subscribe(_displaySubs, handler);
        }

        protected void PlaySound(UISoundKind kind, UIAudioPreset overridePreset = null)
            => Form?.PlayAudio(kind, overridePreset);

        protected void Go(int pageId, IUIData data = null)
            => RequireNav().GoAsync(pageId, data).ForgetLogged(GetType().Name + ".go");

        protected void Replace(int pageId, IUIData data = null)
            => RequireNav().ReplaceAsync(pageId, data).ForgetLogged(GetType().Name + ".replace");

        protected void CloseSelf()
        {
            if (Nav != null && Form != null)
                Nav.CloseIfOpenAsync(Form.Id).ForgetLogged(GetType().Name + ".close");
        }

        protected UIService RequireNav()
            => Nav ?? throw new InvalidOperationException($"{GetType().Name} 未注入 UIService");

        private void ClearSubscriptions()
        {
            _displaySubs?.Dispose();
            _displaySubs = null;
        }

        private sealed class ActionUnbind : IDisposable
        {
            private Action _unbind;
            public ActionUnbind(Action unbind) => _unbind = unbind;
            public void Dispose()
            {
                _unbind?.Invoke();
                _unbind = null;
            }
        }
    }

    /// <summary>绑定强类型子视图接口的纯 C# 子 Presenter 基类。</summary>
    public abstract class SubPresenterBase<TSubView> : SubPresenterBase where TSubView : class
    {
        protected TSubView SubView { get; }

        protected SubPresenterBase(TSubView subView)
        {
            SubView = subView ?? throw new ArgumentNullException(nameof(subView));
        }
    }
}
