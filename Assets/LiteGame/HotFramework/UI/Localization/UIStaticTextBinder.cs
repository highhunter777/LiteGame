using LiteFramework;
using UnityEngine;
using UnityEngine.UI;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.Localization;

namespace LiteGame.HotFramework.UI.Localization
{
    /// <summary>
    /// 页面静态文案绑定：扫描页面根下的 <see cref="LTextKeyRef"/>，在页面打开与语言变更时按 key 写入。
    /// </summary>
    public sealed class UIStaticTextBinder
    {
        private readonly LTextKeyRef[] _refs;
        private readonly bool[] _warned;
        private ILocalizationService _locale;
        private IEventBus _events;
        private IEventSubscription _localeSub;

        public UIStaticTextBinder(Transform root)
        {
            _refs = root != null
                ? root.GetComponentsInChildren<LTextKeyRef>(true)
                : System.Array.Empty<LTextKeyRef>();
            _warned = new bool[_refs.Length];
        }

        public int Count => _refs.Length;

        /// <summary>
        /// 绑定语言服务并立即应用一次。同一实例重复调用会重新应用（页面复用后作者文本可能被外部改写），
        /// 但不会重复订阅。
        /// </summary>
        public void Bind(ILocalizationService localization, IEventBus events = null)
        {
            if (!ReferenceEquals(_locale, localization) || !ReferenceEquals(_events, events))
            {
                Unbind();
                _locale = localization;
                _events = events;
                if (_locale != null && _events != null && !_events.IsDisposed && _refs.Length > 0)
                    _localeSub = _events.Subscribe<LocaleChangedEvent>(OnLocaleChanged);
            }
            Apply();
        }

        /// <summary>解除语言订阅（页面关闭时由 UIForm 调用）。</summary>
        public void Unbind()
        {
            _localeSub?.Dispose();
            _localeSub = null;
            _events = null;
            _locale = null;
        }

        /// <summary>按当前语言重写全部静态文案；未绑定语言服务时保持作者文本。</summary>
        public void Apply()
        {
            if (_locale == null) return;
            for (int i = 0; i < _refs.Length; i++)
            {
                int index = i;
                SafeCall.Invoke(() => ApplyOne(index), $"UIStaticTextBinder[{_refs[index]?.name}]");
            }
        }

        private void OnLocaleChanged(LocaleChangedEvent _) => Apply();

        private void ApplyOne(int index)
        {
            LTextKeyRef reference = _refs[index];
            if (reference == null) return;
            if (string.IsNullOrWhiteSpace(reference.Key))
            {
                WarnOnce(index, $"[UIStaticTextBinder] 节点 {reference.name} 的 LTextKeyRef.Key 为空——跳过");
                return;
            }

            string text = _locale.Get(reference.Key);
            if (reference.TryGetComponent<TMPro.TMP_Text>(out var tmp))
            {
                tmp.text = text;
                return;
            }
            if (reference.TryGetComponent<Text>(out var legacy))
            {
                legacy.text = text;
                return;
            }

            WarnOnce(index, $"[UIStaticTextBinder] 节点 {reference.name} 缺 TMP_Text/Text——静态文案无法写入");
        }

        private void WarnOnce(int index, string message)
        {
            if (_warned[index]) return;
            _warned[index] = true;
            Log.Warning(message, LogTag.UI);
        }
    }

    /// <summary>
    /// 界面逻辑的可选能力：接受语言服务注入（《UI框架总设计》§5.1"可选能力"扩展——不进七回调主契约， 也不把语言服务焊进 IUIFormLogic：不关心文案的逻辑零成本不实现）。
    /// </summary>
    public interface ILocaleBound
    {
        /// <summary>绑定语言服务，重复绑定时先退订旧服务。</summary>
        void BindLocale(ILocalizationService localization);
    }
}
