using UnityEngine;

namespace LiteGame.HotFramework.UI.Audio
{
    /// <summary>UI 交互音效语义档位（与 <see cref="UIAudioPreset"/> 单源映射）。</summary>
    public enum UISoundKind
    {
        None = 0,
        Click = 1,
        PrimaryClick = 2,
        Back = 3,
        TabSwitch = 4,
        Toggle = 5,
        Hover = 6,
        Disabled = 7,
        PageOpen = 8,
        PageClose = 9,
    }

    /// <summary>
    /// 声明式 UI 音效预设（ScriptableObject）：类似 <c>UIMotionPreset</c>，
    /// 统一管理各交互语义对应的 AudioClip 与音量倍率，供全局默认或单个 <see cref="UIButtonAudio"/> 覆写。
    /// </summary>
    [CreateAssetMenu(fileName = "UIAudioPreset", menuName = "LiteGame/UI/Audio Preset")]
    public sealed class UIAudioPreset : ScriptableObject
    {
        public const string DefaultAssetLocation = "Assets/ShareResource/Sound/UI/DefaultUIAudioPreset.asset";

        [Range(0f, 1f)] [SerializeField] private float _volume = 0.85f;
        [SerializeField] private AudioClip _click;
        [SerializeField] private AudioClip _primaryClick;
        [SerializeField] private AudioClip _back;
        [SerializeField] private AudioClip _tabSwitch;
        [SerializeField] private AudioClip _toggle;
        [SerializeField] private AudioClip _hover;
        [SerializeField] private AudioClip _disabled;
        [SerializeField] private AudioClip _pageOpen;
        [SerializeField] private AudioClip _pageClose;

        public float Volume => _volume;

        public AudioClip Resolve(UISoundKind kind)
        {
            switch (kind)
            {
                case UISoundKind.Click: return _click;
                case UISoundKind.PrimaryClick: return _primaryClick != null ? _primaryClick : _click;
                case UISoundKind.Back: return _back != null ? _back : _click;
                case UISoundKind.TabSwitch: return _tabSwitch != null ? _tabSwitch : _click;
                case UISoundKind.Toggle: return _toggle != null ? _toggle : _click;
                case UISoundKind.Hover: return _hover;
                case UISoundKind.Disabled: return _disabled;
                case UISoundKind.PageOpen: return _pageOpen;
                case UISoundKind.PageClose: return _pageClose;
                default: return null;
            }
        }
    }
}
