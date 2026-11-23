using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame;
using LiteFramework.Services.UI.Anim;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Layer;
using LiteFramework.Services.UI.Service;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using LiteFramework.Services.Localization;


namespace LiteGame.Tests.UI.PlayMode
{
    /// <summary>
    /// 行为族 PlayMode 用例（工具链设计 §6.2「行为」——执行面＝PlayMode 真实生命周期）： ① **复用视觉残留**：池化复用前 PrepareForShow 复位面（CanvasGroup alpha/。）。
    /// </summary>
    [Category(TestCategory.Contract)]
    public sealed class UIBehaviorPlayModeTests
    {
        private const int PageLogin = 11;
        private const int Dialog = 201;

        private sealed class StaticCatalog : IPageCatalog
        {
            // 测试注入 resolver 提供逻辑件（无 resolver 时回退 NullUIFormLogic，OnShow 计数就没了；
            // UIStatePlayModeTests 同款约定）
            private const string InjectedLogicPath = "Tests.CountingLogic";

            private readonly Dictionary<int, PageDefinition> _rows = new Dictionary<int, PageDefinition>();
            public void Add(int id, int layer, bool fullScreen, string location)
                => _rows[id] = new PageDefinition
                { Id = id, Layer = layer, FullScreen = fullScreen,  Location = location };
            public PageDefinition Get(int id)
            {
                if (_rows.TryGetValue(id, out var r)) return r;
                throw new KeyNotFoundException($"StaticCatalog 无行:{id}");
            }
        }

        private sealed class PlainLease : IUIPrefabLease
        {
            private readonly GameObject _p;
            public PlainLease(GameObject p) => _p = p;
            public GameObject Prefab => _p;
            public void Release() { }
        }

        /// <summary>计数逻辑（断言 OnShow 是否重跑的观测面）。</summary>
        private sealed class CountingLogic : IUIFormLogic
        {
            public int Shows;
            public void OnInit(UIForm form, IUIData data) { }
            public void OnShow(IUIData data) => Shows++;
            public void OnUpdate(float dt) { }
            public void OnPause() { }
            public void OnCover() { }
            public void OnReveal() { }
            public void OnHide() { }
        }

        /// <summary>可切语言的本地化服务（Raw/Get 同值；SetLocale 触发 OnLocaleChanged）。</summary>
        private sealed class SwitchableLocale : ILocalizationService
        {
            private readonly Dictionary<string, string> _zh;
            private readonly Dictionary<string, string> _en;

            public SwitchableLocale(Dictionary<string, string> zh, Dictionary<string, string> en)
            {
                _zh = zh;
                _en = en;
            }

            public string Locale { get; private set; } = "zh-CN";
            public event Action<string> OnLocaleChanged;
            public int MissingKeyCount => 0;

            public void SetLocale(string locale)
            {
                if (string.Equals(Locale, locale, StringComparison.Ordinal)) return;
                Locale = locale;
                OnLocaleChanged?.Invoke(locale);
            }

            public string Raw(string key) => Table().TryGetValue(key, out var v) ? v : key;
            public string Get(string key) => Raw(key);
            public string Format(string key, params object[] args) => Raw(key);
            public string FormatPlural(string key, long count, params object[] args) => Raw(key);

            private Dictionary<string, string> Table()
                => string.Equals(Locale, "en", StringComparison.Ordinal) ? _en : _zh;
        }

        private PlayModeTestScope _scope;
        private UIService _ui;
        private SwitchableLocale _locale;
        private CountingLogic _loginLogic;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _scope = new PlayModeTestScope(nameof(UIBehaviorPlayModeTests));
            if (TestContent.Content?.IsInitialized != true)
            {
                var init = TestContent.InitAsync();
                yield return Wait(init, 60f);
                Assert.AreNotEqual(UniTaskStatus.Pending, init.Status, "资源包初始化超时（60s）");
            }

            _locale = new SwitchableLocale(
                new Dictionary<string, string> { ["UI.Login.Title"] = "中文标题样例" },
                new Dictionary<string, string> { ["UI.Login.Title"] = "English Title" });

            var catalog = new StaticCatalog();
            catalog.Add(PageLogin, layer: 0, fullScreen: true, "Assets/LiteGame/Business/Account/Login/Content/Page_Login.prefab");
            catalog.Add(Dialog, layer: 3, fullScreen: false, "Assets/ShareResource/UI/Screens/Tmp_Dialog.prefab");

            _loginLogic = new CountingLogic();
            _ui = new UIService(catalog,
                logicResolver: info => info.Id == PageLogin ? _loginLogic : new CountingLogic(),
                loadPrefab: LoadLeaseAsync,
                transitionStrategy: new FadeSlideTransition(),
                localeProvider: () => _locale);

            var host = _scope.CreateGameObject("Host");
            PlayModeTicker.Attach(host, _ui.Tick);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_ui != null)
            {
                var shutdown = _ui.ShutdownAsync();
                yield return Wait(shutdown, 20f);
                _ui = null;
            }
            yield return _scope.DisposeAsync();
        }

        // ---- 模态射线穿透 ----

        [UnityTest]
        public IEnumerator 模态遮挡_顶模态打开期间底层blocksRaycasts关闭_关闭恢复()
        {
            var openBase = _ui.ShowAsync(PageLogin);
            yield return Wait(openBase, 20f);
            UIForm baseForm = openBase.GetAwaiter().GetResult();
            Assert.IsNotNull(baseForm);
            Assert.IsTrue(baseForm.CanvasGroup.blocksRaycasts, "无模态时底层页面可命中");

            _ui.RegisterModal(Dialog);
            var openDialog = _ui.ShowAsync(Dialog);
            yield return Wait(openDialog, 20f);
            UIForm dialogForm = openDialog.GetAwaiter().GetResult();
            Assert.IsNotNull(dialogForm, "模态打开须成功");
            yield return Frames(2);                       // 遮蔽重算随打开管线落地

            Assert.IsFalse(baseForm.CanvasGroup.blocksRaycasts,
                "顶层模态打开期间，视觉下方页面 blocksRaycasts=false（射线打不到底层）");
            Assert.IsTrue(dialogForm.CanvasGroup.blocksRaycasts, "顶模态自身保持可命中");

            var closeDialog = _ui.CloseAsync(Dialog);
            yield return Wait(closeDialog, 20f);
            yield return Frames(2);
            Assert.IsTrue(baseForm.CanvasGroup.blocksRaycasts, "模态关闭后底层页面命中恢复");
        }

        private static async UniTask<IUIPrefabLease> LoadLeaseAsync(string location, CancellationToken ct)
        {
            var go = await TestContent.LoadAssetAsync<GameObject>(location, ct);
            if (go == null) throw new InvalidOperationException($"真资源加载失败:{location}");
            return new PlainLease(go);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private static IEnumerator Wait(UniTask task, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < deadline)
                yield return null;
        }
    }
}
