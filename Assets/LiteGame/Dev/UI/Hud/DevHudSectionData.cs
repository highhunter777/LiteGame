using System.Collections.Generic;
using LiteGame.Dev.Cheats;
using LiteGame.Dev.LocalTest;
using System;
using LiteGame.Dev.WeakNet.Stats;
using UnityEngine;
using UnityEditor;

namespace LiteGame.Dev.UI.Hud
{
    /// <summary>HUD 行色调（与渲染后端无关；IMGUI 回退时统一白色）。</summary>
    internal enum HudTone
    {
        Normal,
        Muted,
        Warn,
        Error,
    }

    /// <summary>一行读数：文本 + 色调 + 可选过滤标签（如日志 Tag / 模块名）。段件只产出数据，不接触具体渲染器。</summary>
    internal readonly struct HudLine
    {
        public readonly string Text;
        public readonly HudTone Tone;
        public readonly string Tag;

        public HudLine(string text, HudTone tone, string tag = null)
        {
            Text = text;
            Tone = tone;
            Tag = tag;
        }
    }

    /// <summary>段件渲染上下文（当前只有宽度；后续过滤/折叠态可扩）。</summary>
    internal readonly struct HudContext
    {
        public readonly int Width;

        public HudContext(int width) => Width = width;
    }

    /// <summary>段件的输出口：只收“行 + 色调”（tag 供 @tag 过滤）。</summary>
    internal interface IHudTextSink
    {
        void Line(string text, HudTone tone = HudTone.Normal, string tag = null);
    }

    /// <summary>DevHud 段件：只读一个面，输出若干行；可见性由宿主/段自身决定。</summary>
    internal interface IDevHudSection
    {
        string Title { get; }
        int Order { get; }
        bool Visible { get; }
        void Append(IHudTextSink sink, in HudContext ctx);
    }

    /// <summary>一轮采样的段结果（宿主复用同一批实例，避免每轮建容器）。</summary>
    internal sealed class DevHudSectionData
    {
        public readonly string Title;
        public readonly DevHudSectionFlags Flag;
        public readonly List<HudLine> Lines = new List<HudLine>(32);
        public bool Visible = true;

        public DevHudSectionData(string title, DevHudSectionFlags flag)
        {
            Title = title;
            Flag = flag;
        }
    }

    /// <summary>投影薄适配：窗口/节流/降采样逻辑在 App 层 NetHistory（可测）。</summary>
    internal sealed class DevHudNetHistory
    {
        private readonly NetHistory _inner = new NetHistory();

        public int Count => _inner.Count;

        public void Reset() => _inner.Reset();

        public void Sample(int rttMs, int lossPermille) => _inner.Sample(NowMs(), rttMs, lossPermille);

        public bool TryFormat(int width, out string rttLine, out string lossLine)
            => _inner.TryFormat(width, out rttLine, out lossLine);

        private static long NowMs()
            => (long)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
    }

    /// <summary>
    /// DevHud 的会话间记忆（宽度/字号/位置/缩放/折叠段/过滤词）。
    /// Editor 用 EditorPrefs、Player 用 PlayerPrefs；键统一前缀，避免与产品设置混。
    /// </summary>
    internal static class DevHudPrefs
    {
        private const string Prefix = "LiteGame.DevHUD.";

        public static bool Has(string key) => HasRaw(Prefix + key);

        public static int GetInt(string key, int fallback) => GetIntRaw(Prefix + key, fallback);

        public static void SetInt(string key, int value) => SetIntRaw(Prefix + key, value);

        public static float GetFloat(string key, float fallback) => GetFloatRaw(Prefix + key, fallback);

        public static void SetFloat(string key, float value) => SetFloatRaw(Prefix + key, value);

        public static string GetString(string key, string fallback) => GetStringRaw(Prefix + key, fallback);

        public static void SetString(string key, string value) => SetStringRaw(Prefix + key, value);

#if UNITY_EDITOR
        private static bool HasRaw(string key) => EditorPrefs.HasKey(key);
        private static int GetIntRaw(string key, int fallback) => EditorPrefs.GetInt(key, fallback);
        private static void SetIntRaw(string key, int value) => EditorPrefs.SetInt(key, value);
        private static float GetFloatRaw(string key, float fallback) => EditorPrefs.GetFloat(key, fallback);
        private static void SetFloatRaw(string key, float value) => EditorPrefs.SetFloat(key, value);
        private static string GetStringRaw(string key, string fallback) => EditorPrefs.GetString(key, fallback);
        private static void SetStringRaw(string key, string value) => EditorPrefs.SetString(key, value);
#else
        private static bool HasRaw(string key) => PlayerPrefs.HasKey(key);
        private static int GetIntRaw(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        private static void SetIntRaw(string key, int value) => PlayerPrefs.SetInt(key, value);
        private static float GetFloatRaw(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
        private static void SetFloatRaw(string key, float value) => PlayerPrefs.SetFloat(key, value);
        private static string GetStringRaw(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
        private static void SetStringRaw(string key, string value) => PlayerPrefs.SetString(key, value);
#endif
    }
}
