namespace LiteMath
{
    /// <summary>float 位型工具（位级比较与位型转换的唯一入口，防各处写法漂移；±0 位型不同即视为不同值）。</summary>
    public static class BitMath
    {
        /// <summary>FNV-1a 32 位初始偏移基准（全仓确定性位哈希唯一来源）。</summary>
        public const uint FnvOffset32 = 2166136261u;

        /// <summary>FNV-1a 32 位质数乘子（全仓确定性位哈希唯一来源）。</summary>
        public const uint FnvPrime32 = 16777619u;

        public static bool Equal(float a, float b) =>
            System.BitConverter.SingleToInt32Bits(a) == System.BitConverter.SingleToInt32Bits(b);

        /// <summary>位型视图（int32）——哈希折叠、差异报告等需要位面证据的场合取位的唯一入口。</summary>
        public static int Bits(float v) => System.BitConverter.SingleToInt32Bits(v);

        /// <summary>从 int32 位型精确还原 float（IEEE 754 逐位往返）。</summary>
        public static float FromBits(int bits) => System.BitConverter.Int32BitsToSingle(bits);
    }
}
