using System;
using UnityEngine;
using System.Collections.Generic;
using LiteGame.HotFramework.UI.Widgets;

namespace LiteGame.HotFramework.UI.Pages
{
    public abstract class PageListRow : MonoBehaviour
    {
        public abstract void ValidateBindings(Action<string> reportMissing);

        protected static void Required(UnityEngine.Object value, string name, Action<string> reportMissing)
        {
            if (value == null) reportMissing(name);
        }
    }

    public sealed class PageListSource : IVirtualListSource
    {
        private static readonly PageListSource Empty = new PageListSource(0, null);
        private readonly Action<int, Component> _bind;

        private PageListSource(int count, Action<int, Component> bind)
        {
            Count = count;
            _bind = bind;
        }

        public int Count { get; }

        public void Bind(int index, Component item) => _bind(index, item);

        public static void Show<TData, TRow>(SimpleListView view, IReadOnlyList<TData> rows, Action<TRow, TData> render)
            where TRow : PageListRow
        {
            if (rows == null || rows.Count == 0)
            {
                Clear(view);
                return;
            }

            view.SetSource(new PageListSource(rows.Count, (index, item) => render(item.GetComponent<TRow>(), rows[index])));
        }

        public static void Clear(SimpleListView view) => view.SetSource(Empty);
    }
}
