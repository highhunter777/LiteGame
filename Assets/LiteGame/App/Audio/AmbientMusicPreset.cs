using System;
using LiteGame.App.Contracts;
using UnityEngine;

namespace LiteGame.App.Audio
{
    /// <summary>单条背景音轨声明（启用开关 + 音频剪辑 + 基础音量）。</summary>
    [Serializable]
    public struct AmbientTrackSpec
    {
        public bool Enabled;
        public AudioClip Clip;
        [Range(0f, 1f)] public float Volume;
    }

    /// <summary>按地图 ID 覆写的局内环境音条目。</summary>
    [Serializable]
    public struct MapAmbienceOverride
    {
        public int MapId;
        public AmbientTrackSpec Track;
    }

    /// <summary>
    /// 声明式大厅 BGM 与局内环境音预设（ScriptableObject）：
    /// 策划/音频可在 Inspector 中直接配置大厅 BGM、局内默认环境音、按地图覆写轨及淡入淡出时长；
    /// PlayMode 下修改任意字段会通过 <see cref="Changed"/> 实时通知 <see cref="AmbientMusicService"/> 热生效（改音量不中断、换轨自动交叉淡切）。
    /// </summary>
    [CreateAssetMenu(fileName = "AmbientMusicPreset", menuName = "LiteGame/Audio/Ambient Music Preset")]
    public sealed class AmbientMusicPreset : ScriptableObject
    {
        public const string DefaultAssetLocation = AssetKeys.Audio.AmbientMusicPreset;

        [Header("Crossfade")]
        [SerializeField, Min(0f)] private float _fadeInSeconds = 1.2f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = 0.8f;

        [Header("Lobby BGM")]
        [SerializeField] private AmbientTrackSpec _lobbyBgm = new AmbientTrackSpec { Enabled = true, Volume = 0.22f };

        [Header("Battle Ambience")]
        [SerializeField] private AmbientTrackSpec _defaultBattleAmbience = new AmbientTrackSpec { Enabled = true, Volume = 0.16f };
        [SerializeField] private MapAmbienceOverride[] _battleAmbienceByMap = Array.Empty<MapAmbienceOverride>();

        public event Action Changed;

        public float FadeInSeconds => _fadeInSeconds;
        public float FadeOutSeconds => _fadeOutSeconds;
        public AmbientTrackSpec LobbyBgm => _lobbyBgm;
        public AmbientTrackSpec DefaultBattleAmbience => _defaultBattleAmbience;
        public MapAmbienceOverride[] BattleAmbienceByMap => _battleAmbienceByMap;

        public AmbientTrackSpec ResolveLobbyTrack() => _lobbyBgm;

        public AmbientTrackSpec ResolveBattleTrack(int mapId)
        {
            if (_battleAmbienceByMap != null)
            {
                for (int i = 0; i < _battleAmbienceByMap.Length; i++)
                {
                    if (_battleAmbienceByMap[i].MapId == mapId)
                        return _battleAmbienceByMap[i].Track;
                }
            }
            return _defaultBattleAmbience;
        }

        /// <summary>供运行时代码修改后主动触发热同步。</summary>
        public void NotifyChanged() => Changed?.Invoke();

        private void OnValidate() => Changed?.Invoke();
    }
}
