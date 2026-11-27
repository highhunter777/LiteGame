using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LiteFramework.Core.Logging;
using UnityEditor;
using UnityEditor.Animations;
using StageController = UnityEditor.Animations.AnimatorController;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiteGame.Editor.OneOff
{
    /// <summary>
    /// 用途：从 CombatGirls 原库提取大厅展示角色网格、材质、Shader 与 Idle/Greet 动画，绑定至大厅 3D 舞台。
    /// 产出资产路径：Assets/LiteGame/Business/Lobby/Rooms/Content/Stage/LobbyCharacter.prefab 及同目录 LocalVisuals/。
    /// 退役条件：大厅展示角色定型并入库后随 OneOff 批次集中退役。
    /// </summary>
    public static class LobbyCharacterAssetBuilder
    {
        private const string Content = "Assets/LiteGame/Business/Lobby/Rooms/Content";
        private const string Stage = Content + "/Stage";
        private const string Visuals = Stage + "/LocalVisuals";
        private const string PagePath = Content + "/Page_Lobby.prefab";
        private const string CharacterPath = Stage + "/LobbyCharacter.prefab";
        private const string Battle = "Assets/LiteGame/Battle/Content/Characters";
        private const string CharacterSource = Battle + "/Player(Rifle).prefab";
        private const string ThirdParty = "Assets/ThirdParty/CombatGirlsCharacterPack/";
        private const string IdlePath = ThirdParty + "RifleGirl/Animations/Normal/Idle.fbx";
        private const string ModelSource = ThirdParty + "RifleGirl/Models/Rifle_Full_Body.FBX";
        private const string ModelPath = Visuals + "/Rifle_Full_Body.FBX";
        private const string ToonSource = ThirdParty + "Unity Toon Shader-URP";
        private const string ToonLocal = Visuals + "/Toon";
        private const string ToonShader = "/Runtime/Integrated/Shaders/UnityToon.shader";
        private const string StageShader = ToonLocal + "/Runtime/Integrated/Shaders/LobbyCharacterToon.shader";

        [MenuItem("LiteGame/一次性/还原大厅展示资产")]
        public static void BuildMenu() => Log.Info(Build(), LogTag.Anim);

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式制作大厅展示资产。");
            var idle = AssetDatabase.LoadAllAssetsAtPath(IdlePath).OfType<AnimationClip>()
                .SingleOrDefault(c => c.name == "Idle" && c.humanMotion && c.isLooping);
            if (idle == null || AssetDatabase.LoadAssetAtPath<GameObject>(ModelSource) == null)
                throw new InvalidOperationException("请先在本机还原 CombatGirls 原库。");

            EnsureFolder(Content, "Stage");
            EnsureFolder(Stage, "LocalVisuals");
            var controller = BuildController(idle);
            AssetDatabase.SaveAssets();
            BuildCharacter(controller, LocalToonShader());
            BindStage();
            AssetDatabase.SaveAssets();
            return CharacterPath;
        }

        private static StageController BuildController(AnimationClip idle)
        {
            var idlePath = Visuals + "/Idle.anim";
            var localIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>(idlePath);
            if (localIdle == null)
            {
                localIdle = Object.Instantiate(idle);
                localIdle.name = "Idle";
                AssetDatabase.CreateAsset(localIdle, idlePath);
            }
            var path = Visuals + "/Greet.anim";
            var greet = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (greet == null)
            {
                greet = Object.Instantiate(idle);
                greet.name = "Greet";
                const float duration = 0.9f;
                foreach (var binding in AnimationUtility.GetCurveBindings(greet))
                {
                    float start = AnimationUtility.GetEditorCurve(greet, binding).Evaluate(0f);
                    var curve = binding.propertyName == "Head Nod Down-Up"
                        ? new AnimationCurve(new Keyframe(0f, start), new Keyframe(0.32f, start + 0.48f),
                            new Keyframe(0.65f, start - 0.08f), new Keyframe(duration, start))
                        : AnimationCurve.Constant(0f, duration, start);
                    AnimationUtility.SetEditorCurve(greet, binding, curve);
                }
                var settings = AnimationUtility.GetAnimationClipSettings(greet);
                settings.startTime = 0;
                settings.stopTime = duration;
                settings.loopTime = false;
                settings.loopBlend = false;
                AnimationUtility.SetAnimationClipSettings(greet, settings);
                AnimationUtility.SetAnimationEvents(greet, Array.Empty<AnimationEvent>());
                AssetDatabase.CreateAsset(greet, path);
            }

            path = Stage + "/LobbyCharacterMotion.controller";
            var controller = AssetDatabase.LoadAssetAtPath<StageController>(path);
            if (controller == null)
            {
                controller = StageController.CreateAnimatorControllerAtPath(path);
                controller.AddParameter("Greet", AnimatorControllerParameterType.Trigger);
                var machine = controller.layers[0].stateMachine;
                var idleState = machine.AddState("Idle", new Vector3(260f, 40f));
                var greetState = machine.AddState("Greet", new Vector3(480f, 40f));
                machine.defaultState = idleState;
                var enter = idleState.AddTransition(greetState);
                enter.hasExitTime = false;
                enter.hasFixedDuration = true;
                enter.duration = 0.08f;
                enter.AddCondition(AnimatorConditionMode.If, 0f, "Greet");
                var exit = greetState.AddTransition(idleState);
                exit.hasExitTime = true;
                exit.exitTime = 0.9f;
                exit.hasFixedDuration = true;
                exit.duration = 0.12f;
            }
            foreach (var child in controller.layers[0].stateMachine.states)
            {
                child.state.motion = child.state.name == "Idle" ? localIdle : greet;
                EditorUtility.SetDirty(child.state);
            }
            return controller;
        }

        private static void BuildCharacter(StageController controller, Shader shader)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
                CopyAsset(ModelSource, ModelPath);
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (importer.animationType != ModelImporterAnimationType.Human ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.sourceAvatar = null;
                importer.importAnimation = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                foreach (var remap in importer.GetExternalObjectMap()) importer.RemoveRemap(remap.Key);
                importer.SaveAndReimport();
            }
            var meshes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToLookup(m => m.name);
            var source = PrefabUtility.LoadPrefabContents(CharacterSource);
            try
            {
                foreach (var child in source.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
                        PrefabUtility.UnpackPrefabInstance(child.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                var rifle = source.transform.Find("root/add_weapon_r/Weapon_Rifle");
                if (rifle == null || !rifle.TryGetComponent<MeshFilter>(out var rifleFilter) ||
                    rifleFilter.sharedMesh == null || !rifle.TryGetComponent<MeshRenderer>(out var rifleRenderer))
                    throw new InvalidOperationException("角色源 Prefab 缺少右手挂点的步枪模型。");
                rifleFilter.sharedMesh = meshes[rifleFilter.sharedMesh.name].Single();

                foreach (var renderer in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!Visible(renderer.transform, source.transform) || !renderer.enabled)
                    {
                        Object.DestroyImmediate(renderer);
                        continue;
                    }
                    renderer.sharedMesh = meshes[renderer.sharedMesh.name].Single();
                }
                foreach (var component in source.GetComponentsInChildren<Component>(true))
                    if (component != null && component != rifleFilter && component != rifleRenderer &&
                        !(component is Transform || component is Animator || component is SkinnedMeshRenderer))
                        Object.DestroyImmediate(component);

                var materials = new Dictionary<Material, Material>();
                foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                    {
                        if (!materials.TryGetValue(material, out var local))
                            materials.Add(material, local = LocalMaterial(material, shader));
                        return local;
                    }).ToArray();

                var animator = source.GetComponent<Animator>();
                animator.avatar = LocalAvatar(animator.avatar);
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                source.name = "LobbyCharacter";
                SavePrefab(source, CharacterPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(source); }

            var vendor = AssetDatabase.GetDependencies(CharacterPath).Where(p => p.StartsWith("Assets/ThirdParty/", StringComparison.Ordinal)).ToArray();
            if (vendor.Length != 0) throw new InvalidOperationException("展示资产直引原库：" + string.Join(", ", vendor));
        }

        private static Avatar LocalAvatar(Avatar source)
        {
            const string path = Visuals + "/LobbyAvatar.asset";
            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(path);
            if (avatar != null) return avatar;
            if (source == null || !source.isHuman || !source.isValid)
                source = AssetDatabase.LoadAllAssetsAtPath(ThirdParty + "Humanoid_Bot/Models/Humanoid_F.fbx")
                    .OfType<Avatar>().Single(a => a.isHuman && a.isValid);
            avatar = Object.Instantiate(source);
            avatar.name = "LobbyAvatar";
            AssetDatabase.CreateAsset(avatar, path);
            return avatar;
        }

        private static Shader LocalToonShader()
        {
            string sourceText = File.ReadAllText(ToonSource + ToonShader);
            string localText = sourceText.Replace("Shader \"Toon\"", "Shader \"LiteGame/LobbyCharacterToon\"")
                .Replace("Enum(UnityEditor.Rendering.HighDefinition.TransparentCullMode)", "Enum(Front,1,Back,2)");
            if (File.Exists(StageShader) && File.ReadAllText(StageShader) == localText)
            {
                var existing = AssetDatabase.LoadAssetAtPath<Shader>(StageShader);
                if (existing != null && !ShaderUtil.ShaderHasError(existing)) return existing;
            }
            EnsureFolder(Visuals, "Toon");
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string file in Directory.EnumerateFiles(ToonSource + "/Runtime", "*", SearchOption.AllDirectories))
                {
                    string extension = Path.GetExtension(file);
                    if (extension != ".hlsl" && extension != ".cginc") continue;
                    string source = file.Replace('\\', '/');
                    CopyToonFile(source, ToonLocal + source.Substring(ToonSource.Length));
                }
                Directory.CreateDirectory(Path.GetDirectoryName(StageShader));
                File.WriteAllText(StageShader, localText);
                CopyToonFile(ToonSource + "/LICENSE.md", ToonLocal + "/Editor/LICENSE.md");
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.ImportAsset(StageShader, ImportAssetOptions.ForceSynchronousImport);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(StageShader);
            if (shader == null || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("无法导入大厅 Toon Shader。");
            return shader;
        }

        private static void CopyToonFile(string source, string path)
        {
            if (File.Exists(path)) return;
            string directory = Path.GetDirectoryName(path).Replace('\\', '/');
            Directory.CreateDirectory(directory);
            CopyAsset(source, path);
        }

        private static Material LocalMaterial(Material source, Shader shader)
        {
            string path = Visuals + "/" + source.name + "Surface.mat";
            var authored = new Material(shader) { name = source.name + "Surface" };
            authored.CopyPropertiesFromMaterial(source);
            foreach (string property in source.GetTexturePropertyNames())
            {
                var texture = source.GetTexture(property);
                string textureSource = AssetDatabase.GetAssetPath(texture);
                if (!textureSource.StartsWith("Assets/ThirdParty/", StringComparison.Ordinal)) continue;
                string texturePath = Visuals + "/" + Path.GetFileName(textureSource);
                if (AssetDatabase.LoadAssetAtPath<Texture>(texturePath) == null) CopyAsset(textureSource, texturePath);
                authored.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture>(texturePath));
            }
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(authored, path);
                return authored;
            }
            EditorUtility.CopySerialized(authored, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(authored);
            return existing;
        }

        private static void BindStage()
        {
            var page = PrefabUtility.LoadPrefabContents(PagePath);
            try
            {
                var stage = page.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Stage3D");
                var camera = stage.GetComponentInChildren<Camera>(true);
                var character = stage.Cast<Transform>().SingleOrDefault(t =>
                    t.gameObject != camera.gameObject && t.GetComponent<Light>() == null);
                if (character == null || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(character.gameObject) != CharacterPath)
                {
                    if (character != null) Object.DestroyImmediate(character.gameObject);
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);
                    character = ((GameObject)PrefabUtility.InstantiatePrefab(asset, stage)).transform;
                    character.localPosition = new Vector3(0f, -0.1f, 0f);
                    character.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
                var logic = page.GetComponent<LiteGame.Business.Lobby.Rooms.Presentation.Page_LobbyLogic>();
                using var serialized = new SerializedObject(logic);
                serialized.FindProperty("_characterAnimator").objectReferenceValue = character.GetComponent<Animator>();
                serialized.ApplyModifiedPropertiesWithoutUndo();
                SavePrefab(page, PagePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(page); }
        }

        private static bool Visible(Transform node, Transform root)
        {
            for (; node != root; node = node.parent)
                if (!node.gameObject.activeSelf) return false;
            return true;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void CopyAsset(string source, string path)
        {
            if (!AssetDatabase.CopyAsset(source, path)) throw new InvalidOperationException($"无法复制 {source} → {path}");
        }

        private static void SavePrefab(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (!saved) throw new InvalidOperationException("无法保存 " + path);
        }
    }
}
