using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LiteFramework.Core.Logging;
using LiteGame.Battle.Characters.Profiles;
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
        private static readonly string[] PrefabPaths = {
            NativeAnimatorContract.ViewPrefabPath,
            "Assets/LiteGame/Battle/Content/Characters/Player(Kazuko).prefab"
        };
        private static readonly string[] ExcludedMaskPaths = {
            "root/pelvis/spine_01/spine_02/spine_03/add_chest_l01",
            "root/pelvis/spine_01/spine_02/spine_03/add_chest_r01"
        };

        [MenuItem("LiteGame/角色/构建原生动画资产")]
        public static void BuildMenu() => Log.Info(Build(), LogTag.Anim);

        /// <summary>通过 Pipeline run_script 调用；运行时不创建控制器、片段或 Mask。</summary>
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("角色动画资产构建必须在 Edit Mode 执行");
            var sourceClips = LoadSourceClips();
            ValidatePrefabs();
            var report = new List<string>();
            EnsureFolder(NativeAnimatorContract.ClipsPath);
            var clips = CopyClips(sourceClips, report);
            var mask = SaveMask(CreateMask(), report);
            var controller = SaveController(NativeAnimatorControllerRecipe.Create(clips, mask), report);
            foreach (string dependency in AssetDatabase.GetDependencies(NativeAnimatorContract.ControllerPath, true))
                if (dependency.StartsWith("Assets/ThirdParty/", StringComparison.Ordinal))
                    throw new InvalidOperationException("产品控制器仍直接依赖第三方源：" + dependency);
            foreach (string prefab in PrefabPaths) BindPrefab(prefab, controller, report);
            report.Add("source=" + NativeAnimatorContract.SourceControllerPath);
            return string.Join("\n", report);
        }

        private static Dictionary<string, AnimationClip> LoadSourceClips()
        {
            var source = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(NativeAnimatorContract.SourceControllerPath);
            if (source == null) throw new InvalidOperationException("本机动画源未还原：" + NativeAnimatorContract.SourceControllerPath);
            var clips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (string name in ClipNames)
            {
                var matches = source.animationClips.Where(c => c != null && c.name == name).Distinct().ToArray();
                if (matches.Length != 1 || !matches[0].humanMotion || matches[0].length <= 0f)
                    throw new InvalidOperationException("动画源须有唯一、非空的人形片段：" + name);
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

        private static Dictionary<string, AnimationClip> CopyClips(Dictionary<string, AnimationClip> sources, List<string> report)
        {
            var result = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (var pair in sources)
            {
                string path = NativeAnimatorContract.ClipsPath + "/" + pair.Key + ".anim";
                var candidate = Object.Instantiate(pair.Value);
                candidate.name = pair.Key;
                var settings = AnimationUtility.GetAnimationClipSettings(candidate);
                settings.loopTime = pair.Key != NativeAnimatorContract.ReloadClip && pair.Key != NativeAnimatorContract.DeathClip;
                AnimationUtility.SetAnimationClipSettings(candidate, settings);
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (existing != null && EditorJsonUtility.ToJson(existing) == EditorJsonUtility.ToJson(candidate))
                {
                    Object.DestroyImmediate(candidate);
                    result.Add(pair.Key, existing);
                    report.Add("unchanged " + path);
                    continue;
                }
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(candidate, path);
                    existing = candidate;
                }
                else
                {
                    EditorUtility.CopySerialized(candidate, existing);
                    Object.DestroyImmediate(candidate);
                    EditorUtility.SetDirty(existing);
                }
                AssetDatabase.SaveAssetIfDirty(existing);
                result.Add(pair.Key, existing);
                report.Add("written " + path);
            }
            return result;
        }

        private static AvatarMask CreateMask()
        {
            var mask = new AvatarMask { name = Path.GetFileNameWithoutExtension(NativeAnimatorContract.UpperBodyMaskPath) };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm,
                AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers })
                mask.SetHumanoidBodyPartActive(part, true);
            var paths = new SortedDictionary<string, bool>(StringComparer.Ordinal);
            foreach (string prefabPath in PrefabPaths)
            {
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var animator = root.GetComponent<Animator>();
                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    var humanRoot = hips;
                    while (humanRoot != null && humanRoot.parent != null && humanRoot.parent != animator.transform)
                        humanRoot = humanRoot.parent;
                    var leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                    var rightLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                    {
                        string path = AnimationUtility.CalculateTransformPath(transform, root.transform);
                        bool active = transform != root.transform && transform != humanRoot
                            && !Within(transform, leftLeg) && !Within(transform, rightLeg)
                            && !ExcludedMaskPaths.Any(excluded => path == excluded || path.StartsWith(excluded + "/", StringComparison.Ordinal));
                        paths[path] = paths.TryGetValue(path, out bool prior) ? prior && active : active;
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            mask.transformCount = paths.Count;
            int index = 0;
            foreach (var pair in paths)
            {
                mask.SetTransformPath(index, pair.Key);
                mask.SetTransformActive(index++, pair.Value);
            }
            return mask;
        }

        private static bool Within(Transform transform, Transform root)
            => root != null && (transform == root || transform.IsChildOf(root));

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
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator = root.GetComponent<Animator>();
                bool changed = animator.runtimeAnimatorController != controller || animator.applyRootMotion
                    || animator.updateMode != AnimatorUpdateMode.UnscaledTime || animator.cullingMode != AnimatorCullingMode.AlwaysAnimate;
                if (!changed) { report.Add("unchanged " + path); return; }
                animator.runtimeAnimatorController = controller;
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
