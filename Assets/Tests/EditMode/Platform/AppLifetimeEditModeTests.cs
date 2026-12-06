using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Diagnostics;
using LiteGame.Bootstrap;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;

namespace LiteGame.Tests.EditMode
{
    /// <summary>GameEntry 退出生命周期用例（守有界退出 3000ms、wantsToQuit 先拦后放、ForceDispose 兜底）。</summary>
    public sealed class AppLifetimeEditModeTests : UnityTestBase
    {
        private GameObject _go;
        private GameEntry _entry;

        [SetUp]
        protected void SetUp()
        {
            GameEntry.ResetForEditorReload();
            _go = new GameObject("GameEntryQuitTest");
            _entry = _go.AddComponent<GameEntry>();
        }

        [TearDown]
        protected void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
            GameEntry.ResetForEditorReload();
        }

        [Test]
        public void 不可逆退出_同步强制释放应用且幂等()
        {
            var fakeApp = new FakeGameApp();
            typeof(GameEntry).GetField("_app", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_entry, fakeApp);

            _entry.OnApplicationQuit();
            _entry.OnApplicationQuit();

            Assert.AreEqual(0, fakeApp.ShutdownCount, "不可逆退出不得启动异步关闭");
            Assert.AreEqual(1, fakeApp.ForceDisposeCount, "强制释放应恰执行一次");
        }

        [Test]
        public void WantsToQuit_编辑器放行_非编辑器先拦后放的形状受源码契约保护()
        {
            Assert.AreEqual(3000, GameEntry.GracefulShutdownMaxMs);

            MethodInfo gate = typeof(GameEntry).GetMethod("OnWantsToQuit", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(gate);
            Assert.AreEqual(typeof(bool), gate.ReturnType);
            Assert.IsTrue((bool)gate.Invoke(_entry, null), "编辑器态应直接放行");

            string source = File.ReadAllText(GameEntrySourcePath());
            StringAssert.Contains("Application.wantsToQuit += OnWantsToQuit", source);
            StringAssert.Contains("return false;", source);
            StringAssert.Contains("_quitApproved = true;", source);
            StringAssert.Contains("Application.Quit();", source);
            StringAssert.Contains("_app?.ForceDispose()", source);
        }

        private static string GameEntrySourcePath()
        {
            string root = Directory.GetCurrentDirectory();
            while (!Directory.Exists(Path.Combine(root, "Assets", "LiteGame")))
                root = Directory.GetParent(root).FullName;
            return Path.Combine(root, "Assets", "LiteGame", "Bootstrap", "GameEntry.cs");
        }

        private sealed class FakeGameApp : IGameApp
        {
            public int ShutdownCount;
            public int ForceDisposeCount;
            public bool IsRunning => ForceDisposeCount == 0 && ShutdownCount == 0;
            public IReadOnlyList<IModuleStats> Stats => Array.Empty<IModuleStats>();
            public IReadOnlyList<string> BootSteps => Array.Empty<string>();
            public UniTask StartAsync(GameObject hostObject, LiteFramework.Services.Content.Loading.IContentService preinitializedContent, IProgress<float> progress, CancellationToken ct) => UniTask.CompletedTask;
            public void Tick(float realDelta) { }
            public UniTask ShutdownAsync(CancellationToken ct) { ShutdownCount++; return UniTask.CompletedTask; }
            public void ForceDispose() => ForceDisposeCount++;
        }
    }
}
