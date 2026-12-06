using System;
using System.Collections.Generic;
using LiteFramework.Core.Event;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Audio;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Presentation
{
    /// <summary>UI 表现组件上下文（由 UIForm / BattleHudBuilder 注入给子树的声明式动效与音效组件）。</summary>
    public sealed class UIPresentationContext
    {
        public IEventBus AppEvents { get; }
        public ILocalizationService Locale { get; }
        public Action<UISoundKind, UIAudioPreset> PlayAudio { get; }

        public UIPresentationContext(IEventBus appEvents,
            ILocalizationService locale, Action<UISoundKind, UIAudioPreset> playAudio)
        {
            AppEvents = appEvents;
            Locale = locale;
            PlayAudio = playAudio;
        }
    }

    public interface IUIPresentationComponent
    {
        void Attach(UIPresentationContext context);
        void OnPageShow();
        void OnPageHide();
        void ResetVisual();
        void Detach();
    }

    /// <summary>轻量 UI 表现组件宿主：扫描子树并统一驱动 Attach / Show / Hide / Reset / Dispose。</summary>
    public sealed class UIPresentationHost : IDisposable
    {
        private readonly List<IUIPresentationComponent> _components = new List<IUIPresentationComponent>(8);
        private UIPresentationContext _context;
        private bool _shown;

        public void AttachRoot(Transform root, UIPresentationContext context)
        {
            Dispose();
            _context = context;
            AttachSubtree(root);
        }

        public void AttachSubtree(Transform root)
        {
            if (root == null || _context == null) return;
            var found = root.GetComponentsInChildren<IUIPresentationComponent>(true);
            for (int i = 0; i < found.Length; i++)
            {
                IUIPresentationComponent comp = found[i];
                if (comp == null || _components.Contains(comp)) continue;
                _components.Add(comp);
                comp.Attach(_context);
                if (_shown) comp.OnPageShow();
            }
        }

        public void NotifyShow()
        {
            _shown = true;
            for (int i = 0; i < _components.Count; i++) _components[i]?.OnPageShow();
        }

        public void ResetAll()
        {
            for (int i = _components.Count - 1; i >= 0; i--) _components[i]?.ResetVisual();
        }

        public void Dispose()
        {
            _shown = false;
            for (int i = _components.Count - 1; i >= 0; i--)
            {
                _components[i]?.OnPageHide();
                _components[i]?.Detach();
            }
            _components.Clear();
            _context = null;
        }
    }
}
