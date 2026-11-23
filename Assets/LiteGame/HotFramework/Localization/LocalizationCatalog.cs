using System;
using System.Collections.Generic;

namespace LiteFramework.Services.Localization
{
    /// <summary>
    /// 按键和语言登记文本，并按实例配置回退查询。
    /// </summary>
    public sealed class LocalizationCatalog
    {
        /// <summary>源语言；服务未指定初始语言时使用。</summary>
        public string SourceLocale { get; }

        /// <summary>请求语言缺少文本时使用的回退语言。</summary>
        public string FallbackLocale { get; }

        private readonly Dictionary<string, Dictionary<string, string>> _byKey;

        /// <summary>已登记的 locale（诊断/校验用）。</summary>
        private readonly HashSet<string> _locales = new HashSet<string>(StringComparer.Ordinal);

        public LocalizationCatalog(string sourceLocale, string fallbackLocale)
        {
            if (string.IsNullOrEmpty(sourceLocale)) throw new ArgumentException("sourceLocale 不能为空", nameof(sourceLocale));
            if (string.IsNullOrEmpty(fallbackLocale)) throw new ArgumentException("fallbackLocale 不能为空", nameof(fallbackLocale));
            SourceLocale = sourceLocale;
            FallbackLocale = fallbackLocale;
            _byKey = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        }

        /// <summary>已登记 key 数。</summary>
        public int KeyCount => _byKey.Count;

        /// <summary>已出现的 locale 数。</summary>
        public int LocaleCount => _locales.Count;

        /// <summary>登记一条（同 key 同 locale 覆盖；空 key/locale 显性拒绝——静默吞会让缺 key 更难查）。</summary>
        public LocalizationCatalog Add(string key, string locale, string text)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("key 不能为空", nameof(key));
            if (string.IsNullOrEmpty(locale)) throw new ArgumentException("locale 不能为空", nameof(locale));

            if (!_byKey.TryGetValue(key, out Dictionary<string, string> byLocale))
            {
                byLocale = new Dictionary<string, string>(StringComparer.Ordinal);
                _byKey.Add(key, byLocale);
            }
            byLocale[locale] = text;
            _locales.Add(locale);
            return this;
        }

        /// <summary>该 key 是否存在（任意 locale）。</summary>
        public bool HasKey(string key) => !string.IsNullOrEmpty(key) && _byKey.ContainsKey(key);

        /// <summary>
        /// 查询（**带回退信息**）。
        /// </summary>
        public bool TryGet(string key, string locale, out string text, out bool usedFallback)
        {
            text = null;
            usedFallback = false;
            if (string.IsNullOrEmpty(key)) return false;
            if (!_byKey.TryGetValue(key, out Dictionary<string, string> byLocale)) return false;

            if (!string.IsNullOrEmpty(locale) && byLocale.TryGetValue(locale, out string hit))
            {
                text = hit;
                return true;
            }

            if (byLocale.TryGetValue(FallbackLocale, out string source))
            {
                text = source;
                usedFallback = true;
                return true;
            }
            return false;
        }

        /// <summary>已知 locale 列表（诊断）。</summary>
        public IReadOnlyCollection<string> Locales => _locales;

    }

    /// <summary>复数类别（英文 one/other 显式选取）。</summary>
    public enum PluralCategory
    {
        /// <summary>单数（en: n == 1）。</summary>
        One = 0,
        /// <summary>复数（en: 其余；无复数语言一律走 Other）。</summary>
        Other = 1,
    }

}
