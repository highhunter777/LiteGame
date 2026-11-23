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
            NativeAnimatorContract.AimIdleClip, NativeAnimatorContract.ReloadClip, NativeAnimatorContract.DeathClip,
            NativeAnimatorContract.AimForwardClip, NativeAnimatorContract.AimRightClip,
            NativeAnimatorContract.AimBackClip, NativeAnimatorContract.AimLeftClip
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
            var mask = SaveMask(CreateMask(), report);
            var controller = SaveController(NativeAnimatorControllerRecipe.Create(clips, mask), report);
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
            foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm,
                AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers })
                mask.SetHumanoidBodyPartActive(part, true);

            var paths = new List<string>();
            var root = PrefabUtility.LoadPrefabContents(PrefabPaths[0]);
            try
            {
                var animator = root.GetComponent<Animator>();
                var legRoots = new List<Transform>();
                foreach (var part in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg })
                {
                    Transform leg = animator.GetBoneTransform(part);
                    if (leg != null) legRoots.Add(leg);
                }
                Transform humanRoot = FindHumanRootBone(animator);
                WalkMask(root.transform, string.Empty, false, humanRoot, legRoots, paths);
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

        private static AvatarMask SaveMask(AvatarMask candidate, List<string> report)
        {
            string path = NativeAnimatorContract.UpperBodyMaskPath;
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
