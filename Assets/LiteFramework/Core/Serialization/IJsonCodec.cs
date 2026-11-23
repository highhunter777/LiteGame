namespace LiteFramework.Core.Serialization
{
    /// <summary>
    /// JSON 值类别（<see cref="IJsonNode.Kind"/> 用）。与 Newtonsoft 的 JTokenType 语义一一对应，
    /// 但不把第三方类型暴露进 Core——第三方映射留在适配层实现里。
    /// </summary>
    public enum JsonValueKind
    {
        Null = 0,
        Boolean = 1,
        Integer = 2,
        Float = 3,
        String = 4,
        Array = 5,
        Object = 6,
    }

    /// <summary>
    /// 只读 JSON 节点（Core 端口，零第三方）。
    /// </summary>
    public interface IJsonNode
    {
        /// <summary>本节点的值类别。</summary>
        JsonValueKind Kind { get; }

        /// <summary>本实现的紧凑 JSON 表达；不承诺不同实现之间的规范化字节一致。</summary>
        string ToCompactJson();

        /// <summary>将节点投影为对象；非法字段或类型返回 false，保留实现的对象映射规则。</summary>
        bool TryConvertTo<T>(out T value) where T : class;

        /// <summary>仅在类别为 <see cref="JsonValueKind.String"/> 时成功（空串照返回；是否接受空串由调用方判）。</summary>
        bool TryGetString(out string value);

        /// <summary>仅在类别为 <see cref="JsonValueKind.Integer"/> 时成功。</summary>
        bool TryGetInt64(out long value);

        /// <summary>仅在类别为 <see cref="JsonValueKind.Boolean"/> 时成功。</summary>
        bool TryGetBoolean(out bool value);

        /// <summary>仅当本节点是对象且存在该成员时成功（成员值为 null 也成功——由调用方按类别判）。</summary>
        bool TryGetMember(string name, out IJsonNode member);

        /// <summary>数组元素数；非数组为 0。</summary>
        int Count { get; }

        /// <summary>仅当本节点是数组且下标在界内时成功。</summary>
        bool TryGetElement(int index, out IJsonNode element);
    }

    /// <summary>
    /// 网络契约 JSON 编解码端口（Core，零第三方）。
    /// </summary>
    public interface IJsonCodec
    {
        /// <summary>解析任意 JSON 值（对象/数组/标量）；语法非法返回 false 且 <paramref name="node"/> 为 null。</summary>
        bool TryParse(string json, out IJsonNode node);

        /// <summary>JSON 字符串字面量（含首尾引号与转义）。<c>null</c> 视为空串（返回 <c>""</c>）。</summary>
        string Quote(string value);

        /// <summary>按契约设置序列化（字段名口径与两端一致）。</summary>
        string Serialize<T>(T value);

        /// <summary>按契约设置反序列化；空串/语法非法/形状不符返回 false（不抛）。</summary>
        bool TryDeserialize<T>(string json, out T value) where T : class;
    }
}
