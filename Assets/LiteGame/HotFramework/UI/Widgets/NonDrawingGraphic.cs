using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Widgets
{
    /// <summary>
    /// 零绘制射线热区组件：只参与 <see cref="GraphicRaycaster"/> 命中检测，不生成任何网格顶点，
    /// 用于替代 <c>Image (alpha = 0)</c> 做全屏点击遮罩或扩大按钮点击热区，避免无意义 Overdraw。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NonDrawingGraphic : Graphic
    {
        public override void SetMaterialDirty() { }
        public override void SetVerticesDirty() { }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }
    }
}
