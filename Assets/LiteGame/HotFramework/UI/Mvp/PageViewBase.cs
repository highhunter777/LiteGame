using System;
using System.Collections.Generic;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Mvp
{
    /// <summary>纯 UI 视图契约：负责 Prefab 控件绑定校验、向 Presenter 暴露强类型交互事件与受控渲染。</summary>
    public interface IUIPageView
    {
        void ValidateBindings(Action<string> reportMissing);
        void BindViewContext(ILocalizationService locale, Action<Transform> notifyDynamicSubtree);
        void RefreshLocalizedTexts();
        void UnbindViewContext();
    }

    /// <summary>
    /// 轻量 MVP 纯 View 基类（挂载于 Prefab 根节点）：
    /// 严禁持有业务服务、导航控制器或异步用例编排；仅维护控件序列化引用、通过 C# 事件暴露用户输入，
    /// 并实现由 Presenter 调用的渲染方法。
    /// </summary>
    public abstract class PageViewBase : MonoBehaviour, IUIPageView
    {
        private readonly List<Action> _unbindActions = new List<Action>();
        private readonly Dictionary<TMP_Text, Action> _localizedText = new Dictionary<TMP_Text, Action>();
        private Action<Transform> _notifyDynamicSubtree;

        protected ILocalizationService Locale { get; private set; }

        public abstract void ValidateBindings(Action<string> reportMissing);

        public void BindViewContext(ILocalizationService locale, Action<Transform> notifyDynamicSubtree)
        {
            UnbindViewContext();
            Locale = locale;
            _notifyDynamicSubtree = notifyDynamicSubtree;
            OnBindView();
        }

        public void RefreshLocalizedTexts()
        {
            foreach (Action refresh in _localizedText.Values)
                refresh();
            OnLanguageRefreshed();
        }

        public void UnbindViewContext()
        {
            try
            {
                OnUnbindView();
            }
            finally
            {
                for (int i = _unbindActions.Count - 1; i >= 0; i--)
                    _unbindActions[i]();
                _unbindActions.Clear();
                _localizedText.Clear();
                Locale = null;
                _notifyDynamicSubtree = null;
            }
        }

        /// <summary>子类覆写：安装控件到视图事件的监听（不含业务决策）。</summary>
        protected virtual void OnBindView() { }

        /// <summary>子类覆写：清理临时渲染节点与视图级资源。</summary>
        protected virtual void OnUnbindView() { }

        /// <summary>子类覆写：语言切换后刷新列表等派生展示文本。</summary>
        protected virtual void OnLanguageRefreshed() { }

        protected static void Required(UnityEngine.Object value, string name, Action<string> reportMissing)
        {
            if (value == null) reportMissing(name);
        }

        protected static void RequiredList<TRow>(SimpleListView list, string name, Action<string> reportMissing)
            where TRow : PageListRow
        {
            Required(list, name, reportMissing);
            if (list == null) return;
            Required(list.Template, name + ".Template", reportMissing);
            if (list.Template == null) return;
            TRow row = list.Template.GetComponent<TRow>();
            string rowName = name + ".Template." + typeof(TRow).Name;
            Required(row, rowName, reportMissing);
            if (row != null) row.ValidateBindings(field => reportMissing(rowName + "." + field));
        }

        protected void TrackUnbind(Action unbind)
        {
            if (unbind != null) _unbindActions.Add(unbind);
        }

        protected void Listen(UnityEvent source, UnityAction handler)
        {
            if (source == null || handler == null) return;
            source.AddListener(handler);
            TrackUnbind(() => source.RemoveListener(handler));
        }

        protected void Listen<T>(UnityEvent<T> source, UnityAction<T> handler)
        {
            if (source == null || handler == null) return;
            source.AddListener(handler);
            TrackUnbind(() => source.RemoveListener(handler));
        }

        protected void BindListView(SimpleListView list)
        {
            if (list == null) return;
            Action<Transform> onCreated = NotifyDynamicSubtree;
            list.ItemCreated += onCreated;
            TrackUnbind(() => list.ItemCreated -= onCreated);
        }

        protected void BindListView(LoopListView list)
        {
            if (list == null) return;
            Action<Transform> onCreated = NotifyDynamicSubtree;
            list.ItemCreated += onCreated;
            TrackUnbind(() => list.ItemCreated -= onCreated);
        }

        protected void NotifyDynamicSubtree(Transform root)
        {
            if (root != null) _notifyDynamicSubtree?.Invoke(root);
        }

        protected void SetTextKey(TMP_Text label, string key, params object[] args)
        {
            if (label == null) return;
            void Refresh() => label.text = Translate(key, args);
            _localizedText[label] = Refresh;
            Refresh();
        }

        protected void SetText(TMP_Text label, string value)
        {
            if (label == null) return;
            _localizedText.Remove(label);
            label.text = value;
        }

        protected string Translate(string key, params object[] args)
            => Locale == null ? key : args.Length == 0 ? Locale.Get(key) : Locale.Format(key, args);

        protected static void SetDropdownOptions(Dropdown dropdown, IReadOnlyList<string> options)
        {
            if (dropdown == null || options == null) return;
            int selected = dropdown.value;
            var entries = new List<Dropdown.OptionData>(options.Count);
            for (int i = 0; i < options.Count; i++)
                entries.Add(new Dropdown.OptionData(options[i]));
            dropdown.options = entries;
            dropdown.SetValueWithoutNotify(Mathf.Clamp(selected, 0, Mathf.Max(0, entries.Count - 1)));
            dropdown.RefreshShownValue();
        }
    }
}
