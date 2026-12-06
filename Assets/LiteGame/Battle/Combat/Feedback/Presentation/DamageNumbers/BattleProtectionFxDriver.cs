using System;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteSim.Pipeline;
using UnityEngine;

namespace LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers
{
    /// <summary>
    /// 出生无敌保护特效表现组件：以贴身 <see cref="BodyGlow"/> 流光层严格跟随角色骨骼变形。
    /// </summary>
    public sealed class BattleProtectionFxDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.WorldFx;
        public int Order => 0;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        void IPresentationComponent.Tick(float deltaSeconds) => Tick();
        private readonly Func<int, bool> _isProtected;
        private readonly Func<int, GameObject> _viewOf;
        private readonly Material _glowMaterial;
        private readonly GameObject[] _views = new GameObject[SimConstants.MaxEntities];
        private readonly BodyGlow[] _glows = new BodyGlow[SimConstants.MaxEntities];

        private bool _disposed;

        /// <param name="isProtected">槽位 → 是否保护期（本地预测态/远端权威快照由调用方注入）。</param>
        /// <param name="viewOf">槽位 → 角色视图（返回 null = 无视图，本帧熄灭）。</param>
        /// <param name="glowMaterial">贴身发光材质（<c>fx_bodyglow.mat</c>；null = 缺件降级）。</param>
        public BattleProtectionFxDriver(Func<int, bool> isProtected,
            Func<int, GameObject> viewOf, Material glowMaterial)
        {
            _isProtected = isProtected ?? throw new ArgumentNullException(nameof(isProtected));
            _viewOf = viewOf ?? throw new ArgumentNullException(nameof(viewOf));
            _glowMaterial = glowMaterial;
        }

        /// <summary>当前点亮的流光角色数（诊断/测试面）。</summary>
        public int ActiveGlowCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _glows.Length; i++)
                    if (_glows[i] != null && _glows[i].IsLit) count++;
                return count;
            }
        }

        /// <summary>槽位当前是否点亮流光（诊断/测试面）。</summary>
        public bool IsGlowActive(int slot)
            => slot >= 0 && slot < _glows.Length && _glows[slot] != null && _glows[slot].IsLit;

        /// <summary>每渲染帧（视图消费者——同面板/排行榜/死亡 HUD 同拍）。</summary>
        public void Tick()
        {
            if (_disposed || _glowMaterial == null) return;

            for (int slot = 0; slot < _glows.Length; slot++)
            {
                bool on = _isProtected(slot);
                BodyGlow glow = _glows[slot];
                if (!on)
                {
                    if (glow != null && glow.IsLit) glow.SetLit(false);
                    continue;
                }

                GameObject view = _viewOf(slot);
                if (view == null)
                {
                    if (glow != null && glow.IsLit) glow.SetLit(false);
                    _views[slot] = null;
                    _glows[slot] = null;
                    continue;
                }

                if (_views[slot] != view || glow == null)
                {
                    if (glow != null && glow.IsLit) glow.SetLit(false);
                    glow = view.GetComponent<BodyGlow>();
                    if (glow == null) glow = view.AddComponent<BodyGlow>();
                    glow.SetMaterial(_glowMaterial);
                    _views[slot] = view;
                    _glows[slot] = glow;
                }

                if (!glow.IsLit) glow.SetLit(true);
            }
        }

        /// <summary>离场收尾：熄灭全部已点亮的贴身流光层（幂等）。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _glows.Length; i++)
            {
                if (_glows[i] != null && _glows[i].IsLit) _glows[i].SetLit(false);
                _glows[i] = null;
                _views[i] = null;
            }
        }
    }
}
