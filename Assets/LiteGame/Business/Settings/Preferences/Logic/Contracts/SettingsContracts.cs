using System;

namespace LiteGame.Business.Settings.Preferences.Logic.Contracts
{
    /// <summary>
    /// 设置页面向页面的原语读写端口（页面只认本口，不认 ProductSettings 实现类）。
    /// 写成员即改即生效（无 Apply）；由 ProductSettings 实现。
    /// </summary>
    public interface ISettingsPagePort
    {
        // ---- 读 ----

        string Language { get; }
        int LastTab { get; }
        int FrameRateOptionCount { get; }
        int FrameRateOption(int index);
        int DisplayMode { get; }
        int ResolutionCount();
        string ResolutionLabel(int index);
        int ResolutionIndex { get; }
        float LookSensitivity { get; }
        float AdsSensitivity { get; }
        float Volume { get; }
        bool SoundEnabled { get; }
        int Quality { get; }
        int FrameRate { get; }
        int VSync { get; }
        bool InvertLookY { get; }
        int AdsMode { get; }
        int ShoulderSide { get; }

        // ---- 写/动作 ----

        void SetLanguage(string language);
        void SetLastTab(int index);
        void SetVolume(float value01);
        void SetSoundEnabled(bool on);
        void SetQuality(int tier);
        void SetDisplayMode(int mode);
        void SetResolutionIndex(int index);
        void SetFrameRate(int cap);
        void SetVSync(int value);
        void SetLookSensitivity(float multiplier);
        void SetAdsSensitivity(float multiplier);
        void SetInvertLookY(bool on);
        void SetAdsMode(int mode);
        void SetShoulderSide(int side);
        void ResetDefaults();
        void Save();
    }

    /// <summary>支持的语言码与设置下拉选项单源；未知存档值回落源语言。</summary>
    public static class LanguageOptions
    {
        public const string Default = "zh-CN";
        public const string English = "en";
        public const int Count = 2;

        public static string CodeAt(int index)
            => index == 1 ? English : Default;

        public static string LabelKeyAt(int index)
            => index == 1 ? "UI.Settings.Language.En" : "UI.Settings.Language.Zh";

        public static int IndexOf(string code)
            => string.Equals(code, English, StringComparison.Ordinal) ? 1 : 0;

        public static string Normalize(string code) => CodeAt(IndexOf(code));
    }

    /// <summary>视角偏好变更领域事件；由设置模块发布，战斗视角投影订阅刷新。</summary>
    public sealed class LookPreferencesChangedEvent
    {
        public float LookSensitivity { get; }
        public float AdsSensitivity { get; }
        public bool InvertLookY { get; }
        public bool ToggleAds { get; }
        public bool LeftShoulder { get; }

        public LookPreferencesChangedEvent(float lookSensitivity, float adsSensitivity, bool invertLookY,
            bool toggleAds = false, bool leftShoulder = false)
        {
            LookSensitivity = lookSensitivity;
            AdsSensitivity = adsSensitivity;
            InvertLookY = invertLookY;
            ToggleAds = toggleAds;
            LeftShoulder = leftShoulder;
        }
    }

    /// <summary>音频设置变更领域事件；由设置模块发布，音频生效器订阅应用。</summary>
    public sealed class AudioSettingsChangedEvent
    {
        public float MasterVolume { get; }
        public bool SoundEnabled { get; }

        public AudioSettingsChangedEvent(float masterVolume, bool soundEnabled)
        {
            MasterVolume = masterVolume;
            SoundEnabled = soundEnabled;
        }
    }

    /// <summary>语言设置变更领域事件；由设置模块发布，本地化服务订阅切换语言。</summary>
    public sealed class LanguageSettingsChangedEvent
    {
        public string Language { get; }

        public LanguageSettingsChangedEvent(string language) => Language = language ?? LanguageOptions.Default;
    }
}
