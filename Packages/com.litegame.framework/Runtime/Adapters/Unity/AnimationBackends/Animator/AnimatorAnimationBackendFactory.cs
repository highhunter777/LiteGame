using LiteFramework.Adapters.Unity.AnimationBackends.Animator;
using LiteFramework.Services.Animation.Backend;
using LiteFramework.Services.Animation.Definition;
using UnityEngine;

namespace LiteFramework.Adapters.Unity.AnimationBackends.Animator
{
    /// <summary>Animator/PlayableGraph 后端的构造实现：默认混合时长与 Profile 的 Mask 排除面在此收口。</summary>
    public sealed class AnimatorAnimationBackendFactory : IAnimationBackendFactory
    {
        public IAnimationPlaybackBackend Create(UnityEngine.Animator animator, AnimationProfile profile)
            => new AnimatorAnimationBackend(animator,
                AnimatorAnimationBackend.DefaultBlendSeconds, profile?.OverlayMaskExclusions);
    }
}
