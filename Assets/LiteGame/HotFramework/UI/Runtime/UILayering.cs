using System;
using LiteFramework;
using UnityEngine;
using LiteGame.HotFramework.UI.Navigation;
using System.Collections.Generic;
using LiteGame.HotFramework.UI.Input;

namespace LiteGame.HotFramework.UI.Runtime
{
    /// <summary>默认层级策略：组基序 + 槽位（与 2.1 灰盒行为一致）。</summary>
    public sealed class DefaultLayerStrategy
    {
        public int ResolveSortingOrder(UILayerGroup group, int slot) => group.BaseDepth + slot;
    }

    /// <summary>
    /// 层级组：组内栈 + Depth 分配（分配规则经 <see cref="DefaultLayerStrategy"/> 注入）。
    /// </summary>
    public sealed class UILayerGroup
    {
        public const int DepthStride = 100;

        public string Name { get; }
        public int BaseDepth { get; }
        public Transform Root { get; }                  // UIRoot 下的组节点（实例化挂点）
        public UIStack Stack { get; } = new UIStack();
        private readonly DefaultLayerStrategy _layerStrategy;

        public UILayerGroup(string name, int baseDepth, Transform root, DefaultLayerStrategy layerStrategy)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            BaseDepth = baseDepth;
            Root = root ? root : throw new ArgumentNullException(nameof(root));
            _layerStrategy = layerStrategy ?? throw new ArgumentNullException(nameof(layerStrategy));
        }

        /// <summary>组容量已满（§6.2：容量不足拒绝并诊断——打开请求在入栈前被拒，不回卷复用 order）。</summary>
        public bool IsFull => Stack.Count >= DepthStride;

        /// <summary>统一重算组内排序：开序即深序（栈序号 → 策略解析 order）。
        /// 每次入栈 / 移除 / BringToFront / 复用后调用（§6.2）；O(栈深)——栈深有界（≤100）。</summary>
        public void RecalculateOrders()
        {
            var open = Stack.Open;
            for (int i = 0; i < open.Count; i++)
                open[i].AssignDepth(_layerStrategy.ResolveSortingOrder(this, i));
        }
    }

    /// <summary>
    /// UI 运行时根与层级组装配（从 <see cref="UIService"/> 外提的"装配"域，M3-6 §4.5）： 建 DDoL Root、按语义层名建组节点并分配深度、装输入底座（EventSystem）。
    /// </summary>
    internal static class UILayerGroupFactory
    {
        /// <summary>建根与全部层级组（顺序＝语义层索引，即 <see cref="PageDefinition.Layer"/>）。</summary>
        public static UILayerGroup[] Create(IReadOnlyList<string> groupNames, DefaultLayerStrategy strategy, out Transform root)
        {
            if (groupNames == null) throw new ArgumentNullException(nameof(groupNames));
            root = new GameObject("[UIRoot]").transform;
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(root.gameObject);   // EditMode 用例不得走 DDOL

            var groups = new UILayerGroup[groupNames.Count];
            for (int i = 0; i < groupNames.Count; i++)
            {
                var node = new GameObject(groupNames[i]).transform;
                node.SetParent(root, false);
                groups[i] = new UILayerGroup(groupNames[i], (i + 1) * UILayerGroup.DepthStride, node,
                    strategy ?? new DefaultLayerStrategy());
            }
            UIInput.EnsureEventSystem();          // 输入底座（幂等；§7 基础设施例外见 UIInput 判据）
            return groups;
        }
    }

    /// <summary>
    /// 遮盖推导（从 <see cref="UIService"/> 外提的纯推演）：以"**仍逻辑打开**的最高全屏界面"所在组为界 （含 Covered/Paused——§6.2：遮盖从仍打开且有遮盖能力的全部页面推导。
    /// </summary>
    internal sealed class UICoverageResolver
    {
        private readonly UILayerGroup[] _groups;
        private readonly UIFocusCoordinator _focus;

        public UICoverageResolver(UILayerGroup[] groups, UIFocusCoordinator focus)
        {
            _groups = groups ?? throw new ArgumentNullException(nameof(groups));
            _focus = focus ?? throw new ArgumentNullException(nameof(focus));
        }

        /// <summary>遮盖重算（幂等）。</summary>
        public void Recompute()
        {
            int coverThreshold = -1;                    // 严格低于该深度的组全遮
            foreach (var g in _groups)
                foreach (var f in g.Stack.Open)
                    if (f.IsOpen && f.Info.FullScreen)
                        coverThreshold = Math.Max(coverThreshold, g.BaseDepth);

            for (int i = _groups.Length - 1; i >= 0; i--)
            {
                var g = _groups[i];
                bool shouldCover = g.BaseDepth < coverThreshold;
                foreach (var f in g.Stack.Open)
                {
                    if (shouldCover && f.State == UIFormState.Active)
                    {
                        f.EnterCovered();
                        _focus.OnFormSuspended(f);            // 被遮页让出焦点（键盘不驱动不可交互页）
                    }
                    else if (!shouldCover && f.State == UIFormState.Covered)
                    {
                        f.EnterActiveFromCovered();
                        _focus.OnFormRevealed(f);             // 揭示页不抢占地恢复焦点
                    }
                }
            }
        }
    }
}
