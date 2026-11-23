using System;
using System.Collections.Generic;
using LiteFramework.Services.UI.Widgets.List;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Pages
{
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
