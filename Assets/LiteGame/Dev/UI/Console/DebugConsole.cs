#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using System.Text;
using LiteFramework.Core.Logging;
using LiteGame.Bootstrap;
using LiteGame.Dev.Assembly;
using LiteGame.Dev.Console;
using LiteGame.Dev.Input;
using LiteGame.Dev.Kernel;
using LiteGame.Dev.UI.Hud;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiteGame.Dev.UI.Console
{
    /// <summary>
    /// 运行期操控投影（F3 文本控制台宿主）：管理热键、文本输入权、UI Toolkit 面板与输入拦截租约；命令路由与格式化交由 <see cref="DebugConsoleDispatcher"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DebugConsole : MonoBehaviour
    {
        private const int MaxLines = 200;
        private const string InputBlockerName = "debug.console";

        private readonly List<string> _lines = new List<string>(64);
        private readonly StringBuilder _input = new StringBuilder(64);
        private DebugConsoleDispatcher _dispatcher;

        private DebugKernel _kernel;
        private IDisposable _inputLease;
        private DebugConsoleUIToolkitHost _ui;
        private bool _open;
        private bool _textOwned;
        private bool _scrollToBottom;
        private bool _blockerAttempted;
        private bool _dirty = true;
        private bool _uiFailed;
        private int _screenW;
        private int _screenH;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindAnyObjectByType<DebugConsole>() != null) return;
            var go = new GameObject("[DebugConsole]");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<DebugConsole>();
        }

        private void Awake()
        {
            _dispatcher = new DebugConsoleDispatcher(
                Append,
                ClearLines,
                () => Object.FindAnyObjectByType<DevHud>(),
                () => Object.FindAnyObjectByType<GameEntry>()?.AssemblyReport);
            Log.Info("开发控制台已装配（F3 开关）", LogTag.UI);
        }

        private void Update()
        {
            BindKernel();
            if (DevHotkey.Pressed(DevKey.F3))
            {
                if (_open) Close();
                else Open();
                return;
            }

            if (!_open) return;

            EnsureUI();

            if (!_textOwned)
            {
                _textOwned = DevHotkey.SetTextInputActive(this, true);
                if (_textOwned)
                {
                    Append("输入已接管（Esc/F3 关闭）");
                    _dirty = true;
                }
                else if (Time.frameCount % 60 == 0) Append("输入被 HUD 过滤占用：先按 F9 退出过滤");
            }

            if (_textOwned)
            {
                string typed = DevHotkey.TakeTypedText(this);
                if (typed.Length > 0)
                {
                    _input.Append(typed);
                    _dirty = true;
                }

                if (DevHotkey.Pressed(DevKey.Backspace) && _input.Length > 0)
                {
                    _input.Length--;
                    _dirty = true;
                }
                if (DevHotkey.Pressed(DevKey.Enter))
                {
                    string line = _input.ToString();
                    _input.Clear();
                    _dispatcher.Execute(_kernel, line);
                    _dirty = true;
                }
                else if (DevHotkey.Pressed(DevKey.Escape))
                {
                    Close();
                }
            }

            if (Screen.width != _screenW || Screen.height != _screenH)
            {
                _screenW = Screen.width;
                _screenH = Screen.height;
                _dirty = true;
            }
            RenderIfDirty();
        }

        private void Open()
        {
            _open = true;
            _input.Clear();
            _blockerAttempted = false;
            BindKernel();
            EnsureInputBlocker();
            EnsureUI();
            _ui?.SetVisible(true);
            _textOwned = DevHotkey.SetTextInputActive(this, true);
            if (!_textOwned) Append("输入被 HUD 过滤占用：先按 F9 退出过滤");
            _scrollToBottom = true;
            _dirty = true;
            RenderIfDirty();
        }

        private void Close()
        {
            _open = false;
            _input.Clear();
            DevHotkey.SetTextInputActive(this, false);
            _textOwned = false;
            _inputLease?.Dispose();
            _inputLease = null;
            _blockerAttempted = false;
            _ui?.SetVisible(false);
        }

        private void EnsureInputBlocker()
        {
            if (!_open || _kernel == null || _inputLease != null || _blockerAttempted) return;
            _blockerAttempted = true;
            try { _inputLease = _kernel.BlockInput(InputBlockerName, "开发控制台输入"); }
            catch (Exception ex) { Append("[!] 输入拦截注册失败：" + ex.Message); }
        }

        private void OnDestroy()
        {
            DevHotkey.SetTextInputActive(this, false);
            _textOwned = false;
            _inputLease?.Dispose();
            _inputLease = null;
            _ui?.Dispose();
            _ui = null;
        }

        private void EnsureUI()
        {
            if (_ui != null || _uiFailed) return;
            try
            {
                _ui = new DebugConsoleUIToolkitHost(transform);
                _ui.SetVisible(_open);
                _dirty = true;
            }
            catch (Exception ex)
            {
                _uiFailed = true;
                Append("[!] UI Toolkit 渲染初始化失败：" + ex.Message);
                Log.Error("开发控制台 UI Toolkit 初始化失败：" + ex.Message, LogTag.UI);
            }
        }

        private void RenderIfDirty()
        {
            if (!_open || !_dirty || _ui == null) return;
            _dirty = false;
            string hint = _textOwned
                ? "F3/Esc 关闭 · Enter 执行 · help 查看命令"
                : "输入被 HUD 过滤占用：先按 F9 退出过滤";
            _ui.Render(_lines, _input.ToString(), hint, _textOwned, _scrollToBottom);
            _scrollToBottom = false;
        }

        private void BindKernel()
        {
            DebugKernel kernel = DevRuntime.Kernel;
            if (ReferenceEquals(_kernel, kernel)) return;
            _inputLease?.Dispose();
            _inputLease = null;
            _blockerAttempted = false;
            _kernel = kernel;
            EnsureInputBlocker();
            if (_open && _kernel != null) Append("调试内核已连接。输入 help 查看命令。");
        }

        private void Append(string line)
        {
            _lines.Add(line);
            if (_lines.Count > MaxLines) _lines.RemoveAt(0);
            _scrollToBottom = true;
            _dirty = true;
        }

        private void ClearLines()
        {
            _lines.Clear();
            _dirty = true;
        }
    }
}
#endif
