using System;
using System.Collections.Generic;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Event;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.HotFramework.UI.Localization;
using LiteGame.HotFramework.UI.Navigation;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Pages
{
    public abstract class PageLogicBase : MonoBehaviour, IUIFormLogic, ILocaleBound
    {
        private readonly List<Action> _unsubscribe = new List<Action>();
        private readonly Dictionary<TMP_Text, Action> _localizedText = new Dictionary<TMP_Text, Action>();
        private IEventSubscription _localeSub;
        private bool _showing;

        protected UIForm Form { get; private set; }
        protected ILocalizationService Locale { get; private set; }
        protected IEventBus Events => Form?.Events;
        protected PageServices Services => Form?.PageContext as PageServices;
        protected UINavigationController Nav => Require(Services?.Nav, "导航");

        public abstract void ValidateBindings(Action<string> reportMissing);

        protected static void Required(UnityEngine.Object value, string name, Action<string> reportMissing)
        {
            if (value == null) reportMissing(name);
        }

        protected static void RequiredList<T>(SimpleListView list, string name, Action<string> reportMissing)
            where T : PageListRow
        {
            Required(list, name, reportMissing);
            if (list == null) return;
            Required(list.Template, name + ".Template", reportMissing);
            if (list.Template == null) return;
            T row = list.Template.GetComponent<T>();
            string rowName = name + ".Template." + typeof(T).Name;
            Required(row, rowName, reportMissing);
            if (row != null) row.ValidateBindings(field => reportMissing(rowName + "." + field));
        }

        void IUIFormLogic.OnInit(UIForm form, IUIData data)
        {
            Form = form ?? throw new ArgumentNullException(nameof(form));
            ValidateBindings(name => throw new InvalidOperationException($"{GetType().Name} 缺少 Prefab 引用 {name}"));
        }

        void IUIFormLogic.OnShow(IUIData data)
        {
            ClearDisplayBindings();
            _showing = true;
            SubscribeLocale();
            OnShow(data);
        }

        void IUIFormLogic.OnUpdate(float deltaTime) => OnUpdate(deltaTime);
        void IUIFormLogic.OnPause() { }
        void IUIFormLogic.OnCover() { }
        void IUIFormLogic.OnReveal() => OnReveal();

        void IUIFormLogic.OnHide()
        {
            try { OnPageHide(); }
            finally { ClearDisplayBindings(); }
        }

        void IUIFormLogic.Release()
        {
            ClearDisplayBindings();
            Locale = null;
        }

        public void BindLocale(ILocalizationService localization)
        {
            if (ReferenceEquals(Locale, localization)) return;
            Locale = localization;
            if (_showing) SubscribeLocale();
        }

        private void SubscribeLocale()
        {
            _localeSub?.Dispose();
            _localeSub = null;
            if (Locale != null && Events != null && !Events.IsDisposed)
                _localeSub = Events.Subscribe<LocaleChangedEvent>(RefreshLocale);
        }

        private void ClearDisplayBindings()
        {
            _localeSub?.Dispose();
            _localeSub = null;
            _showing = false;
            foreach (Action unsubscribe in _unsubscribe) unsubscribe();
            _unsubscribe.Clear();
            _localizedText.Clear();
        }

        protected abstract void OnShow(IUIData data);
        protected virtual void OnUpdate(float deltaTime) { }
        protected virtual void OnReveal() { }
        protected virtual void OnPageHide() { }
        protected virtual void OnLanguageChanged() { }

        protected void TrackListener(Action unsubscribe) => _unsubscribe.Add(unsubscribe);

        protected void Subscribe<T>(Action<T> handler, int priority = 0) where T : class
        {
            if (Events == null || Events.IsDisposed) return;
            IEventSubscription sub = Events.Subscribe(handler, priority);
            TrackListener(sub.Dispose);
        }

        protected void Listen(UnityEvent source, UnityAction handler)
        {
            source.AddListener(handler);
            TrackListener(() => source.RemoveListener(handler));
        }

        protected void Listen<T>(UnityEvent<T> source, UnityAction<T> handler)
        {
            source.AddListener(handler);
            TrackListener(() => source.RemoveListener(handler));
        }

        protected void OnButtonClick(Button button, UnityAction handler) => Listen(button.onClick, handler);

        protected void SetTextKey(TMP_Text label, string key, params object[] args)
        {
            void Refresh() => label.text = Translate(key, args);
            _localizedText[label] = Refresh;
            Refresh();
        }

        private void RefreshLocale(LocaleChangedEvent _)
        {
            foreach (Action refresh in _localizedText.Values) refresh();
            OnLanguageChanged();
        }

        protected string Translate(string key, params object[] args)
            => Locale == null ? key : args.Length == 0 ? Locale.Get(key) : Locale.Format(key, args);

        protected void SetText(TMP_Text label, string value)
        {
            _localizedText.Remove(label);
            if (label.TryGetComponent(out LTextLabel reveal)) reveal.Reveal(value);
            else label.text = value;
        }

        protected static void SetDropdownOptions(Dropdown dropdown, IReadOnlyList<string> options)
        {
            int selected = dropdown.value;
            var entries = new List<Dropdown.OptionData>(options.Count);
            foreach (string option in options) entries.Add(new Dropdown.OptionData(option));
            dropdown.options = entries;
            dropdown.SetValueWithoutNotify(Mathf.Clamp(selected, 0, Mathf.Max(0, entries.Count - 1)));
            dropdown.RefreshShownValue();
        }

        protected void ShowToast(string text) => Form.ShowToast(text);

        protected TContext RequireContext<TContext>() where TContext : PageServices
            => Require(Services as TContext, typeof(TContext).Name);

        protected void CloseSelf()
        {
            if (Services != null) Nav.CloseIfOpenAsync(Form.Id).ForgetLogged("PageLogic.close");
        }

        protected void Go(int pageId, IUIData data = null)
            => Nav.GoAsync(pageId, data).ForgetLogged("PageLogic.go");

        protected void Replace(int pageId, IUIData data = null)
            => Nav.ReplaceAsync(pageId, data).ForgetLogged("PageLogic.replace");

        private static T Require<T>(T value, string name) where T : class
            => value ?? throw new InvalidOperationException("页面未注入 PageServices（缺 " + name + "）");
    }

    /// <summary>页面共同导航能力；业务上下文在所属功能内定义。</summary>
    public class PageServices
    {
        public PageServices(UINavigationController nav, UIService ui)
        { Nav = nav ?? throw new ArgumentNullException(nameof(nav)); UI = ui ?? throw new ArgumentNullException(nameof(ui)); }
        public UINavigationController Nav { get; }
        public UIService UI { get; }
    }
}
