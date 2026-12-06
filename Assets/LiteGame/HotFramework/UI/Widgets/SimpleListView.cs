// 一类一文件：非首个 MonoBehaviour 无法序列化进 prefab。
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Widgets
{
    /// <summary>列表数据源契约：提供项数与逐项绑定回调。</summary>
    public interface IVirtualListSource
    {
        int Count { get; }
        void Bind(int index, Component item);
    }

    /// <summary>
    /// 轻量纵向列表控件：模板克隆并复用少量条目，支持 <see cref="IVirtualListSource"/> 与强类型泛型直绑。
    /// </summary>
    public sealed class SimpleListView : MonoBehaviour
    {
        [Tooltip("渲染项模板（保持非激活态）")]
        public RectTransform Template;
        public int Spacing = 8;

        private IVirtualListSource _source;
        private Action<int, Component> _bindCallback;
        private int _callbackCount;
        private readonly List<RectTransform> _items = new List<RectTransform>(16);

        /// <summary>克隆出新列表项节点时触发（供 UIPresentationHost 绑定动态子树上的表现组件）。</summary>
        public event Action<Transform> ItemCreated;

        public void SetSource(IVirtualListSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _bindCallback = null;
            _callbackCount = 0;
            Refresh();
        }

        /// <summary>强类型列表渲染：直接绑定数据列表与行组件，省去额外 Source 适配器包装。</summary>
        public void Show<TData, TRow>(IReadOnlyList<TData> rows, Action<TRow, TData> render)
            where TRow : Component
        {
            if (rows == null || rows.Count == 0 || render == null)
            {
                Clear();
                return;
            }
            _source = null;
            _callbackCount = rows.Count;
            _bindCallback = (index, item) => render(item.GetComponent<TRow>(), rows[index]);
            Refresh();
        }

        /// <summary>清空列表显示项（复用已克隆节点不销毁）。</summary>
        public void Clear()
        {
            _source = null;
            _bindCallback = null;
            _callbackCount = 0;
            for (int i = 0; i < _items.Count; i++)
                if (_items[i] != null) _items[i].gameObject.SetActive(false);
        }

        /// <summary>数据或语言变更后手动刷新。</summary>
        public void Refresh()
        {
            if (Template == null) return;
            int total = _source != null ? _source.Count : _callbackCount;
            const int cap = 64;
            int n = Math.Min(total, cap);
            RectTransform content = Template.parent as RectTransform;
            bool managedByLayout = content != null && content.TryGetComponent<LayoutGroup>(out _);
            bool structureChanged = false;
            while (_items.Count < n)
            {
                var item = Instantiate(Template, Template.parent);
                item.gameObject.SetActive(true);
                _items.Add(item);
                ItemCreated?.Invoke(item);
                structureChanged = true;
            }
            for (int i = 0; i < _items.Count; i++)
            {
                bool used = i < n;
                if (_items[i].gameObject.activeSelf != used)
                {
                    _items[i].gameObject.SetActive(used);
                    structureChanged = true;
                }
                if (!used) continue;
                if (!managedByLayout)
                    _items[i].anchoredPosition = new Vector2(0f, -i * (Template.sizeDelta.y + Spacing));
                if (_source != null) _source.Bind(i, _items[i]);
                else _bindCallback?.Invoke(i, _items[i]);
            }
            if (managedByLayout && structureChanged && content != null)
                LayoutRebuilder.MarkLayoutForRebuild(content);
        }
    }
}
