using System;
using System.Collections.Generic;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Animation.Backend;
using LiteFramework.Services.Animation.Channel;
using LiteFramework.Services.Animation.Definition;
using LiteFramework.Services.Animation.Loading;
using LiteFramework.Services.Animation.Playback;
using LiteGame.Battle.Characters.Profiles;
using LiteSim.Combat.Config;
using LiteSim.Simulation;
using LiteSim.Weapons;
using UnityEngine;

namespace LiteGame.Battle.Characters.Drivers.Aim
{
    /// <summary>角色动画内容契约与播放器装配；共享权重数组只在同步提交期间借用。</summary>
    internal sealed class CharacterAnimationSetup
    {
        private readonly AnimationProfile _profile;
        private readonly AnimationClipManifest _manifest;
        private readonly IAnimationBackendFactory _backendFactory;
        private readonly WeaponGripCatalog _gripCatalog;
        private readonly float _fireHoldSeconds;
        private readonly float[] _moveWeights = new float[3];
        private readonly float[] _aimWeights = new float[4];
        private bool _warnedMissingGripCatalog;

        internal CharacterAnimationSetup(AnimationProfile profile, AnimationClipManifest manifest,
            IAnimationBackendFactory backendFactory, WeaponGripCatalog gripCatalog)
        {
            _backendFactory = backendFactory ?? throw new ArgumentNullException(nameof(backendFactory),
                "动画后端构造口必填——适配层实现由装配根注入（Modules 不反向引用 Adapters）");
            _profile = profile ?? throw new ArgumentNullException(nameof(profile),
                "Profile 必填——单源在 tbanimationprofile 表：运行时经读口 AnimationProfileConfig.Rows + FromRows(模型族) 装配");
            _manifest = manifest;
            _gripCatalog = gripCatalog;
            // 形状校验（配置错误构造期显性失败，不等到运行时逐帧静默失败）：
            // MoveBlend 三槽走 Base；开火/瞄准站姿/瞄准移动三形走 Override（战斗动作全身接管）
            if (!_profile.TryGetBlendDefinition(CharacterAnimationIds.MoveBlend, out var moveBlend)
                || moveBlend.SlotCount != 3
                || moveBlend.Channel != AnimationChannel.Base)
                throw new ArgumentException(
                    $"Profile 缺 {CharacterAnimationIds.MoveBlend} 的 3 槽位 Base 混合定义（形状 {{Idle,Walk,Run}}）", nameof(profile));
            if (!_profile.TryGetBlendDefinition(CharacterAnimationIds.AimMoveBlend, out var aimBlend)
                || aimBlend.SlotCount != 4
                || aimBlend.Channel != AnimationChannel.Override)
                throw new ArgumentException(
                    $"Profile 缺 {CharacterAnimationIds.AimMoveBlend} 的 4 槽位 Override 混合定义（形状 {{AimWalk_F,R,B,L}}）", nameof(profile));
            if (!_profile.TryGetDefinition(CharacterAnimationIds.Reload, out var reloadDef)
                || reloadDef.Channel != AnimationChannel.Overlay)
                throw new ArgumentException(
                    $"Profile 换弹语义须登记为 Overlay（上半身叠加——Override 全身接管会停掉 Base 移动，脚定住即滑步）→ {CharacterAnimationIds.Reload}", nameof(profile));
            if (reloadDef.Loop)
                throw new ArgumentException(
                    $"Profile 换弹语义须为一次性（播完持末帧至事实清除）→ {CharacterAnimationIds.Reload}", nameof(profile));
            if (!_profile.TryGetDefinition(CharacterAnimationIds.AimIdle, out var aimIdleDef)
                || aimIdleDef.Channel != AnimationChannel.Override)
                throw new ArgumentException(
                    $"Profile 瞄准站姿须登记为 Override → {CharacterAnimationIds.AimIdle}", nameof(profile));
            if (aimIdleDef.Loop == false)
                throw new ArgumentException(
                    $"Profile 瞄准站姿须为循环（开火窗与瞄准态持同一循环）→ {CharacterAnimationIds.AimIdle}", nameof(profile));

            // 配置错误在装配期失败：Profile 的全部绑定键必须在清单中登记。
            if (manifest != null)
            {
                var missing = new List<string>();
                foreach (var def in _profile.Definitions)
                    if (!manifest.ContainsKey(def.Binding)) missing.Add($"{def.Id}:{def.Binding}");
                foreach (var blend in _profile.BlendDefinitions)
                    for (int slot = 0; slot < blend.SlotCount; slot++)
                        if (!manifest.ContainsKey(blend.Bindings[slot])) missing.Add($"{blend.Id}:槽{slot}:{blend.Bindings[slot]}");
                if (missing.Count > 0)
                    throw new ArgumentException(
                        $"片段清单缺 {missing.Count} 个 Profile 绑定键（{string.Join(", ", missing.ToArray())}）"
                        + "——清单须与 Profile 同步（键单源在 Profile）", nameof(manifest));
            }

            _fireHoldSeconds = (float)CombatConfig.FireStanceFrames / SimConfig.TickRate;
        }

        internal bool TryInitialize(CharacterAnimationSlot s, int i, GameObject go)
        {
            // 发现面＝视图绑定组件（直 Clip 形态的视图入口）：无组件＝灰盒—— 裸 Animator 不构成"可动画视图"判据。
            var binding = go.GetComponentInChildren<LiteAnimator>(true);
            var animator = binding?.Animator;
            var manifest = binding != null ? binding.Manifest : null;
            if (manifest == null) manifest = _manifest;
            if (animator == null || (animator.runtimeAnimatorController == null && manifest == null))
            {
                // 灰盒视图：无绑定组件/无 Animator、或无任何片源（控制器与清单皆空）——只记位置 （保持速度判断的帧间基准），不建播放器/机器。
                s.Motion.Remember(go.transform.position);
                return false;
            }

            var backend = _backendFactory.Create(animator, _profile);
            try
            {
                backend.RegisterManifest(manifest);   // 装配期逐键登记（后注册＝清单为权威；引用缺失后端计数）
                // 换弹倍率：片段时长 / Sim 换弹时长（WeaponConfig.Default.ReloadFrames / TickRate）——
                // 倍率钳制在 Profile 区间；未知片长时保持 1×。
                _profile.TryGetDefinition(CharacterAnimationIds.Reload, out var reloadDef);   // 构造期已校验在册
                backend.TryGetClipSeconds(reloadDef.Binding, out float reloadSeconds);
                float reloadTarget = (float)WeaponConfig.Default.ReloadFrames / SimConfig.TickRate;
                float reloadSpeed = reloadSeconds > 0f && reloadTarget > 0f
                    ? Mathf.Clamp(reloadSeconds / reloadTarget, reloadDef.MinSpeed, reloadDef.MaxSpeed)
                    : 1f;

                s.Initialize(backend, _profile, _moveWeights, _aimWeights, _fireHoldSeconds,
                    reloadSpeed, ResolveMoveDurations(backend), animator, _gripCatalog, i, go,
                    ref _warnedMissingGripCatalog);

                Log.Info($"slot {i} 播放器建立：view「{go.name}」animator「{animator.name}」"
                    + $"ctrl={(animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "none")}"
                    + $" manifest={(_manifest != null ? "on" : "off")} layers={animator.layerCount}"
                    + $" 持枪约束={(s.HasGrip ? "on" : "off")}"
                    + $" 窗长={_fireHoldSeconds:0.##}s 换弹倍率={reloadSpeed:0.##}×（片段「{reloadDef.Binding}」{reloadSeconds:0.###}s）", LogTag.Anim);

                return true;
            }
            catch (Exception failure)
            {
                // Initialize 接管后由槽位释放；此前仍由装配方负责后端。
                if (!ReferenceEquals(s.Backend, backend))
                {
                    try { backend?.Dispose(); }
                    catch (Exception cleanupFailure)
                    {
                        try { failure.Data["AnimationBackendCleanup"] = cleanupFailure; }
                        catch { /* 附加诊断失败不得替换首异常。 */ }
                    }
                }
                throw;
            }
        }

        private float[] ResolveMoveDurations(IAnimationBackend backend)
        {
            if (!_profile.TryGetBlendDefinition(CharacterAnimationIds.MoveBlend, out var moveBlend)
                || moveBlend.SlotCount != 3)
                return null;                                   // 构造期已校验在册三槽——此处防御

            var durations = new float[3];
            for (int i = 0; i < 3; i++)
                if (!backend.TryGetClipSeconds(moveBlend.Bindings[i], out durations[i]))
                    return null;
            return durations;
        }
    }
}
