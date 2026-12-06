using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Widgets
{
    /// <summary>
    /// 轻量纵向循环复用列表：复用 <see cref="IVirtualListSource"/> 契约，配合 <see cref="ScrollRect"/>
    /// 仅实例化可视区域与上下缓冲的少量节点，滚动时回收并复用 Item，避免长列表产生大量网格与 Layout 重建。
    /// </summary>
    public sealed class LoopListView : MonoBehaviour
    {
        [Tooltip("承载滚动的 ScrollRect（留空则自动取同节点组件）")]
        public ScrollRect ScrollRect;

        [Tooltip("列表项模板（保持非激活态，位于 Content 下）")]
        public RectTransform Template;

        [Min(0f)] public float Spacing = 8f;
        [Min(0f)] public float PaddingTop = 0f;
        [Min(0f)] public float PaddingBottom = 0f;
        [Min(1)] public int BufferCount = 2;

        private IVirtualListSource _source;
        private readonly Dictionary<int, RectTransform> _visible = new Dictionary<int, RectTransform>(16);
        private readonly Stack<RectTransform> _pool = new Stack<RectTransform>(16);
        private readonly List<int> _recycleKeys = new List<int>(8);
        private int _lastFirst = -1;
        private int _lastEnd = -1;
        private bool _listening;

        /// <summary>首次克隆出新列表项节点时触发（供 UIPresentationHost 绑定动态子树上的表现组件）。</summary>
        public event Action<Transform> ItemCreated;

        public int ActiveItemCount => _visible.Count;
        public int PooledItemCount => _pool.Count;

        private void Awake()
        {
            if (ScrollRect == null) TryGetComponent(out ScrollRect);
        }

        private void OnEnable()
        {
            EnsureScrollListener();
        }

        private void OnDisable()
        {
            if (_listening && ScrollRect != null)
            {
                ScrollRect.onValueChanged.RemoveListener(OnScrollChanged);
                _listening = false;
            }
        }

        public void SetSource(IVirtualListSource source, bool resetScroll = true)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            EnsureScrollListener();
            if (resetScroll && ScrollRect != null && ScrollRect.content != null)
            {
                Vector2 pos = ScrollRect.content.anchoredPosition;
                ScrollRect.content.anchoredPosition = new Vector2(pos.x, 0f);
            }
            Refresh();
        }

        /// <summary>数据源变更后全量刷新高度与可视项。</summary>
        public void Refresh()
        {
            if (_source == null || Template == null || ScrollRect == null || ScrollRect.content == null) return;
            EnsureScrollListener();

            float itemHeight = Mathf.Max(1f, Template.rect.height > 0f ? Template.rect.height : Template.sizeDelta.y);
            int count = Math.Max(0, _source.Count);
            float totalHeight = count == 0
                ? PaddingTop + PaddingBottom
                : PaddingTop + PaddingBottom + count * itemHeight + Math.Max(0, count - 1) * Spacing;

            RectTransform content = ScrollRect.content;
            content.sizeDelta = new Vector2(content.sizeDelta.x, totalHeight);

            RecycleAll();
            _lastFirst = -1;
            _lastEnd = -1;
            UpdateVisible(forceRebind: true);
        }

        private void EnsureScrollListener()
        {
            if (_listening) return;
            if (ScrollRect == null) TryGetComponent(out ScrollRect);
            if (ScrollRect == null) return;
            ScrollRect.onValueChanged.AddListener(OnScrollChanged);
            _listening = true;
        }

        private void OnScrollChanged(Vector2 _) => UpdateVisible(forceRebind: false);

        private void UpdateVisible(bool forceRebind)
        {
            if (_source == null || Template == null || ScrollRect == null || ScrollRect.content == null) return;
            int count = _source.Count;
            if (count <= 0)
            {
                RecycleAll();
                return;
            }

            float itemHeight = Mathf.Max(1f, Template.rect.height > 0f ? Template.rect.height : Template.sizeDelta.y);
            float stride = itemHeight + Spacing;
            RectTransform viewport = ScrollRect.viewport != null ? ScrollRect.viewport : (RectTransform)ScrollRect.transform;
            float viewHeight = Mathf.Max(itemHeight, viewport.rect.height);
            float scrollY = Mathf.Max(0f, ScrollRect.content.anchoredPosition.y - PaddingTop);

            int first = Mathf.Clamp(Mathf.FloorToInt(scrollY / stride) - BufferCount, 0, count - 1);
            int last = Mathf.Clamp(Mathf.CeilToInt((scrollY + viewHeight) / stride) + BufferCount, 0, count - 1);

            if (!forceRebind && first == _lastFirst && last == _lastEnd) return;
            _lastFirst = first;
            _lastEnd = last;

            _recycleKeys.Clear();
            foreach (KeyValuePair<int, RectTransform> kv in _visible)
            {
                if (kv.Key < first || kv.Key > last)
                    _recycleKeys.Add(kv.Key);
            }
            for (int i = 0; i < _recycleKeys.Count; i++)
            {
                int idx = _recycleKeys[i];
                RectTransform item = _visible[idx];
                _visible.Remove(idx);
                if (item != null)
                {
                    item.gameObject.SetActive(false);
                    _pool.Push(item);
                }
            }

            for (int i = first; i <= last; i++)
            {
                if (!_visible.TryGetValue(i, out RectTransform item))
                {
                    item = AcquireItem();
                    _visible[i] = item;
                    item.anchoredPosition = new Vector2(item.anchoredPosition.x, -(PaddingTop + i * stride));
                    _source.Bind(i, item);
                }
                else if (forceRebind)
                {
                    item.anchoredPosition = new Vector2(item.anchoredPosition.x, -(PaddingTop + i * stride));
                    _source.Bind(i, item);
                }
            }
        }

        private RectTransform AcquireItem()
        {
            if (_pool.Count > 0)
            {
                RectTransform reused = _pool.Pop();
                reused.gameObject.SetActive(true);
                return reused;
            }
            RectTransform created = Instantiate(Template, ScrollRect.content);
            created.gameObject.SetActive(true);
            ItemCreated?.Invoke(created);
            return created;
        }

        private void RecycleAll()
        {
            foreach (RectTransform item in _visible.Values)
            {
                if (item == null) continue;
                item.gameObject.SetActive(false);
                _pool.Push(item);
            }
            _visible.Clear();
        }
    }
}
