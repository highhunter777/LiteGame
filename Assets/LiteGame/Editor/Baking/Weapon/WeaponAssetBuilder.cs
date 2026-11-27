using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LiteFramework.Core.Logging;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Editor.Baking.Targets;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiteGame.Editor.Baking.Weapon
{
    /// <summary>
    /// 独立武器 Prefab 与角色武器挂点构建器（走 Unity AssetDatabase / PrefabUtility，不直改序列化文件）。
    /// 从原始模型目录复制所需网格/贴图/材质到 <c>Assets/LiteGame/Battle/Content/Weapons/</c> 并生成标准武器 Prefab，
    /// 同时剥离对局角色内嵌的旧步枪并校准右手挂点 <c>Socket_Weapon</c>。
    /// </summary>
    public static class WeaponAssetBuilder
    {
        private const string SourcePackRoot = "Assets/Model/Low Poly Weapons VOL.1";
        private const string WeaponsRoot = WeaponPresentationCatalog.WeaponsContentDir;
        private const string RawRoot = WeaponsRoot + "/Raw";
        private const string CollectorAssetPath = "Assets/BundleCollectorSetting.asset";

        private const string SourceM4Fbx = SourcePackRoot + "/Models/M4_8.fbx";
        private const string SourceShotgunFbx = SourcePackRoot + "/Models/Bennelli_M4.fbx";
        private const string SourceTexture = SourcePackRoot + "/Textures_Guns.png";
        private const string SourceMaterial = SourcePackRoot + "/Gun_MAT.mat";

        private const string CopiedM4Fbx = RawRoot + "/M4_8.fbx";
        private const string CopiedShotgunFbx = RawRoot + "/Bennelli_M4.fbx";
        private const string CopiedTexture = RawRoot + "/Textures_Guns.png";
        private const string CopiedMaterial = RawRoot + "/Gun_MAT.mat";

        public const string M4PrefabPath = WeaponsRoot + "/Weapon_M4.prefab";
        public const string ShotgunPrefabPath = WeaponsRoot + "/Weapon_Shotgun.prefab";

        [MenuItem("LiteGame/武器/构建独立武器与角色挂点资产")]
        public static void BuildMenu() => Log.Info(Build(), LogTag.Anim);

        [MenuItem("LiteGame/武器/重置并重建武器默认锚点")]
        public static void RebuildResetAnchorsMenu() => Log.Info(Build(resetAnchors: true), LogTag.Anim);

        public static string Build(bool resetAnchors = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("武器资产构建必须在 Edit Mode 执行");

            if (!File.Exists(SourceM4Fbx) || !File.Exists(SourceShotgunFbx)
                || !File.Exists(SourceTexture) || !File.Exists(SourceMaterial))
            {
                throw new InvalidOperationException(
                    "缺少原始武器资源包（Low Poly Weapons VOL.1），无法构建：" + SourcePackRoot);
            }

            var report = new List<string>();
            EnsureFolder(RawRoot);

            CopyIfMissingOrDifferent(SourceTexture, CopiedTexture, report);
            CopyIfMissingOrDifferent(SourceMaterial, CopiedMaterial, report);
            CopyIfMissingOrDifferent(SourceM4Fbx, CopiedM4Fbx, report);
            CopyIfMissingOrDifferent(SourceShotgunFbx, CopiedShotgunFbx, report);
            AssetDatabase.Refresh();

            // Low Poly Weapons VOL.1 原始 FBX 以分米级导出；按二次元角色臂展比例缩放到紧凑 CQB 尺寸（M4 ~0.72m，Benelli M4 ~0.79m），
            // 既保证右手贴紧握把，又让枪托止于肩窝前侧不穿后背长发。
            ConfigureFbxImportScale(CopiedM4Fbx, 0.098f, report);
            ConfigureFbxImportScale(CopiedShotgunFbx, 0.104f, report);

            Material gunMat = RebindCopiedMaterial(report);

            // 先从角色 AimIdle t=0 采样胸腔肩窝、左右手旋转与腕→掌偏移，再校准角色挂点与武器锚点。
            CalibrateCharacterAndSampleHands(
                out Quaternion rightHandInSocketRot, out Vector3 rightWristToPalmInSocket,
                out Quaternion leftHandInSocketRot, out Vector3 leftWristToPalmInSocket,
                resetAnchors, report);

            Vector3 rightWristLocalPos = -rightWristToPalmInSocket;
            Vector3 rightElbowHintLocalPos = new Vector3(0.28f, -0.22f, -0.14f);
            Vector3 leftElbowHintLocalPos = new Vector3(-0.32f, -0.22f, 0.16f);

            // 步枪（M4_8, scale 0.098）：武器根 (0,0,0) = 握把掌心；Stock_Butt 为枪托底板，Grip_LeftHand 为护木底面反推手腕位，
            // Grip_ReloadAction 挂在 Bolt 子件下，换弹拉栓时随枪栓往复联动。
            Vector3 m4LeftWristPos = new Vector3(0f, 0.044f, 0.282f) - leftWristToPalmInSocket;
            BuildWeaponPrefab(
                prefabPath: M4PrefabPath,
                rootName: "Weapon_M4",
                fbxPath: CopiedM4Fbx,
                material: gunMat,
                visualLocalPos: new Vector3(0f, 0.042f, 0.132f),
                muzzleLocalPos: new Vector3(0f, 0.096f, 0.469f),
                stockButtLocalPos: new Vector3(0f, 0.057f, -0.251f),
                rightHandLocalPos: rightWristLocalPos,
                rightHandLocalRot: rightHandInSocketRot,
                rightWristToPalmInSocket: rightWristToPalmInSocket,
                rightElbowHintLocalPos: rightElbowHintLocalPos,
                reloadActionParentName: "Bolt",
                reloadActionFallbackLocalPos: new Vector3(0.035f, 0.115f, 0.03f) - rightWristToPalmInSocket,
                reloadActionLocalRot: Quaternion.Euler(0f, 180f, 0f) * rightHandInSocketRot,
                leftHandParentName: null,
                leftHandLocalPos: m4LeftWristPos,
                leftHandLocalRot: leftHandInSocketRot,
                leftWristToPalmInSocket: leftWristToPalmInSocket,
                leftElbowHintLocalPos: leftElbowHintLocalPos,
                preserveExistingAnchors: !resetAnchors,
                report: report);

            // 霰弹枪（Bennelli_M4, scale 0.104）：武器根 (0,0,0) = 握把掌心；Grip_LeftHand 挂在 Pump 子件下随拉栓联动，
            // Grip_ReloadAction 位于机匣右侧抛壳口/填弹口处。
            BuildWeaponPrefab(
                prefabPath: ShotgunPrefabPath,
                rootName: "Weapon_Shotgun",
                fbxPath: CopiedShotgunFbx,
                material: gunMat,
                visualLocalPos: new Vector3(0f, 0.072f, 0.145f),
                muzzleLocalPos: new Vector3(0f, 0.082f, 0.532f),
                stockButtLocalPos: new Vector3(0f, 0.007f, -0.258f),
                rightHandLocalPos: rightWristLocalPos,
                rightHandLocalRot: rightHandInSocketRot,
                rightWristToPalmInSocket: rightWristToPalmInSocket,
                rightElbowHintLocalPos: rightElbowHintLocalPos,
                reloadActionParentName: null,
                reloadActionFallbackLocalPos: new Vector3(0.030f, 0.055f, 0.08f) - rightWristToPalmInSocket,
                reloadActionLocalRot: rightHandInSocketRot,
                leftHandParentName: "Pump",
                leftHandLocalPos: Vector3.zero,
                leftHandLocalRot: Quaternion.Euler(0f, 180f, 0f) * leftHandInSocketRot,
                leftWristToPalmInSocket: leftWristToPalmInSocket,
                leftElbowHintLocalPos: leftElbowHintLocalPos,
                preserveExistingAnchors: !resetAnchors,
                report: report);

            EnsureWeaponsCollectorGroup(report);
            AssetDatabase.SaveAssets();
            return string.Join("\n", report);
        }

        private static void CopyIfMissingOrDifferent(string src, string dst, List<string> report)
        {
            byte[] srcBytes = File.ReadAllBytes(src);
            if (File.Exists(dst))
            {
                byte[] dstBytes = File.ReadAllBytes(dst);
                if (srcBytes.Length == dstBytes.Length && srcBytes.AsSpan().SequenceEqual(dstBytes))
                {
                    report.Add("unchanged " + dst);
                    return;
                }
            }
            string dir = Path.GetDirectoryName(dst);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(dst, srcBytes);
            report.Add("copied " + dst);
        }

        private static void ConfigureFbxImportScale(string fbxPath, float globalScale, List<string> report)
        {
            if (AssetImporter.GetAtPath(fbxPath) is not ModelImporter importer)
                throw new InvalidOperationException("无法读取武器 FBX ModelImporter：" + fbxPath);

            if (Mathf.Abs(importer.globalScale - globalScale) > 1e-4f)
            {
                importer.globalScale = globalScale;
                importer.SaveAndReimport();
                report.Add($"scaled {fbxPath} -> globalScale={globalScale:F3}");
            }
        }

        private static Material RebindCopiedMaterial(List<string> report)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CopiedTexture);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CopiedMaterial);
            if (tex == null || mat == null)
                throw new InvalidOperationException("复制后的武器材质或贴图载入失败：" + CopiedMaterial);

            bool changed = false;
            if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != tex)
            {
                mat.SetTexture("_BaseMap", tex);
                changed = true;
            }
            if (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != tex)
            {
                mat.SetTexture("_MainTex", tex);
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
                report.Add("rebound " + CopiedMaterial);
            }
            return mat;
        }

        private static void CalibrateCharacterAndSampleHands(
            out Quaternion rightHandInSocketRot, out Vector3 rightWristToPalmInSocket,
            out Quaternion leftHandInSocketRot, out Vector3 leftWristToPalmInSocket,
            bool resetAnchors, List<string> report)
        {
            string prefabPath = NativeAnimatorContract.ViewPrefabPath;
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null)
                throw new InvalidOperationException("角色 prefab 载入失败：" + prefabPath);

            try
            {
                var animator = contents.GetComponent<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                    throw new InvalidOperationException("角色缺少人形 Animator：" + prefabPath);

                AnimationClip aimIdle = BakeTargets.LoadReferenceClip();
                if (aimIdle == null)
                    throw new InvalidOperationException("缺少参考片段 AimIdle");

                aimIdle.SampleAnimation(contents, 0f);
                Physics.SyncTransforms();

                Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                Transform upperArmR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Transform midR = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                Transform handL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                Transform midL = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
                if (chest == null || upperArmR == null || handR == null || handL == null)
                    throw new InvalidOperationException("角色缺少胸腔/肩/左右手人形骨映射");

                // 1. 校准右手 Socket_Weapon（随动画模式）：精准落在右手掌心（hand_r 到中指根 55% 处）。
                Transform existingMuzzle = BakeTargets.FindDeep(contents.transform, "Muzzle");
                Vector3 aimForward = existingMuzzle != null && existingMuzzle.forward.sqrMagnitude > 0.01f
                    ? existingMuzzle.forward.normalized
                    : Vector3.forward;
                Quaternion desiredSocketWorldRot = Quaternion.LookRotation(aimForward, Vector3.up);
                Vector3 desiredSocketWorldPos = midR != null
                    ? Vector3.Lerp(handR.position, midR.position, 0.55f)
                    : handR.position + desiredSocketWorldRot * new Vector3(0.004f, 0.006f, 0.037f);

                Quaternion socketLocalRot = Quaternion.Inverse(handR.rotation) * desiredSocketWorldRot;
                Vector3 socketLocalPos = handR.InverseTransformPoint(desiredSocketWorldPos);

                rightHandInSocketRot = Quaternion.Inverse(desiredSocketWorldRot) * handR.rotation;
                rightWristToPalmInSocket = Quaternion.Inverse(desiredSocketWorldRot) * (desiredSocketWorldPos - handR.position);
                leftHandInSocketRot = Quaternion.Inverse(desiredSocketWorldRot) * handL.rotation;
                leftWristToPalmInSocket = midL != null
                    ? Quaternion.Inverse(desiredSocketWorldRot) * (midL.position - handL.position)
                    : new Vector3(0.045f, 0f, 0.05f);

                // 2. 校准胸腔 WeaponPivot + Shoulder_Pocket（肩托模式）：位于右肩关节前侧 7.2cm、略外偏，
                // 使所有枪械的 Stock_Butt 永远止于肩窝前侧，从几何上杜绝枪托伸入后背长发。
                Vector3 desiredPivotWorldPos = upperArmR.position + desiredSocketWorldRot * new Vector3(0.023f, -0.010f, 0.072f);
                Vector3 pivotLocalPos = chest.InverseTransformPoint(desiredPivotWorldPos);
                Quaternion pivotLocalRot = Quaternion.Inverse(chest.rotation) * desiredSocketWorldRot;

                // 重新打开干净的 prefab（避免 SampleAnimation 污染骨骼绑定姿势）写入 Socket、WeaponPivot 并剥离旧枪。
                PrefabUtility.UnloadPrefabContents(contents);
                contents = PrefabUtility.LoadPrefabContents(prefabPath);
                animator = contents.GetComponent<Animator>();
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                handR = animator.GetBoneTransform(HumanBodyBones.RightHand);

                bool dirty = false;
                Transform oldRifle = BakeTargets.FindDeep(contents.transform, "Weapon_Rifle");
                if (oldRifle != null)
                {
                    Object.DestroyImmediate(oldRifle.gameObject);
                    report.Add("removed Weapon_Rifle from " + prefabPath);
                    dirty = true;
                }

                Transform socket = EnsureChildTransform(handR, WeaponMounts.WeaponSocketName,
                    socketLocalPos, socketLocalRot, overwriteExisting: resetAnchors, ref dirty);
                Transform pivot = EnsureChildTransform(chest, WeaponMounts.WeaponPivotName,
                    pivotLocalPos, pivotLocalRot, overwriteExisting: resetAnchors, ref dirty);
                EnsureChildTransform(pivot, WeaponMounts.ShoulderPocketName,
                    Vector3.zero, Quaternion.identity, overwriteExisting: resetAnchors, ref dirty);

                // 清理旧挂在右手 Socket 下的 MC2 胶囊，改为挂在胸腔 WeaponPivot 上覆盖肩托区。
                Transform oldSocketCap = socket.Find("Magica Capsule Collider (Socket_Weapon)");
                if (oldSocketCap != null)
                {
                    Object.DestroyImmediate(oldSocketCap.gameObject);
                    dirty = true;
                }
                EnsureMagicaWeaponStockCollider(contents, pivot, ref dirty, report);

                if (dirty)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                    report.Add("updated " + prefabPath + " (" + WeaponMounts.WeaponSocketName + ", " + WeaponMounts.WeaponPivotName + ")");
                }
                else
                {
                    report.Add("unchanged " + prefabPath);
                }
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static Transform EnsureChildTransform(Transform parent, string name,
            Vector3 localPos, Quaternion localRot, bool overwriteExisting, ref bool dirty)
        {
            Transform child = parent.Find(name);
            bool created = child == null;
            if (created)
            {
                var go = new GameObject(name);
                child = go.transform;
                child.SetParent(parent, false);
                dirty = true;
            }
            if ((created || overwriteExisting)
                && ((child.localPosition - localPos).sqrMagnitude > 1e-8f
                    || Quaternion.Angle(child.localRotation, localRot) > 1e-3f
                    || (child.localScale - Vector3.one).sqrMagnitude > 1e-8f))
            {
                child.localPosition = localPos;
                child.localRotation = localRot;
                child.localScale = Vector3.one;
                dirty = true;
            }
            return child;
        }

        /// <summary>
        /// 若角色挂载了 Magica Cloth 2，则在 <c>Socket_Weapon</c> 枪托区挂 1 个 <c>MagicaCapsuleCollider</c>
        /// 并登记到角色的 <c>MagicaCloth</c> 碰撞体列表，使长发自然被枪托拨开（切枪无需增删碰撞体）。
        /// 通过反射 + SerializedObject 配置，不引入对第三方程序集的硬编译依赖。
        /// </summary>
        private static void EnsureMagicaWeaponStockCollider(GameObject prefabRoot, Transform pivot,
            ref bool dirty, List<string> report)
        {
            Type capsuleType = Type.GetType("MagicaCloth2.MagicaCapsuleCollider, MagicaClothV2");
            Type clothType = Type.GetType("MagicaCloth2.MagicaCloth, MagicaClothV2");
            if (capsuleType == null || clothType == null || pivot == null) return;

            Component cloth = prefabRoot.GetComponentInChildren(clothType, true);
            if (cloth == null) return;

            const string colliderNodeName = "Magica Capsule Collider (WeaponPivot)";
            Transform colNode = pivot.Find(colliderNodeName);
            if (colNode == null)
            {
                var go = new GameObject(colliderNodeName);
                colNode = go.transform;
                colNode.SetParent(pivot, false);
                colNode.localPosition = Vector3.zero;
                colNode.localRotation = Quaternion.identity;
                colNode.localScale = Vector3.one;
                dirty = true;
            }

            Component capsule = colNode.GetComponent(capsuleType);
            if (capsule == null)
            {
                capsule = colNode.gameObject.AddComponent(capsuleType);
                dirty = true;
            }

            var capSo = new SerializedObject(capsule);
            SerializedProperty centerProp = capSo.FindProperty("center");
            SerializedProperty sizeProp = capSo.FindProperty("size");
            SerializedProperty dirProp = capSo.FindProperty("direction");
            SerializedProperty alignedProp = capSo.FindProperty("alignedOnCenter");
            Vector3 wantCenter = new Vector3(0f, 0.01f, 0.12f);
            Vector3 wantSize = new Vector3(0.055f, 0.055f, 0.28f);
            if (centerProp != null && (centerProp.vector3Value - wantCenter).sqrMagnitude > 1e-6f)
            {
                centerProp.vector3Value = wantCenter;
                dirty = true;
            }
            if (sizeProp != null && (sizeProp.vector3Value - wantSize).sqrMagnitude > 1e-6f)
            {
                sizeProp.vector3Value = wantSize;
                dirty = true;
            }
            if (dirProp != null && dirProp.enumValueIndex != 2)
            {
                dirProp.enumValueIndex = 2; // Z 轴沿枪托前后方向
                dirty = true;
            }
            if (alignedProp != null && !alignedProp.boolValue)
            {
                alignedProp.boolValue = true;
                dirty = true;
            }
            capSo.ApplyModifiedPropertiesWithoutUndo();

            var clothSo = new SerializedObject(cloth);
            SerializedProperty list = clothSo.FindProperty("serializeData.colliderCollisionConstraint.colliderList");
            if (list == null) return;

            // 先清理可能已销毁的空引用槽，避免残留 null 项。
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    list.DeleteArrayElementAtIndex(i);
                    dirty = true;
                }
            }

            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == capsule)
                {
                    clothSo.ApplyModifiedPropertiesWithoutUndo();
                    return;
                }
            }

            int idx = list.arraySize;
            list.InsertArrayElementAtIndex(idx);
            list.GetArrayElementAtIndex(idx).objectReferenceValue = capsule;
            clothSo.ApplyModifiedPropertiesWithoutUndo();
            dirty = true;
            report.Add("registered " + colliderNodeName + " to MagicaCloth");
        }

        private struct SavedPose
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
        }

        private static Dictionary<string, SavedPose> CaptureExistingAnchors(string prefabPath)
        {
            var saved = new Dictionary<string, SavedPose>(8);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing == null) return saved;

            string[] names =
            {
                "Visual",
                "Muzzle",
                WeaponMounts.StockButtName,
                WeaponHandIkDriver.RightHandAnchorName,
                WeaponHandIkDriver.RightElbowHintName,
                WeaponHandIkDriver.ReloadActionAnchorName,
                WeaponHandIkDriver.LeftHandAnchorName,
                WeaponHandIkDriver.LeftElbowHintName,
            };

            foreach (string name in names)
            {
                Transform t = BakeTargets.FindDeep(existing.transform, name);
                if (t != null)
                    saved[name] = new SavedPose { Position = t.localPosition, Rotation = t.localRotation, Scale = t.localScale };
            }
            return saved;
        }

        private static void ApplySavedPose(Transform target, Dictionary<string, SavedPose> saved)
        {
            if (target == null || saved == null) return;
            if (saved.TryGetValue(target.name, out SavedPose pose))
            {
                target.localPosition = pose.Position;
                target.localRotation = pose.Rotation;
                if (string.Equals(target.name, "Visual", StringComparison.Ordinal) && pose.Scale.sqrMagnitude > 1e-6f)
                    target.localScale = pose.Scale;
            }
        }

        private static void BuildWeaponPrefab(string prefabPath, string rootName, string fbxPath, Material material,
            Vector3 visualLocalPos, Vector3 muzzleLocalPos, Vector3 stockButtLocalPos,
            Vector3 rightHandLocalPos, Quaternion rightHandLocalRot, Vector3 rightWristToPalmInSocket,
            Vector3 rightElbowHintLocalPos,
            string reloadActionParentName, Vector3 reloadActionFallbackLocalPos, Quaternion reloadActionLocalRot,
            string leftHandParentName, Vector3 leftHandLocalPos, Quaternion leftHandLocalRot,
            Vector3 leftWristToPalmInSocket, Vector3 leftElbowHintLocalPos,
            bool preserveExistingAnchors, List<string> report)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) throw new InvalidOperationException("武器 FBX 载入失败：" + fbxPath);

            Dictionary<string, SavedPose> saved = preserveExistingAnchors ? CaptureExistingAnchors(prefabPath) : null;

            var root = new GameObject(rootName);
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = visualLocalPos;
                // VOL.1 原始模型枪口朝 -Z，统一绕 Y 轴旋转 180° 使标准武器空间 +Z 为枪口前向。
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                visual.transform.localScale = Vector3.one;
                ApplySavedPose(visual.transform, saved);

                foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = renderer.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = material;
                    renderer.sharedMaterials = mats;
                }

                var muzzle = new GameObject("Muzzle");
                muzzle.transform.SetParent(root.transform, false);
                muzzle.transform.localPosition = muzzleLocalPos;
                muzzle.transform.localRotation = Quaternion.identity;
                ApplySavedPose(muzzle.transform, saved);

                var stockButt = new GameObject(WeaponMounts.StockButtName);
                stockButt.transform.SetParent(root.transform, false);
                stockButt.transform.localPosition = stockButtLocalPos;
                stockButt.transform.localRotation = Quaternion.identity;
                ApplySavedPose(stockButt.transform, saved);

                var rightHand = new GameObject(WeaponHandIkDriver.RightHandAnchorName);
                rightHand.transform.SetParent(root.transform, false);
                rightHand.transform.localPosition = rightHandLocalPos;
                rightHand.transform.localRotation = rightHandLocalRot;
                ApplySavedPose(rightHand.transform, saved);

                var rightHint = new GameObject(WeaponHandIkDriver.RightElbowHintName);
                rightHint.transform.SetParent(root.transform, false);
                rightHint.transform.localPosition = rightElbowHintLocalPos;
                rightHint.transform.localRotation = Quaternion.identity;
                ApplySavedPose(rightHint.transform, saved);

                Transform reloadParent = string.IsNullOrEmpty(reloadActionParentName)
                    ? root.transform
                    : BakeTargets.FindDeep(visual.transform, reloadActionParentName) ?? root.transform;
                var reloadAction = new GameObject(WeaponHandIkDriver.ReloadActionAnchorName);
                reloadAction.transform.SetParent(reloadParent, false);
                if (reloadParent != root.transform && reloadParent.TryGetComponent<Renderer>(out Renderer boltRenderer))
                {
                    Bounds bb = boltRenderer.bounds;
                    Vector3 palmWorld = new Vector3(bb.max.x + 0.012f, bb.center.y, bb.center.z);
                    Vector3 wristWorld = palmWorld - rightWristToPalmInSocket;
                    reloadAction.transform.localPosition = reloadParent.InverseTransformPoint(wristWorld);
                }
                else
                {
                    reloadAction.transform.localPosition = reloadActionFallbackLocalPos;
                }
                reloadAction.transform.localRotation = reloadActionLocalRot;
                ApplySavedPose(reloadAction.transform, saved);

                Transform leftParent = string.IsNullOrEmpty(leftHandParentName)
                    ? root.transform
                    : BakeTargets.FindDeep(visual.transform, leftHandParentName) ?? root.transform;

                var leftHand = new GameObject(WeaponHandIkDriver.LeftHandAnchorName);
                leftHand.transform.SetParent(leftParent, false);
                if (leftParent != root.transform && leftParent.TryGetComponent<Renderer>(out Renderer partRenderer))
                {
                    // 取泵柄底面中心作为期望掌心点，减去腕→掌偏移后得到左手腕锚点，防止手腕穿入泵柄。
                    Bounds b = partRenderer.bounds;
                    Vector3 palmWorld = new Vector3(b.center.x, b.min.y - 0.008f, b.center.z);
                    Vector3 wristWorld = palmWorld - leftWristToPalmInSocket;
                    leftHand.transform.localPosition = leftParent.InverseTransformPoint(wristWorld);
                }
                else
                {
                    leftHand.transform.localPosition = leftHandLocalPos;
                }
                leftHand.transform.localRotation = leftHandLocalRot;
                ApplySavedPose(leftHand.transform, saved);

                var leftHint = new GameObject(WeaponHandIkDriver.LeftElbowHintName);
                leftHint.transform.SetParent(root.transform, false);
                leftHint.transform.localPosition = leftElbowHintLocalPos;
                leftHint.transform.localRotation = Quaternion.identity;
                ApplySavedPose(leftHint.transform, saved);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                report.Add(saved != null && saved.Count > 0
                    ? "written " + prefabPath + " (preserved tuned anchors)"
                    : "written " + prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void EnsureWeaponsCollectorGroup(List<string> report)
        {
            var setting = AssetDatabase.LoadAssetAtPath<ScriptableObject>(CollectorAssetPath);
            if (setting == null)
            {
                report.Add("warn: missing " + CollectorAssetPath);
                return;
            }

            var so = new SerializedObject(setting);
            SerializedProperty packages = so.FindProperty("Packages");
            if (packages == null || packages.arraySize == 0) return;
            SerializedProperty groups = packages.GetArrayElementAtIndex(0).FindPropertyRelative("Groups");
            if (groups == null) return;

            for (int i = 0; i < groups.arraySize; i++)
            {
                SerializedProperty g = groups.GetArrayElementAtIndex(i);
                if (g.FindPropertyRelative("GroupName").stringValue == "Weapons")
                {
                    report.Add("unchanged collector group Weapons");
                    return;
                }
            }

            int idx = groups.arraySize;
            groups.InsertArrayElementAtIndex(idx);
            SerializedProperty newGroup = groups.GetArrayElementAtIndex(idx);
            newGroup.FindPropertyRelative("GroupName").stringValue = "Weapons";
            newGroup.FindPropertyRelative("GroupDesc").stringValue = "独立武器视图 prefab（从 Low Poly Weapons VOL.1 复制制作）";
            newGroup.FindPropertyRelative("AssetTags").stringValue = string.Empty;
            newGroup.FindPropertyRelative("ActiveRuleName").stringValue = "EnableGroup";

            SerializedProperty collectors = newGroup.FindPropertyRelative("Collectors");
            collectors.ClearArray();
            collectors.InsertArrayElementAtIndex(0);
            SerializedProperty c = collectors.GetArrayElementAtIndex(0);
            c.FindPropertyRelative("CollectPath").stringValue = WeaponsRoot;
            c.FindPropertyRelative("CollectorGUID").stringValue = AssetDatabase.AssetPathToGUID(WeaponsRoot);
            c.FindPropertyRelative("CollectorType").intValue = 0;
            c.FindPropertyRelative("AddressRuleName").stringValue = "AddressByFileName";
            c.FindPropertyRelative("PackRuleName").stringValue = "PackDirectory";
            c.FindPropertyRelative("FilterRuleName").stringValue = "CollectAll";
            c.FindPropertyRelative("AssetTags").stringValue = string.Empty;
            c.FindPropertyRelative("UserData").stringValue = string.Empty;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(setting);
            AssetDatabase.SaveAssetIfDirty(setting);
            report.Add("added collector group Weapons -> " + WeaponsRoot);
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
