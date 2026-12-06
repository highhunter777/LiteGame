using System;
using System.Threading;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts.Loadout;
using LiteGame.HotFramework.UI.Anim;
using TMPro;
using UnityEngine;

namespace LiteGame.Business.Lobby.Loadout.Presentation
{
    /// <summary>
    /// 3D 角色舞台表现组件（纯表现，零业务逻辑）：
    /// 托管大厅/背包 3D 角色 Animator 互动、气泡倒计时（走 UIAnimationClock）与实时 3D 持枪视图。
    /// </summary>
    public sealed class LobbyCharacterStageComponent : IDisposable
    {
        private const float BubbleSeconds = 3f;
        private static readonly string[] BubbleKeys = { "UI.Lobby.Bubble1", "UI.Lobby.Bubble2", "UI.Lobby.Bubble3" };
        private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        private static readonly int GreetState = Animator.StringToHash("Base Layer.Greet");
        private static readonly int GreetTrigger = Animator.StringToHash("Greet");

        private readonly Animator _animator;
        private readonly RectTransform _bubbleContainer;
        private readonly TMP_Text _bubbleText;
        private readonly Action<TMP_Text, string> _setTextKey;
        private readonly LobbyWeaponPresenter _weaponPresenter;

        private bool _hasAnimation;
        private bool _warnedAnimation;
        private bool _greetQueued;
        private float _bubbleRemaining;
        private int _lineIndex;
        private bool _disposed;

        public LobbyCharacterStageComponent(
            Animator animator,
            RectTransform bubbleContainer = null,
            TMP_Text bubbleText = null,
            Action<TMP_Text, string> setTextKey = null)
        {
            _animator = animator;
            _bubbleContainer = bubbleContainer;
            _bubbleText = bubbleText;
            _setTextKey = setTextKey;

            if (_animator != null)
                _weaponPresenter = new LobbyWeaponPresenter(_animator.transform, _animator);

            _hasAnimation = HasCharacterAnimation();
            if (!_hasAnimation && _animator != null && _bubbleContainer != null && !_warnedAnimation)
            {
                _warnedAnimation = true;
                Log.Warning("大厅看板娘缺少有效的待机或点头动画，保留气泡互动。", LogTag.Anim);
            }

            ResetInteraction();
        }

        public void ShowWeapon(int weaponDefId, IWeaponCatalogService catalog, CancellationToken token)
        {
            if (_disposed) return;
            _weaponPresenter?.ShowWeapon(weaponDefId, catalog, token);
        }

        public void Greet()
        {
            if (_disposed || _greetQueued) return;
            if (_hasAnimation && _animator != null && _animator.isActiveAndEnabled)
            {
                if (!IsIdle()) return;
                _greetQueued = true;
                _animator.SetTrigger(GreetTrigger);
            }

            if (_bubbleContainer == null || _bubbleText == null) return;
            _bubbleRemaining = BubbleSeconds;
            _setTextKey?.Invoke(_bubbleText, BubbleKeys[_lineIndex]);
            _lineIndex = (_lineIndex + 1) % BubbleKeys.Length;
            _bubbleContainer.gameObject.SetActive(true);
        }

        public void Reset() => ResetInteraction();

        public void Tick()
        {
            if (_disposed) return;
            if (_bubbleRemaining > 0f)
            {
                _bubbleRemaining -= UIAnimationClock.Delta;
                if (_bubbleRemaining <= 0f && _bubbleContainer != null)
                    _bubbleContainer.gameObject.SetActive(false);
            }
            if (_greetQueued && !IsIdle())
                _greetQueued = false;
            _weaponPresenter?.SetLeftIkWeight(IsIdle() ? 1f : 0f);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _weaponPresenter?.Dispose();
            ResetInteraction();
        }

        private void ResetInteraction()
        {
            _lineIndex = 0;
            _bubbleRemaining = 0f;
            _greetQueued = false;
            if (_bubbleContainer != null)
                _bubbleContainer.gameObject.SetActive(false);
            if (!_hasAnimation || _animator == null || !_animator.isActiveAndEnabled) return;
            _animator.ResetTrigger(GreetTrigger);
            _animator.Play(IdleState, 0, 0f);
        }

        private bool IsIdle() => _animator == null || !_animator.isActiveAndEnabled ||
            (!_animator.IsInTransition(0) &&
             _animator.GetCurrentAnimatorStateInfo(0).fullPathHash == IdleState);

        private bool HasCharacterAnimation()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null ||
                _animator.avatar == null || !_animator.avatar.isValid ||
                !_animator.avatar.isHuman || !_animator.HasState(0, IdleState) ||
                !_animator.HasState(0, GreetState)) return false;
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
                if (parameter.nameHash == GreetTrigger && parameter.type == AnimatorControllerParameterType.Trigger)
                    return true;
            return false;
        }
    }
}
