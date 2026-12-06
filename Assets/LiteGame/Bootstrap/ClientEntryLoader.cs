using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Content.Loading;

namespace LiteGame.Bootstrap
{
    /// <summary>入口装载器（AOT 侧唯一反射点）：先从 YooAsset/内置槽装载 hot 程序集，再解析 IGameApp 实现。</summary>
    public static class ClientEntryLoader
    {
        /// <summary>入口类型程序集限定名；AOT 侧仅经字符串解析 hot 入口。</summary>
        public const string EntryTypeName = "LiteGame.App.Boot.GameApp, LiteGame.App";

        /// <summary>异步装载：优先从已更新的 YooAsset 包加载最新热更 DLL，再反射实例化 IGameApp。</summary>
        public static async UniTask<IGameApp> LoadAsync(IContentService content, CancellationToken ct = default)
        {
            if (!UnityEngine.Application.isEditor && !await HotUpdateLoader.TryEnsureLoadedAsync(content, ct))
            {
                throw new InvalidOperationException(
                    "hot 程序集未装载：YooAsset 代码包与 StreamingAssets/HybridCLR/hot 均缺失");
            }
            return InstantiateEntry();
        }

        /// <summary>同步装载（仅用于本地内置槽或 EditMode 验证）。</summary>
        public static IGameApp Load()
        {
            if (!UnityEngine.Application.isEditor && !HotUpdateLoader.TryEnsureLoaded())
            {
                throw new InvalidOperationException(
                    "hot 程序集未装载：StreamingAssets/HybridCLR/hot 缺失（发布包必须内置或下载 hot 包）");
            }
            return InstantiateEntry();
        }

        private static IGameApp InstantiateEntry()
        {
            Type type = Type.GetType(EntryTypeName, throwOnError: false);
            if (type == null)
                throw new InvalidOperationException($"入口类型无法解析：{EntryTypeName}（检查 LiteGame.App 是否参与构建）");
            if (!typeof(IGameApp).IsAssignableFrom(type))
                throw new InvalidOperationException($"入口类型未实现 IGameApp：{type.FullName}");
            return (IGameApp)Activator.CreateInstance(type);
        }
    }
}
