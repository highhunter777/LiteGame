using System;
using LiteGame.App.Contracts;
using UnityEngine;

namespace LiteGame.Battle.Combat.Weapons.Presentation
{
    /// <summary>单个换弹音效节拍点（按换弹归一化进度 0..1 触发）。</summary>
    [Serializable]
    public struct ReloadAudioCue
    {
        [Range(0f, 1f)] public float NormalizedTime;
        public AudioClip Clip;
        [Range(0f, 1.5f)] public float VolumeScale;
    }

    /// <summary>单类武器原型的分段换弹音效组。</summary>
    [Serializable]
    public struct ArchetypeReloadAudio
    {
        public string Archetype;
        public ReloadAudioCue[] Cues;
    }

    /// <summary>
    /// 声明式武器换弹音效预设（ScriptableObject）：
    /// 策划/音频在 Inspector 中维护各武器原型的换弹分段时机点与 AudioClip，
    /// <c>BattleAudioDriver</c> 只作为通用进度播放器，新增武器原型或调整节拍无需改代码。
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponReloadAudioPreset", menuName = "LiteGame/Battle/Weapon Reload Audio Preset")]
    public sealed class WeaponReloadAudioPreset : ScriptableObject
    {
        public const string DefaultAssetLocation = AssetKeys.Audio.WeaponReloadPreset;

        [SerializeField] private ReloadAudioCue[] _defaultCues = Array.Empty<ReloadAudioCue>();
        [SerializeField] private ArchetypeReloadAudio[] _byArchetype = Array.Empty<ArchetypeReloadAudio>();

        public ReloadAudioCue[] ResolveCues(string archetype)
        {
            if (!string.IsNullOrEmpty(archetype) && _byArchetype != null)
            {
                for (int i = 0; i < _byArchetype.Length; i++)
                {
                    if (string.Equals(_byArchetype[i].Archetype, archetype, StringComparison.OrdinalIgnoreCase)
                        && _byArchetype[i].Cues != null && _byArchetype[i].Cues.Length > 0)
                        return _byArchetype[i].Cues;
                }
            }
            return _defaultCues ?? Array.Empty<ReloadAudioCue>();
        }
    }
}
