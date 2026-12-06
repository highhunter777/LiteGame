using System;
using System.Collections.Generic;
using System.Threading;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Audio;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.HotFramework.UI.Mvp
{
    /// <summary>纯 C# 页面 Presenter 生命周期契约。</summary>
    public interface IUIPagePresenter : IDisposable
    {
        void Bind(UIForm form, IUIPageView view, IEventBus appEvents,
            ILocalizationService locale, UIService ui);
        void BindLocale(ILocalizationService locale);
        void OnInit(IUIData data);
        void OnShow(IUIData data);
        void OnUpdate(float deltaTime);
        void OnPause();
        void OnCover();
        void OnReveal();
        void OnHide();
    }

    /// <summary>
    /// 轻量 MVP 纯 C# Presenter 基类：
    /// 仅依赖强类型视图接口 <typeparamref name="TView"/>、全局领域总线 <see cref="AppEvents"/>
    /// 与注入的模块契约接口；零 MonoBehaviour / Unity UI 控件耦合。
    /// </summary>
    public abstract class PagePresenterBase<TView> : IUIPagePresenter where TView : class, IUIPageView
    {
        private SubscriptionBag _displaySubs;
        private List<IUISubPresenter> _subPresenters;
        private bool _shown;
        private bool _disposed;

        protected UIForm Form { get; private set; }
        protected TView View { get; private set; }
        protected IEventBus AppEvents { get; private set; }
        protected ILocalizationService Locale { get; private set; }
        protected UIService Nav { get; private set; }
        protected bool IsDisposed => _disposed;

        protected int DisplayGeneration => Form?.DisplayGeneration ?? 0;
        protected CancellationToken DisplayToken => Form?.DisplayToken ?? CancellationToken.None;
        protected bool IsDisplayCurrent(int generation) => !_disposed && Form != null && Form.IsDisplayCurrent(generation);

        void IUIPagePresenter.Bind(UIForm form, IUIPageView view, IEventBus appEvents,
            ILocalizationService locale, UIService ui)
        {
            if (_disposed) throw new ObjectDisposedException(GetType().Name);
            Form = form ?? throw new ArgumentNullException(nameof(form));
            View = view as TView ?? throw new InvalidOperationException(
                $"{GetType().Name} 需要视图接口 {typeof(TView).Name}，实际为 {view?.GetType().Name ?? "null"}");
            AppEvents = appEvents;
            Locale = locale;
            Nav = ui;
        }

        void IUIPagePresenter.BindLocale(ILocalizationService locale)
        {
            Locale = locale;
            if (_subPresenters == null) return;
            for (int i = 0; i < _subPresenters.Count; i++)
                _subPresenters[i].BindLocale(locale);
        }

        void IUIPagePresenter.OnInit(IUIData data) => OnInit(data);

        void IUIPagePresenter.OnShow(IUIData data)
        {
            ClearDisplaySubscriptions();
            _displaySubs = new SubscriptionBag();
            _shown = true;
            if (AppEvents != null && !AppEvents.IsDisposed)
                AppEvents.Subscribe(_displaySubs, (Action<LocaleChangedEvent>)HandleLocaleChanged);
            if (_subPresenters != null)
            {
                for (int i = 0; i < _subPresenters.Count; i++)
                    _subPresenters[i].OnShow();
            }
            OnShow(data);
        }

        void IUIPagePresenter.OnUpdate(float deltaTime)
        {
            if (_subPresenters != null)
            {
                for (int i = 0; i < _subPresenters.Count; i++)
                    _subPresenters[i].OnUpdate(deltaTime);
            }
            OnUpdate(deltaTime);
        }

        void IUIPagePresenter.OnPause() => OnPause();
        void IUIPagePresenter.OnCover() => OnCover();
        void IUIPagePresenter.OnReveal() => OnReveal();

        void IUIPagePresenter.OnHide()
        {
            _shown = false;
            try
            {
                if (_subPresenters != null)
                {
                    for (int i = _subPresenters.Count - 1; i >= 0; i--)
                        _subPresenters[i].OnHide();
                }
                OnHide();
            }
            finally
            {
                ClearDisplaySubscriptions();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _shown = false;
            try
            {
                if (_subPresenters != null)
                {
                    for (int i = _subPresenters.Count - 1; i >= 0; i--)
                        _subPresenters[i].Dispose();
                    _subPresenters.Clear();
                }
                OnDispose();
            }
            finally
            {
                ClearDisplaySubscriptions();
                Form = null;
                View = null;
                AppEvents = null;
                Locale = null;
                Nav = null;
            }
        }

        /// <summary>挂载子区块 Presenter（自动绑定当前页上下文并跟随父页 Show / Update / Hide / Locale / Dispose）。</summary>
        protected TSub AddSubPresenter<TSub>(TSub sub) where TSub : class, IUISubPresenter
        {
            if (_disposed) throw new ObjectDisposedException(GetType().Name);
            if (sub == null) throw new ArgumentNullException(nameof(sub));
            if (Form == null)
                throw new InvalidOperationException($"{GetType().Name} 尚未完成 Bind，请在 OnInit 或 OnShow 中挂载子 Presenter");

            _subPresenters ??= new List<IUISubPresenter>(4);
            if (_subPresenters.Contains(sub)) return sub;

            sub.Bind(Form, AppEvents, Locale, Nav);
            _subPresenters.Add(sub);
            if (_shown) sub.OnShow();
            return sub;
        }

        protected virtual void OnInit(IUIData data) { }
        protected abstract void OnShow(IUIData data);
        protected virtual void OnUpdate(float deltaTime) { }
        protected virtual void OnPause() { }
        protected virtual void OnCover() { }
        protected virtual void OnReveal() { }
        protected virtual void OnHide() { }
        protected virtual void OnLanguageChanged() { }
        protected virtual void OnDispose() { }

        protected void TrackDisposable(IDisposable resource)
        {
            if (resource == null) return;
            _displaySubs ??= new SubscriptionBag();
            _displaySubs.Add(resource);
        }

        /// <summary>登记展示期退订动作（用于 View C# 事件解绑，页面隐藏或复用前自动执行）。</summary>
        protected void TrackUnbind(Action unbind)
        {
            if (unbind == null) return;
            TrackDisposable(new ActionUnbind(unbind));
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

        protected void ShowToast(string text) => Form?.ShowToast(text);

        protected string Translate(string key, params object[] args)
            => Locale == null ? key : args.Length == 0 ? Locale.Get(key) : Locale.Format(key, args);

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

        private void HandleLocaleChanged(LocaleChangedEvent _)
        {
            if (_disposed) return;
            View?.RefreshLocalizedTexts();
            if (_subPresenters != null)
            {
                for (int i = 0; i < _subPresenters.Count; i++)
                    _subPresenters[i].OnLanguageChanged();
            }
            OnLanguageChanged();
        }

        private void ClearDisplaySubscriptions()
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
}
