using System;
using System.Collections.Generic;

namespace LiteGame.App.Content.Config
{
    /// <summary>
    /// key 命名校验（key 命名 `UI.&lt;页面&gt;.&lt;语义&gt;` / `Common.&lt;语义&gt;`）。
    /// </summary>
    public static class LTextKey
    {
        /// <summary>允许的顶层前缀。</summary>
        public static IReadOnlyList<string> AllowedPrefixes { get; } = Array.AsReadOnly(new[] { "UI", "Common" });

        /// <summary>校验 key 命名。返回 null = 合格，否则为拒绝原因。</summary>
        public static string Validate(string key)
        {
            if (string.IsNullOrEmpty(key)) return "key 为空";
            if (key.Length > 160) return $"key 过长（{key.Length}）";

            string[] parts = key.Split('.');
            if (parts.Length < 2) return "key 至少两段（前缀.语义）";

            bool prefixOk = false;
            foreach (string p in AllowedPrefixes)
                if (string.Equals(parts[0], p, StringComparison.Ordinal)) { prefixOk = true; break; }
            if (!prefixOk)
                return $"顶层前缀必须是 {string.Join("/", AllowedPrefixes)} 之一，实为 '{parts[0]}'";

            foreach (string seg in parts)
            {
                if (seg.Length == 0) return "含空段";
                foreach (char c in seg)
                {
                    bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')
                              || (c >= '0' && c <= '9') || c == '_';
                    if (!ok) return $"段 '{seg}' 含非法字符 '{c}'（只允许字母数字与下划线）";
                }
            }
            return null;
        }
    }

}
