using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LiteGame.HotFramework.UI.Anim;
using System;

namespace LiteGame.HotFramework.UI.Widgets
{
    /// <summary>控件基类：可交互性 + 按压微动效 hook（走 UIFx 原语——全项目唯一 tween 出口）。
    /// 派生类覆写 Awake 时必须调 base.Awake()；OnClick/OnInteractableChanged 为多态挂点。</summary>
    public class UIWidget : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private bool interactable = true;
        [SerializeField] private bool pressFx = true;

        /// <summary>可交互（false = 视觉走禁用态且吞点击；具体视觉由派生类实现 OnInteractableChanged）。</summary>
        public bool Interactable
        {
            get => interactable;
            set
            {
                if (interactable == value) return;
                interactable = value;
                OnInteractableChanged(value);
            }
        }

        protected virtual void Awake() { }

        public virtual void OnPointerClick(PointerEventData eventData)
        {
            if (!interactable) return;
            PlayPressFx();
            OnClick();
        }

        /// <summary>按压微动效（默认 UIFx.Pulse——缺省参走 <see cref="UIFxDefaults"/> 单源；
        /// 子类可覆写，禁引第二套 tween 路径）。</summary>
        public virtual void PlayPressFx()
        {
            if (!pressFx) return;
            var graphic = GetComponent<Graphic>();
            if (graphic != null) UIFx.Pulse(graphic);
        }

        /// <summary>点击语义（派生类覆写；如 StateButton 覆写为空——按压动效已并入其连点保护路径）。</summary>
        protected virtual void OnClick() { }

        /// <summary>可交互性变更挂点（派生类刷新视觉）。</summary>
        protected virtual void OnInteractableChanged(bool value) { }
    }

    /// <summary>
    /// 自持可交互语义的控件（非 <c>Selectable</c> 的封装件）——受控 API <c>SetInteractable</c> 的第三解析面。
    /// </summary>
    public interface IUIInteractable
    {
        /// <summary>可交互（false = 控件禁用；表现由 inner Selectable 的 disabled 态承担）。</summary>
        bool Interactable { get; set; }
    }

    /// <summary>
    /// 受控属性声明（《UI编辑器工具专项设计》§5"受控属性"面板）：标在**自有控件组件的序列化字段**上， 声明"该成员属内容作者可改的受控面"。
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class UIWidgetPropertyAttribute : Attribute
    {
        /// <summary>面板显示名（留空＝用字段名）。</summary>
        public string DisplayName;

        public UIWidgetPropertyAttribute(string displayName = null)
        {
            DisplayName = displayName;
        }
    }
}
