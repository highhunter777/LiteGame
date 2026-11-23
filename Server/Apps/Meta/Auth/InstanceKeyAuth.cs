using System;
using System.Security.Cryptography;

namespace Server.Apps.Meta.Auth
{
    /// <summary>
    /// 比对实例密钥；缺失或非法凭据一律拒绝。
    /// </summary>
    internal static class InstanceKeyAuth
    {
        /// <summary>实例密钥比对：Bearer 原文按 Base64 解码后**常量时间**比较（防时序侧信道）。</summary>
        public static bool Matches(string provided, string expectedBase64)
        {
            if (provided == null || string.IsNullOrWhiteSpace(expectedBase64)) return false;
            byte[] expected;
            byte[] actual;
            try
            {
                expected = Convert.FromBase64String(expectedBase64);
                actual = Convert.FromBase64String(provided);
            }
            catch (FormatException)
            {
                return false;
            }
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
    }
}
