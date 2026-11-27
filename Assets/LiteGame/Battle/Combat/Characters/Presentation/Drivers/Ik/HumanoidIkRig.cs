using System;
using LiteFramework.Adapters.Unity;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik
{
    /// <summary>通用人形四肢 IK 通道（枚举序即固定求解顺序：先双脚，再双手）。</summary>
    public enum IkLimb
    {
        LeftFoot = 0,
        RightFoot = 1,
        LeftHand = 2,
        RightHand = 3,
    }

    /// <summary>
    /// 底层人形 IK 底座（薄封装 Unity 官方 Animation Rigging <see cref="RigBuilder"/> + <see cref="TwoBoneIKConstraint"/>）：
    /// 单角色只建一次 Rig、只执行一次 <c>RigBuilder.Build()</c>，供手部 IK、未来脚部 IK 等上层驱动统一复用。
    /// </summary>
    public sealed class HumanoidIkRig : IDisposable
    {
        public const float DefaultBlendSeconds = 0.12f;
        private const int LimbCount = 4;

        private struct LimbChannel
        {
            public TwoBoneIKConstraint Constraint;
            public Transform TargetProxy;
            public Transform HintProxy;
            public float TargetWeight;
            public float CurrentWeight;
            public bool HasValidTarget;
        }

        private readonly RigBuilder _rigBuilder;
        private readonly Rig _rig;
        private readonly GameObject _rigObject;
        private readonly bool _ownsRigObject;
        private readonly LimbChannel[] _channels = new LimbChannel[LimbCount];
        private bool _disposed;

        /// <summary>底座是否成功初始化（非 Humanoid / 缺 Avatar 时显性降级为 false）。</summary>
        public bool IsValid => _rig != null;

        public HumanoidIkRig(Animator animator)
        {
            if (animator == null || animator.avatar == null || !animator.isHuman) return;

            _rigBuilder = animator.GetComponent<RigBuilder>();
            if (_rigBuilder == null) _rigBuilder = animator.gameObject.AddComponent<RigBuilder>();

            Transform existing = animator.transform.Find("Rig_HumanoidIK");
            if (existing != null && existing.TryGetComponent<Rig>(out var foundRig))
            {
                _rigObject = existing.gameObject;
                _rig = foundRig;
                _ownsRigObject = false;
            }
            else
            {
                _rigObject = new GameObject("Rig_HumanoidIK");
                _rigObject.transform.SetParent(animator.transform, false);
                _rig = _rigObject.AddComponent<Rig>();
                _ownsRigObject = true;
            }

            _rig.weight = 0f;

            // 严格按枚举顺序建约束：先双脚（LeftFoot/RightFoot），再双手（LeftHand/RightHand）。
            TryCreateChannel(animator, IkLimb.LeftFoot,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            TryCreateChannel(animator, IkLimb.RightFoot,
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            TryCreateChannel(animator, IkLimb.LeftHand,
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            TryCreateChannel(animator, IkLimb.RightHand,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);

            bool registered = false;
            for (int i = 0; i < _rigBuilder.layers.Count; i++)
            {
                if (_rigBuilder.layers[i].rig == _rig)
                {
                    registered = true;
                    break;
                }
            }
            if (!registered) _rigBuilder.layers.Add(new RigLayer(_rig, active: true));
            _rigBuilder.Build();
        }

        public bool HasLimb(IkLimb limb) => _channels[(int)limb].Constraint != null;

        public float GetWeight(IkLimb limb) => _channels[(int)limb].CurrentWeight;

        /// <summary>写入某肢体的目标世界位姿与可选肘/膝 Hint 世界位姿。</summary>
        public void SetTarget(IkLimb limb, Vector3 position, Quaternion rotation, Vector3? hintPosition = null)
        {
            if (_disposed) return;
            ref LimbChannel ch = ref _channels[(int)limb];
            if (ch.Constraint == null) return;

            ch.TargetProxy.SetPositionAndRotation(position, rotation);
            bool useHint = hintPosition.HasValue;
            if (useHint) ch.HintProxy.position = hintPosition.Value;

            TwoBoneIKConstraintData data = ch.Constraint.data;
            float wantHintWeight = useHint ? 1f : 0f;
            if (Mathf.Abs(data.hintWeight - wantHintWeight) > 0.001f)
            {
                data.hintWeight = wantHintWeight;
                ch.Constraint.data = data;
            }

            ch.HasValidTarget = true;
        }

        /// <summary>清除某肢体的目标（权重将平滑回落至 0）。</summary>
        public void ClearTarget(IkLimb limb)
        {
            if (_disposed) return;
            ref LimbChannel ch = ref _channels[(int)limb];
            ch.HasValidTarget = false;
            ch.TargetWeight = 0f;
        }

        /// <summary>设置某肢体的期望权重（0..1），由 <see cref="Tick"/> 平滑推进。</summary>
        public void SetTargetWeight(IkLimb limb, float weight)
        {
            if (_disposed) return;
            ref LimbChannel ch = ref _channels[(int)limb];
            if (ch.Constraint == null) return;
            ch.TargetWeight = Mathf.Clamp01(weight);
        }

        /// <summary>每渲染帧按平滑时长推进四肢权重并驱动顶层 Rig 开关。</summary>
        public void Tick(float deltaTime, float blendSeconds = DefaultBlendSeconds)
        {
            if (_disposed || !IsValid) return;

            float step = deltaTime > 0f && blendSeconds > 0f ? deltaTime / blendSeconds : 1f;
            float maxWeight = 0f;

            for (int i = 0; i < LimbCount; i++)
            {
                ref LimbChannel ch = ref _channels[i];
                if (ch.Constraint == null) continue;

                float desired = ch.HasValidTarget ? ch.TargetWeight : 0f;
                ch.CurrentWeight = Mathf.MoveTowards(ch.CurrentWeight, desired, step);
                ch.Constraint.weight = ch.CurrentWeight;
                if (ch.CurrentWeight > maxWeight) maxWeight = ch.CurrentWeight;
            }

            _rig.weight = maxWeight > 0.0001f ? 1f : 0f;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            for (int i = 0; i < LimbCount; i++)
            {
                ref LimbChannel ch = ref _channels[i];
                if (ch.Constraint != null) ch.Constraint.weight = 0f;
                ch = default;
            }

            if (_rig != null) _rig.weight = 0f;
            if (_rigBuilder != null && _rig != null)
            {
                for (int i = _rigBuilder.layers.Count - 1; i >= 0; i--)
                {
                    if (_rigBuilder.layers[i].rig == _rig)
                        _rigBuilder.layers.RemoveAt(i);
                }
            }

            if (_ownsRigObject && _rigObject != null)
                UnityObjects.Destroy(_rigObject);
        }

        private void TryCreateChannel(Animator animator, IkLimb limb,
            HumanBodyBones rootBone, HumanBodyBones midBone, HumanBodyBones tipBone)
        {
            Transform root = animator.GetBoneTransform(rootBone);
            Transform mid = animator.GetBoneTransform(midBone);
            Transform tip = animator.GetBoneTransform(tipBone);
            if (root == null || mid == null || tip == null) return;

            var go = new GameObject(limb + "IK");
            go.transform.SetParent(_rigObject.transform, false);
            var constraint = go.AddComponent<TwoBoneIKConstraint>();

            var targetGo = new GameObject(limb + "Target");
            targetGo.transform.SetParent(go.transform, false);

            var hintGo = new GameObject(limb + "Hint");
            hintGo.transform.SetParent(go.transform, false);

            TwoBoneIKConstraintData data = constraint.data;
            data.root = root;
            data.mid = mid;
            data.tip = tip;
            data.target = targetGo.transform;
            data.hint = hintGo.transform;
            data.targetPositionWeight = 1f;
            data.targetRotationWeight = 1f;
            data.hintWeight = 0f;
            constraint.data = data;
            constraint.weight = 0f;

            _channels[(int)limb] = new LimbChannel
            {
                Constraint = constraint,
                TargetProxy = targetGo.transform,
                HintProxy = hintGo.transform,
            };
        }
    }
}
