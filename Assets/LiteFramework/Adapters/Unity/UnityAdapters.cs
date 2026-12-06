using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using LiteFramework.Services.IO;
using LiteFramework.Core.Logging;

namespace LiteFramework.Adapters.Unity
{
    /// <summary>
    /// Unity PlayerLoop 异步原语唯一封装入口。
    /// 业务层不直接调用 UniTask.Delay/NextFrame；所有表现任务必须把取消令牌传入。
    /// </summary>
    public static class UnityAsync
    {
        /// <summary>等待下一帧；取消立即生效。</summary>
        public static UniTask NextFrameAsync(CancellationToken ct = default)
            => UniTask.NextFrame(ct, cancelImmediately: true);
    }

    /// <summary>IPathProvider 的 Unity 实现。**纯实现类,不是 MonoBehaviour**——由 GameEntry.Awake
    /// `new` 出来注入 FileSystem.Init。persistentDataPath 只能在主线程读,此处属性直读即可。</summary>
    public sealed class UnityPathProvider : IPathProvider
    {
        public string RootPath => Application.persistentDataPath;
    }

    /// <summary>ILogHelper 的 Unity 实现。**纯实现类,不是 MonoBehaviour**——由 GameEntry.Awake
    /// `new` 出来注入 Log.SetHelper(Unity 组件不进 DI,桥接实现同样不是组件)。</summary>
    public sealed class UnityLogHelper : ILogHelper
    {
        public void Log(LogLevel level, string message)
        {
            switch (level)
            {
                case LogLevel.Info: Debug.Log(message); break;
                case LogLevel.Warning: Debug.LogWarning(message); break;
                case LogLevel.Error: Debug.LogError(message); break;
                case LogLevel.Fatal: Debug.LogError($"[FATAL] {message}"); break;
            }
        }
    }

    /// <summary>Unity 对象销毁的唯一口径：Play 延迟销毁（不打断当帧），编辑态立即销毁（EditMode 无延迟销毁帧）。</summary>
    public static class UnityObjects
    {
        /// <summary>销毁对象；null（含 Unity fake-null）与已销毁对象为无操作。</summary>
        public static void Destroy(UnityEngine.Object target)
        {
            if (target == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) { UnityEngine.Object.DestroyImmediate(target); return; }
#endif
            UnityEngine.Object.Destroy(target);
        }
    }
}
