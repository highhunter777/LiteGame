using LiteGame.App.Content.Config;
using System;
using System.Collections.Generic;
using Xunit;
using LiteFramework.Services.Localization;


namespace LiteFramework.Tests
{
    /// <summary>
    /// 本地化（《UI框架总设计》§9）：目录查询、回退链、缺 key 策略、复数选取、
    /// 参数转义与 key 命名校验。
    /// </summary>
    public sealed class LocalizationTests
    {
        private static LocalizationCatalog Catalog()
        {
            var c = new LocalizationCatalog("zh-CN", "zh-CN");
            c.Add("UI.Main.Title", "zh-CN", "主界面");
            c.Add("UI.Main.Title", "en", "Main");
            c.Add("Common.Ok", "zh-CN", "确定");          // 故意只有源语言
            c.Add("UI.Main.Count", "zh-CN", "{0} 个");
            c.Add("UI.Main.Count", "en", "{0} items");
            c.Add("UI.Main.Count.one", "en", "{0} item");
            c.Add("UI.Main.Count.other", "en", "{0} items");
            return c;
        }

        [Fact]
        public void 目录实例_独立源语言回退与服务默认语言()
        {
            var catalog = new LocalizationCatalog("ja", "en");
            catalog.Add("UI.Hello", "ja", "source").Add("UI.Hello", "en", "fallback");
            Assert.True(catalog.TryGet("UI.Hello", "fr", out string text, out bool fallback));
            Assert.Equal("fallback", text);
            Assert.True(fallback);
            Assert.Equal("source", new LocalizationService(catalog, null).Get("UI.Hello"));
            Assert.Throws<ArgumentException>(() => new LocalizationCatalog(null, "en"));
            Assert.Throws<ArgumentException>(() => new LocalizationCatalog("ja", ""));
        }

        // ---- 目录查询与回退链 ----

        [Fact]
        public void 目标语言缺失_回退源语言并标记()
        {
            // §9"发布期先回退源语言"
            Assert.True(Catalog().TryGet("Common.Ok", "en", out string t, out bool fb));
            Assert.Equal("确定", t);
            Assert.True(fb, "回退必须可观测——否则覆盖率统计失真");
        }

        [Fact]
        public void 源语言也没有_返回false()
        {
            Assert.False(Catalog().TryGet("UI.Nope", "en", out _, out _));
            Assert.False(Catalog().TryGet(null, "en", out _, out _));
            Assert.False(Catalog().TryGet("", "en", out _, out _));
        }

        // ---- 缺 key 策略（§9）----

        [Fact]
        public void 缺key_发布期显示占位并计数()
        {
            var svc = new LocalizationService(Catalog(), "en", developmentMode: false);
            Assert.Equal("…", svc.Raw("UI.Nope"));
            Assert.Equal(1, svc.MissingKeyCount);            // 发布期也必须计数
        }

        // ---- 语言切换（§9 不重跑 OnShow）----

        [Fact]
        public void 切语言后_查询走新语言()
        {
            var svc = new LocalizationService(Catalog(), "zh-CN");
            Assert.Equal("主界面", svc.Raw("UI.Main.Title"));
            svc.SetLocale("en");
            Assert.Equal("Main", svc.Raw("UI.Main.Title"));
        }

        // ---- 参数与转义（§9）----

        [Fact]
        public void 填参_参数转义富文本标记()
        {
            // §9"玩家/外部文本默认禁富文本"——玩家名里的 < 不能变成标签。
            // 只替换 '<'：它是 TMP 标签的唯一入口，单独一个 '>' 不构成标签。
            var svc = new LocalizationService(Catalog(), "zh-CN");
            Assert.Equal("＜script> 个", svc.Format("UI.Main.Count", "<script>"));
        }

        [Fact]
        public void 填参_编号越界原样保留不抛()
        {
            var c = new LocalizationCatalog("zh-CN", "zh-CN");
            c.Add("UI.High", "en", "{5} items");     // 模板要求编号 5
            var svc = new LocalizationService(c, "en");

            // 只给 3 个参数 → 编号 5 越界：保留占位原文（UI 文本不值得炸流程，但要可观测）
            Assert.Equal("{5} items", svc.Format("UI.High", 1, 2, 3));
            // 给足 6 个 → 正常替换
            Assert.Equal("X items", svc.Format("UI.High", 1, 2, 3, 4, 5, "X"));
        }

        // ---- 复数（§9 显式选取）----

        [Fact]
        public void 复数_英文一与多()
        {
            var svc = new LocalizationService(Catalog(), "en");
            Assert.Equal("1 item", svc.FormatPlural("UI.Main.Count", 1, 1));
            Assert.Equal("2 items", svc.FormatPlural("UI.Main.Count", 2, 2));
        }

        [Fact]
        public void 复数_中文一律other()
        {
            var svc = new LocalizationService(Catalog(), "zh-CN");
            // zh-CN 数据只登记了 .other 形式（源语言数据只需 other）
            Assert.Equal("1 个", svc.FormatPlural("UI.Main.Count", 1, 1));
            Assert.Equal("5 个", svc.FormatPlural("UI.Main.Count", 5, 5));
        }

        [Fact]
        public void 复数_无one形式回退other()
        {
            // en 有 .one 时才用 .one；此处构造只有 other 的 key
            var c = new LocalizationCatalog("zh-CN", "zh-CN");
            c.Add("UI.B", "en", "raw");
            c.Add("UI.B.other", "en", "{0} things");
            var svc = new LocalizationService(c, "en");
            Assert.Equal("1 things", svc.FormatPlural("UI.B", 1, 1));   // 回退 .other（显式，不猜）
        }

        // ---- key 命名（§9）----

    }
}
