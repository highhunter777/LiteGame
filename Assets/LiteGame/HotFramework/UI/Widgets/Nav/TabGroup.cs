using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiteFramework.Services.UI.Widgets.Nav
{
    /// <summary>页签组：N 个按钮互斥选中；选中态 = 可交互反转 + 高亮色。onTabChanged(index)。
    /// </summary>
    public class TabGroup : MonoBehaviour
    {
        [Tooltip("页签按钮（顺序即索引）")]
        public List<Button> Tabs = new List<Button>();
        public Color SelectedColor;
        public Color NormalColor;

        private int _selected = -1;
        public int Selected => _selected;
        public event Action<int> OnTabChanged;

        private void Awake()
        {
            for (int i = 0; i < Tabs.Count; i++)
            {
                int index = i;
                Tabs[i].onClick.AddListener(() => Select(index));
            }
        }

        /// <summary>选中页签（编程切换与点击同一入口；会触发 <see cref="OnTabChanged"/>）。</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= Tabs.Count) return;
            if (_selected == index) return;
            _selected = index;
            RefreshTabs();
            OnTabChanged?.Invoke(index);
        }

        /// <summary>
        /// 静默选中（只改选中态与配色，**不触发** <see cref="OnTabChanged"/>）： 页面初值/程序重设走这里——与 Slider/Toggle/Dropdown 的"程序 Set 不触发回调"语义对齐。
        /// </summary>
        public void SelectSilent(int index)
        {
            if (index < 0 || index >= Tabs.Count) return;
            _selected = index;
            RefreshTabs();
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < Tabs.Count; i++)
            {
                var img = Tabs[i].GetComponent<Image>();
                if (img != null) img.color = i == _selected ? SelectedColor : NormalColor;
            }
        }

    }

}
