#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using UnityEngine;

namespace LiteGame.Battle.Dev.Session
{
    [CreateAssetMenu(menuName = "LiteGame/Dev/Local Cheat Config")]
    public sealed class DevLocalCheatConfig : ScriptableObject
    {
        public bool NoDeath;
        public bool InfiniteAmmo;
    }
}
#endif
