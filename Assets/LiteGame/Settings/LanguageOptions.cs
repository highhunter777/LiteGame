using System;
using LiteFramework.Services.Localization;

namespace LiteGame.Settings
{
    /// <summary>支持的语言码与设置下拉选项单源；未知存档值回落源语言。</summary>
    public static class LanguageOptions
    {
        public const string Default = LocalizationCatalog.SourceLocale;
        public const int Count = 2;

        public static string CodeAt(int index)
            => index == 1 ? LocalizationCatalog.EnglishLocale : Default;

        public static string LabelKeyAt(int index)
            => index == 1 ? "UI.Settings.Language.En" : "UI.Settings.Language.Zh";

        public static int IndexOf(string code)
            => string.Equals(code, LocalizationCatalog.EnglishLocale, StringComparison.Ordinal) ? 1 : 0;

        public static string Normalize(string code) => CodeAt(IndexOf(code));
    }
}
