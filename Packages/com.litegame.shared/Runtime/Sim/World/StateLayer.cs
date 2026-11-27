using System;

namespace LiteSim.World
{
    /// <summary>
    /// 字段的同步层次与代码生成元数据——作为 Checksum、快照摘要、脏位掩码与编解码的单一真相源。
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class StateLayerAttribute : Attribute
    {
        public StateLayer Layer { get; }

        /// <summary>复合值的标量分量名（null = 叶子字段，不展开）。</summary>
        public string[] Flatten { get; }

        /// <summary>线上承载类型名（null = 按本字段类型推断）。</summary>
        public string WireType { get; }

        /// <summary>子槽索引条件（-1 = 无条件）。</summary>
        public int OnlySlotIndex { get; }

        /// <summary>当子槽索引 != OnlySlotIndex 时的层次。</summary>
        public StateLayer OtherwiseLayer { get; }

        /// <summary>是否为关键状态（不可靠增量差分下触发粘滞重发）。</summary>
        public bool Sticky { get; }

        /// <summary>是否参与 Checksum 折叠（默认 true；例如运行态 GM 规则位可设为 false）。</summary>
        public bool InChecksum { get; }

        public StateLayerAttribute(StateLayer layer, string[] flatten = null, string wireType = null,
            int onlySlotIndex = -1, StateLayer otherwiseLayer = StateLayer.Private,
            bool sticky = false, bool inChecksum = true)
        {
            Layer = layer;
            Flatten = flatten;
            WireType = wireType;
            OnlySlotIndex = onlySlotIndex;
            OtherwiseLayer = otherwiseLayer;
            Sticky = sticky;
            InChecksum = inChecksum;
        }
    }

    /// <summary>同步层次取值（公共面 / 私有面 / 仅内部确定性态）。</summary>
    public enum StateLayer
    {
        Public = 0,
        Private = 1,
        Internal = 2,
    }
}
