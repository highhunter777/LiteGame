// 一类一文件：非首个 MonoBehaviour 无法序列化进 prefab。
using System.Collections.Generic;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Pool;
using TMPro;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Feedback
{
    /// <summary>
    /// 轻提示承载控件（多条并存）。
    /// </summary>
    public class Toast : MonoBehaviour
    {
        /// <summary>提示条模板（非激活；含 Text 子节点）。由模板 prefab 接线，运行时不变更。</summary>
        [Tooltip("提示条模板（非激活；含 Text 子节点）")]
        public RectTransform Template;

        /// <summary>单条默认时长（秒）。<see cref="Show(string, float)"/> 可逐条覆盖。</summary>
        public float Duration = 2f;

        /// <summary>同时可见条数上限；超出淘汰最旧。</summary>
        public int MaxVisible = 4;

        /// <summary>相邻条目间距（像素；容器负责排布）。</summary>
        public float Spacing = 8f;

        /// <summary>向上堆叠时的间距符号（+1 = 沿 +Y 生长；Y 向下为负的布局用 -1）。</summary>
        public int StackDirection = 1;

        private readonly List<Entry> _active = new List<Entry>(4);
        private ObjectPool<RectTransform> _pool;

        /// <summary>池中闲置条目数（诊断/测试面）。</summary>
        public int PooledCount => _pool?.UnusedCount ?? 0;

        /// <summary>累计淘汰条数（诊断/测试面）。</summary>
        public int DroppedCount { get; private set; }

        /// <summary>当前可见条数。</summary>
        public int VisibleCount => _active.Count;

        /// <summary>最早一条的文本（诊断/测试面；无可见条 = ""）。</summary>
        public string FirstVisibleText
        {
            get
            {
                if (_active.Count == 0 || _active[0].Item == null) return "";
                TMP_Text label = _active[0].Item.GetComponentInChildren<TMP_Text>(true);
                return label != null ? label.text : "";
            }
        }

        private sealed class Entry
        {
            public RectTransform Item;
            public float Remain;
        }

        /// <summary>弹一条轻提示（用默认时长）。</summary>
        public void Show(string text) => Show(text, Duration);

        /// <summary>弹一条轻提示（指定时长秒数）。多条并存——已有提示不受影响，各自计时。</summary>
        public void Show(string text, float seconds)
        {
            if (Template == null)
            {
                Log.Error("Toast Template 未接线——提示无法显示（核对 Toast 模板 prefab 接线）", LogTag.UI);
                return;
            }

            RectTransform item = Pool.Acquire();
            TMP_Text label = item.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;

            _active.Add(new Entry { Item = item, Remain = seconds > 0f ? seconds : Duration });

            while (_active.Count > MaxVisible && _active.Count > 0)
            {
                Entry oldest = _active[0];
                _active.RemoveAt(0);
                Retire(oldest);
                DroppedCount++;
            }
            ApplyLayout();
        }

        /// <summary>计时步进（由 <see cref="FeedbackService.Tick"/> 经 UIClock 驱动；测试可直接调用）。</summary>
        public void Tick(float deltaTime)
        {
            if (_active.Count == 0 || deltaTime <= 0f) return;

            bool expired = false;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                _active[i].Remain -= deltaTime;
                if (_active[i].Remain > 0f) continue;
                Retire(_active[i]);
                _active.RemoveAt(i);
                expired = true;
            }
            if (expired) ApplyLayout();
        }

        private void Retire(Entry entry)
        {
            if (entry?.Item == null) return;
            Pool.Release(entry.Item);
        }

        private ObjectPool<RectTransform> Pool => _pool ??= new ObjectPool<RectTransform>(
            create: () => Instantiate(Template, Template.parent),
            onGet: item => item.gameObject.SetActive(true),
            onRelease: item => item.gameObject.SetActive(false),
            onDestroy: item => Destroy(item.gameObject),
            maxIdle: MaxVisible,
            diagnoseDoubleRelease: DevBuildFacts.IsDevelopment);

        private void ApplyLayout()
        {
            var step = new Vector2(0f, (Spacing + Template.rect.height) * (StackDirection >= 0 ? 1f : -1f));
            for (int i = 0; i < _active.Count; i++)
                _active[i].Item.anchoredPosition = step * i;
        }
    }
}
