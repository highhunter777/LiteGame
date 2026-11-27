using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LiteFramework.Core.Logging;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiteGame.Editor.Baking.Characters
{
    public static class NativeAnimatorAssetBuilder
    {
        private static readonly string[] ClipNames = {
            NativeAnimatorContract.IdleClip, NativeAnimatorContract.WalkClip, NativeAnimatorContract.RunClip,
            NativeAnimatorContract.AimIdleClip, NativeAnimatorContract.ReloadClip, NativeAnimatorContract.TakeGunClip,
            NativeAnimatorContract.DeathClip,
            NativeAnimatorContract.AimForwardClip, NativeAnimatorContract.AimRightClip,
            NativeAnimatorContract.AimBackClip, NativeAnimatorContract.AimLeftClip,
            NativeAnimatorContract.JumpStartClip, NativeAnimatorContract.JumpLoopClip,
            NativeAnimatorContract.ClimbUpClip,
            NativeAnimatorContract.MeleeLightAClip, NativeAnimatorContract.MeleeLightBClip,
            NativeAnimatorContract.MeleeHeavyClip,
            NativeAnimatorContract.MeleeIdleClip, NativeAnimatorContract.MeleeWalkClip,
            NativeAnimatorContract.MeleeRunClip,
            NativeAnimatorContract.MeleeRunFClip, NativeAnimatorContract.MeleeRunFRClip,
            NativeAnimatorContract.MeleeRunRClip, NativeAnimatorContract.MeleeRunBRClip,
            NativeAnimatorContract.MeleeRunBClip, NativeAnimatorContract.MeleeRunBLClip,
            NativeAnimatorContract.MeleeRunLClip, NativeAnimatorContract.MeleeRunFLClip,
            NativeAnimatorContract.PistolIdleClip, NativeAnimatorContract.PistolAimClip,
            NativeAnimatorContract.PistolReloadClip
        };
        /// <summary>产品角色 prefab：Mask 骨架来源与控制器绑定目标（只含本项目使用的角色）。</summary>
        private static readonly string[] PrefabPaths = {
            NativeAnimatorContract.ViewPrefabPath
        };

        [MenuItem("LiteGame/角色/构建原生动画资产")]
        public static void BuildMenu() => Log.Info(Build(), LogTag.Anim);

        /// <summary>通过 Pipeline run_script 调用；运行时不创建控制器或 Mask。</summary>
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("角色动画资产构建必须在 Edit Mode 执行");
            var clips = LoadSourceClips();
            ValidatePrefabs();
            var report = new List<string>();
            var mask = SaveMask(CreateMask(), NativeAnimatorContract.UpperBodyMaskPath, report);
            var equipMask = SaveMask(CreateEquipArmsMask(), NativeAnimatorContract.EquipArmsMaskPath, report);
            var controller = SaveController(NativeAnimatorControllerRecipe.Create(clips, mask, equipMask), report);
            SaveArchetypeOverride(NativeAnimatorContract.ShotgunOverridePath, controller, report);
            SaveMeleeOverride(NativeAnimatorContract.MeleeOverridePath, controller, clips, report);
            SavePistolOverride(NativeAnimatorContract.PistolOverridePath, controller, clips, report);
            foreach (AnimationClip clip in controller.animationClips.Distinct())
            {
                string clipPath = AssetDatabase.GetAssetPath(clip);
                if (!clipPath.StartsWith(NativeAnimatorContract.ClipsRoot + "/", StringComparison.Ordinal))
                    throw new InvalidOperationException("片段不在产品 fbx 目录内：" + clipPath);
                if (!clip.humanMotion)
                    throw new InvalidOperationException("片段丢失人形肌肉数据：" + clip.name);
            }
            foreach (string prefab in PrefabPaths) BindPrefab(prefab, controller, report);
            report.Add("clips=" + NativeAnimatorContract.ClipsRoot);
            return string.Join("\n", report);
        }

        /// <summary>从产品 fbx 目录取内嵌人形片段（直接引用，不复制——复制会丢肌肉数据）。</summary>
        private static Dictionary<string, AnimationClip> LoadSourceClips()
        {
            var clips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (string name in ClipNames)
            {
                if (!NativeAnimatorContract.ClipSources.TryGetValue(name, out string fbxPath))
                    throw new InvalidOperationException("片段未登记 fbx 来源：" + name);
                var matches = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                    .OfType<AnimationClip>()
                    .Where(c => c.name == name)
                    .ToArray();
                if (matches.Length != 1 || !matches[0].humanMotion || matches[0].length <= 0f)
                    throw new InvalidOperationException($"动画源须有唯一、非空的人形片段：{name}（{fbxPath}）");
                clips.Add(name, matches[0]);
            }
            return clips;
        }

        private static void ValidatePrefabs()
        {
            foreach (string path in PrefabPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var root = prefab != null ? prefab.GetComponent<Animator>() : null;
                if (root == null || root.avatar == null || !root.avatar.isHuman)
                    throw new InvalidOperationException("模型根须有人形 Animator（不搜索附件）：" + path);
            }
        }

        /// <summary>
        /// 上半身 Mask：人形位域只覆盖 Avatar 映射到的人形骨，骨架里的附加骨（武器骨等）必须经
        /// transform 路径段进遮罩，否则叠加层对其曲线整体不可见。故默认全收，仅排除腿子树与人形根骨。
        /// </summary>
        private static AvatarMask CreateMask()
        {
            var mask = new AvatarMask { name = Path.GetFileNameWithoutExtension(NativeAnimatorContract.UpperBodyMaskPath) };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            // 排除 Head（换弹/切枪只覆盖躯干与双臂，头部保持基础瞄准层盯准心，防止 TakeGun 甩头）。
            foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.LeftArm,
                AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers })
                mask.SetHumanoidBodyPartActive(part, true);

            var paths = new List<string>();
            var root = PrefabUtility.LoadPrefabContents(PrefabPaths[0]);
            try
            {
                var animator = root.GetComponent<Animator>();
                var excludedRoots = new List<Transform>();
                foreach (var part in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
                    HumanBodyBones.Neck, HumanBodyBones.Head })
                {
                    Transform bone = animator.GetBoneTransform(part);
                    if (bone != null) excludedRoots.Add(bone);
                }
                Transform humanRoot = FindHumanRootBone(animator);
                WalkMask(root.transform, string.Empty, false, humanRoot, excludedRoots, paths);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            mask.transformCount = paths.Count;
            for (int i = 0; i < paths.Count; i++)
            {
                mask.SetTransformPath(i, paths[i]);
                mask.SetTransformActive(i, true);
            }
            return mask;
        }

        /// <summary>递归收集纳入路径：默认全收；腿子树整棵跳过；人形根骨只下行不登记（根位移归基础层）。</summary>
        private static void WalkMask(Transform node, string path, bool inLegSubtree, Transform humanRoot,
            IReadOnlyList<Transform> legRoots, List<string> into)
        {
            foreach (Transform child in node)
            {
                string childPath = path.Length == 0 ? child.name : path + "/" + child.name;
                bool childInLeg = inLegSubtree || legRoots.Contains(child);
                if (childInLeg) continue;
                if (child != humanRoot) into.Add(childPath);
                WalkMask(child, childPath, childInLeg, humanRoot, legRoots, into);
            }
        }

        /// <summary>人形根骨 = Hips 沿父链上溯到动画机直系的那一节；Hips 未映射时返回 null（全收其余）。</summary>
        private static Transform FindHumanRootBone(Animator animator)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return null;
            Transform root = hips;
            while (root.parent != null && root.parent != animator.transform) root = root.parent;
            return root != animator.transform ? root : null;
        }

        /// <summary>纯双臂切枪 Mask：关闭 Body 与 Head，只驱动左右臂与手指，ADS 切枪时躯干与头部保持稳态不后仰。</summary>
        private static AvatarMask CreateEquipArmsMask()
        {
            var mask = new AvatarMask { name = Path.GetFileNameWithoutExtension(NativeAnimatorContract.EquipArmsMaskPath) };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            foreach (var part in new[] { AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
                AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers })
                mask.SetHumanoidBodyPartActive(part, true);

            var paths = new List<string>();
            var root = PrefabUtility.LoadPrefabContents(PrefabPaths[0]);
            try
            {
                var animator = root.GetComponent<Animator>();
                var armRoots = new List<Transform>();
                foreach (var part in new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder })
                {
                    Transform bone = animator.GetBoneTransform(part);
                    if (bone != null) armRoots.Add(bone);
                }
                if (armRoots.Count == 0)
                {
                    foreach (var part in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
                    {
                        Transform bone = animator.GetBoneTransform(part);
                        if (bone != null) armRoots.Add(bone);
                    }
                }
                WalkOnlySubtrees(root.transform, string.Empty, false, armRoots, paths);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            mask.transformCount = paths.Count;
            for (int i = 0; i < paths.Count; i++)
            {
                mask.SetTransformPath(i, paths[i]);
                mask.SetTransformActive(i, true);
            }
            return mask;
        }

        private static void WalkOnlySubtrees(Transform node, string path, bool insideIncluded,
            IReadOnlyList<Transform> includedRoots, List<string> into)
        {
            foreach (Transform child in node)
            {
                string childPath = path.Length == 0 ? child.name : path + "/" + child.name;
                bool childIncluded = insideIncluded || includedRoots.Contains(child);
                if (childIncluded) into.Add(childPath);
                WalkOnlySubtrees(child, childPath, childIncluded, includedRoots, into);
            }
        }

        private static AvatarMask SaveMask(AvatarMask candidate, string path, List<string> report)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (existing != null && EditorJsonUtility.ToJson(existing) == EditorJsonUtility.ToJson(candidate))
            {
                Object.DestroyImmediate(candidate);
                report.Add("unchanged " + path);
                return existing;
            }
            if (existing == null) { AssetDatabase.CreateAsset(candidate, path); existing = candidate; }
            else { EditorUtility.CopySerialized(candidate, existing); Object.DestroyImmediate(candidate); EditorUtility.SetDirty(existing); }
            AssetDatabase.SaveAssetIfDirty(existing);
            report.Add("written " + path);
            return existing;
        }

        private static AnimatorController SaveController(AnimatorController candidate, List<string> report)
        {
            string path = NativeAnimatorContract.ControllerPath;
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            var owned = NativeAnimatorControllerRecipe.OwnedObjects(candidate).Distinct().ToArray();
            if (existing != null && NativeAnimatorControllerRecipe.Signature(existing) == NativeAnimatorControllerRecipe.Signature(candidate))
            {
                foreach (var child in owned.Reverse()) Object.DestroyImmediate(child);
                Object.DestroyImmediate(candidate);
                report.Add("unchanged " + path);
                return existing;
            }
            if (existing == null) { AssetDatabase.CreateAsset(candidate, path); existing = candidate; }
            else
            {
                foreach (var child in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (child != null && child != existing) Object.DestroyImmediate(child, true);
                EditorUtility.CopySerialized(candidate, existing);
                Object.DestroyImmediate(candidate);
                EditorUtility.SetDirty(existing);
            }
            foreach (var child in owned)
            {
                child.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(child, existing);
                EditorUtility.SetDirty(child);
            }
            AssetDatabase.SaveAssetIfDirty(existing);
            report.Add("written " + path);
            return existing;
        }

        private static void SaveArchetypeOverride(string path, RuntimeAnimatorController baseController, List<string> report)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (existing == null)
            {
                var created = new AnimatorOverrideController(baseController)
                {
                    name = Path.GetFileNameWithoutExtension(path)
                };
                AssetDatabase.CreateAsset(created, path);
                AssetDatabase.SaveAssetIfDirty(created);
                report.Add("written " + path);
                return;
            }
            if (existing.runtimeAnimatorController != baseController)
            {
                existing.runtimeAnimatorController = baseController;
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                report.Add("written " + path);
                return;
            }
            report.Add("unchanged " + path);
        }

        private static void SaveMeleeOverride(string path, RuntimeAnimatorController baseController,
            IReadOnlyDictionary<string, AnimationClip> clips, List<string> report)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            bool createdNew = false;
            if (existing == null)
            {
                existing = new AnimatorOverrideController(baseController)
                {
                    name = Path.GetFileNameWithoutExtension(path)
                };
                AssetDatabase.CreateAsset(existing, path);
                createdNew = true;
            }
            else if (existing.runtimeAnimatorController != baseController)
            {
                existing.runtimeAnimatorController = baseController;
            }

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(existing.overridesCount);
            existing.GetOverrides(overrides);
            var desired = new Dictionary<string, AnimationClip>(StringComparer.Ordinal)
            {
                { NativeAnimatorContract.IdleClip, clips[NativeAnimatorContract.MeleeIdleClip] },
                { NativeAnimatorContract.WalkClip, clips[NativeAnimatorContract.MeleeWalkClip] },
                { NativeAnimatorContract.RunClip, clips[NativeAnimatorContract.MeleeRunClip] },
                { NativeAnimatorContract.AimIdleClip, clips[NativeAnimatorContract.MeleeIdleClip] },
            };
            bool dirty = createdNew;
            for (int i = 0; i < overrides.Count; i++)
            {
                AnimationClip orig = overrides[i].Key;
                if (orig == null) continue;
                AnimationClip target = desired.TryGetValue(orig.name, out AnimationClip mapped) ? mapped : null;
                if (overrides[i].Value != target)
                {
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(orig, target);
                    dirty = true;
                }
            }
            if (dirty)
            {
                existing.ApplyOverrides(overrides);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                report.Add("written " + path);
            }
            else
            {
                report.Add("unchanged " + path);
            }
        }

        private static void SavePistolOverride(string path, RuntimeAnimatorController baseController,
            IReadOnlyDictionary<string, AnimationClip> clips, List<string> report)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            bool createdNew = false;
            if (existing == null)
            {
                existing = new AnimatorOverrideController(baseController)
                {
                    name = Path.GetFileNameWithoutExtension(path)
                };
                AssetDatabase.CreateAsset(existing, path);
                createdNew = true;
            }
            else if (existing.runtimeAnimatorController != baseController)
            {
                existing.runtimeAnimatorController = baseController;
            }

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(existing.overridesCount);
            existing.GetOverrides(overrides);
            var desired = new Dictionary<string, AnimationClip>(StringComparer.Ordinal)
            {
                { NativeAnimatorContract.IdleClip, clips[NativeAnimatorContract.PistolIdleClip] },
                { NativeAnimatorContract.AimIdleClip, clips[NativeAnimatorContract.PistolAimClip] },
                { NativeAnimatorContract.ReloadClip, clips[NativeAnimatorContract.PistolReloadClip] },
            };
            bool dirty = createdNew;
            for (int i = 0; i < overrides.Count; i++)
            {
                AnimationClip orig = overrides[i].Key;
                if (orig == null) continue;
                AnimationClip target = desired.TryGetValue(orig.name, out AnimationClip mapped) ? mapped : null;
                if (overrides[i].Value != target)
                {
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(orig, target);
                    dirty = true;
                }
            }
            if (dirty)
            {
                existing.ApplyOverrides(overrides);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                report.Add("written " + path);
            }
            else
            {
                report.Add("unchanged " + path);
            }
        }

        private static void BindPrefab(string path, RuntimeAnimatorController controller, List<string> report)
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath(NativeAnimatorContract.AvatarModelPath)
                .OfType<Avatar>().FirstOrDefault(a => a.isHuman);
            if (avatar == null) throw new InvalidOperationException("角色 avatar 源缺人形 Avatar：" + NativeAnimatorContract.AvatarModelPath);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator = root.GetComponent<Animator>();
                bool changed = animator.runtimeAnimatorController != controller || animator.avatar != avatar
                    || animator.applyRootMotion
                    || animator.updateMode != AnimatorUpdateMode.UnscaledTime || animator.cullingMode != AnimatorCullingMode.AlwaysAnimate;
                if (!changed) { report.Add("unchanged " + path); return; }
                animator.runtimeAnimatorController = controller;
                animator.avatar = avatar;
                animator.applyRootMotion = false;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                report.Add("written " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent)) throw new InvalidOperationException("无效资源目录：" + path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
