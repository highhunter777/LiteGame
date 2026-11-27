using System;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik
{
    /// <summary>换弹期间需要松开并交还给换弹动画的手（按枪械动作特征数据驱动）。</summary>
    public enum ReloadFreeHand
    {
        /// <summary>左手扶枪、右手拉枪栓/换弹（当前步枪默认）。</summary>
        Right = 0,

        /// <summary>右手端枪、左手拔插弹匣。</summary>
        Left = 1,

        /// <summary>换弹期间双手全交还给换弹动画。</summary>
        Both = 2,
    }

    /// <summary>
    /// 上层武器手部 IK 驱动：只消费底层 <see cref="HumanoidIkRig"/>，不直接碰 Animation Rigging 组件。
    /// 支持多枪械通过 <c>Grip_LeftHand</c> / <c>Grip_RightHand</c> 与 <see cref="ReloadFreeHand"/> 复用持枪与移动动画。
    /// </summary>
    public sealed class WeaponHandIkDriver
    {
        public const string LeftHandAnchorName = "Grip_LeftHand";
        public const string LeftHandIdleAnchorName = "Grip_LeftHand_Idle";
        public const string LeftHandRunAnchorName = "Grip_LeftHand_Run";
        public const string LeftElbowHintName = "Grip_LeftElbowHint";
        public const string RightHandAnchorName = "Grip_RightHand";
        public const string RightElbowHintName = "Grip_RightElbowHint";
        public const string ReloadActionAnchorName = "Grip_ReloadAction";

        private readonly HumanoidIkRig _rig;
        private Transform _leftHandAnchor;
        private Transform _leftElbowHint;
        private Transform _rightHandAnchor;
        private Transform _rightElbowHint;
        private ReloadFreeHand _reloadFreeHand = ReloadFreeHand.Right;

        public ReloadFreeHand FreeHandOnReload => _reloadFreeHand;

        /// <summary>换弹期右手是否仍保持端枪（仅 <see cref="ReloadFreeHand.Left"/> 为 true；右手拉枪栓时为 false）。</summary>
        public bool RightHandHoldsWeaponDuringReload => _reloadFreeHand == ReloadFreeHand.Left;

        public WeaponHandIkDriver(HumanoidIkRig rig, Transform initialWeaponRoot = null,
            ReloadFreeHand reloadFreeHand = ReloadFreeHand.Right)
        {
            _rig = rig ?? throw new ArgumentNullException(nameof(rig));
            _reloadFreeHand = reloadFreeHand;
            if (initialWeaponRoot != null)
                BindWeaponRoot(initialWeaponRoot, reloadFreeHand);
        }

        /// <summary>切枪时绑定新武器节点，自动查找左右手握持锚点并更新换弹松手策略。</summary>
        public void BindWeaponRoot(Transform weaponRoot, ReloadFreeHand reloadFreeHand = ReloadFreeHand.Right)
        {
            _reloadFreeHand = reloadFreeHand;
            if (weaponRoot == null)
            {
                SetAnchors(null, null, null, null);
                return;
            }

            SetAnchors(
                FindDeep(weaponRoot, LeftHandAnchorName),
                FindDeep(weaponRoot, LeftElbowHintName),
                FindDeep(weaponRoot, RightHandAnchorName),
                FindDeep(weaponRoot, RightElbowHintName));
        }

        public void SetAnchors(Transform leftHand, Transform leftElbowHint, Transform rightHand, Transform rightElbowHint)
        {
            _leftHandAnchor = leftHand;
            _leftElbowHint = leftElbowHint;
            _rightHandAnchor = rightHand;
            _rightElbowHint = rightElbowHint;
            if (_leftHandAnchor == null) _rig.ClearTarget(IkLimb.LeftHand);
            if (_rightHandAnchor == null) _rig.ClearTarget(IkLimb.RightHand);
        }

        /// <summary>根据存活与换弹状态同步双手目标位姿与期望权重（由 <see cref="HumanoidIkRig.Tick"/> 平滑落地）。</summary>
        public void Update(bool alive, bool reloading)
        {
            if (!_rig.IsValid) return;

            bool leftActive = alive && (!reloading || _reloadFreeHand == ReloadFreeHand.Right);
            bool rightActive = alive && (!reloading || _reloadFreeHand == ReloadFreeHand.Left);

            SyncHand(IkLimb.LeftHand, _leftHandAnchor, _leftElbowHint, leftActive);
            SyncHand(IkLimb.RightHand, _rightHandAnchor, _rightElbowHint, rightActive);
        }

        private void SyncHand(IkLimb limb, Transform anchor, Transform hint, bool active)
        {
            if (anchor == null)
            {
                _rig.ClearTarget(limb);
                return;
            }

            Vector3? hintPos = hint != null ? (Vector3?)hint.position : null;
            _rig.SetTarget(limb, anchor.position, anchor.rotation, hintPos);
            _rig.SetTargetWeight(limb, active ? 1f : 0f);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
