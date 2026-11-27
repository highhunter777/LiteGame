using System;
using System.Collections.Generic;
using System.IO;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Editor.Baking.Targets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiteGame.Editor.Baking.Weapon
{
    /// <summary>
    /// 武器持枪锚点实时校准窗口（Scene 所见即所得预览 + 多动画播放/拖帧 + 一键写回 Prefab）：
    /// 支持一键切换到专用亮光棚拍场景（WeaponAnchorPreview.unity），在 Scene 中临时实例化角色与选中武器
    /// （HideFlags.DontSave，不污染场景），实时运行与运行时一致的肩托/随手摆放与双手 TwoBoneIkSolver，
    /// 并支持切换任意动画片段与实时播放/逐帧拖动检查握持效果。
    /// </summary>
    public sealed class WeaponGripCalibratorWindow : EditorWindow
    {
        public const string PreviewScenePath = "Assets/LiteGame/Editor/Baking/Weapon/WeaponAnchorPreview.unity";
        private const string ScopeEyeAnchorName = "ScopeEyeAnchor";

        private enum ControllerArchetype
        {
            Rifle = 0,
            Shotgun = 1,
            Pistol = 2,
        }

        private enum WeaponMountMode
        {
            AutoByClip = 0,
            AdsShouldered = 1,
            FollowRightHand = 2,
            ReloadLeftHandFree = 3,
            ReloadRightHandFree = 4,
        }

        private static readonly string[] ArchetypeLabels =
        {
            "步枪 / 机枪 / 狙击 (CombatGirls)",
            "霰弹枪 (CombatGirls_Shotgun)",
            "手枪 (CombatGirls_Pistol)",
        };

        private static readonly string[] MountModeLabels =
        {
            "自动（Reload 放开换弹手，Aim 肩托，其余随右手）",
            "强制肩托 (AdsShouldered)",
            "强制随右手 (FollowRightHand)",
            "换弹：左手播动画 / 右手端枪 (LeftFree)",
            "换弹：右手播动画 / 左手托枪 (RightFree)",
        };

        private static readonly string[] PreferredClipOrder =
        {
            NativeAnimatorContract.AimIdleClip,
            NativeAnimatorContract.IdleClip,
            NativeAnimatorContract.ReloadClip,
            NativeAnimatorContract.AimForwardClip,
            NativeAnimatorContract.AimBackClip,
            NativeAnimatorContract.AimLeftClip,
            NativeAnimatorContract.AimRightClip,
            NativeAnimatorContract.WalkClip,
            NativeAnimatorContract.RunClip,
            NativeAnimatorContract.TakeGunClip,
            NativeAnimatorContract.DeathClip,
        };

        private static readonly string[] SavedWeaponAnchorNames =
        {
            "Visual",
            "Muzzle",
            WeaponMounts.StockButtName,
            WeaponHandIkDriver.RightHandAnchorName,
            WeaponHandIkDriver.RightElbowHintName,
            WeaponHandIkDriver.ReloadActionAnchorName,
            WeaponHandIkDriver.LeftHandAnchorName,
            WeaponHandIkDriver.LeftHandIdleAnchorName,
            WeaponHandIkDriver.LeftHandRunAnchorName,
            WeaponHandIkDriver.LeftElbowHintName,
            ScopeEyeAnchorName,
        };

        private readonly List<string> _weaponPaths = new List<string>();
        private string[] _weaponLabels = Array.Empty<string>();
        private int _selectedWeaponIndex;
        private GameObject _customWeaponPrefab;

        private ControllerArchetype _archetype = ControllerArchetype.Rifle;
        private readonly List<AnimationClip> _availableClips = new List<AnimationClip>();
        private string[] _clipLabels = Array.Empty<string>();
        private int _selectedClipIndex;

        private WeaponMountMode _mountMode = WeaponMountMode.AutoByClip;
        private bool _autoSwitchPreviewScene = true;
        private bool _enableRightIk = true;
        private bool _enableLeftIk = true;
        private bool _showGizmos = true;
        private bool _scaleSyncAnchors = true;

        private bool _isPlayingAnimation;
        private float _normalizedTime;
        private float _playbackSpeed = 1f;
        private double _lastUpdateTime;

        private Vector2 _scrollPos;
        private string _statusMessage = "点击「开启 Scene 预览」会自动切到亮光棚拍场景，并支持切换武器与多动画播放检查锚点。";

        private GameObject _previewRoot;
        private GameObject _previewChar;
        private Animator _previewAnimator;
        private GameObject _previewWeapon;
        private string _previewWeaponAssetPath;

        private Transform _socket;
        private Transform _pivot;
        private Transform _shoulderPocket;
        private Transform _stockButt;
        private Transform _visual;
        private Transform _muzzle;
        private Transform _scopeEyeAnchor;
        private Transform _gripRight;
        private Transform _hintRight;
        private Transform _gripReloadAction;
        private Transform _gripLeft;
        private Transform _gripLeftIdle;
        private Transform _gripLeftRun;
        private Transform _hintLeft;
        private Transform _rightUpper, _rightLower, _rightHand;
        private Transform _leftUpper, _leftLower, _leftHand;

        [MenuItem("LiteGame/武器/持枪锚点校准")]
        public static void Open()
        {
            var win = GetWindow<WeaponGripCalibratorWindow>("持枪锚点校准");
            win.minSize = new Vector2(360f, 560f);
            win.Show();
        }

        [MenuItem("LiteGame/武器/打开亮光调锚点场景")]
        public static void OpenPreviewSceneMenu()
        {
            if (OpenPreviewSceneInteractive())
                Open();
        }

        private void OnEnable()
        {
            RefreshWeaponList();
            SyncArchetypeFromCurrentWeapon();
            RefreshClipsForArchetype();
            _lastUpdateTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            SceneView.duringSceneGui += OnSceneGui;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            SceneView.duringSceneGui -= OnSceneGui;
            DestroyPreview();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                DestroyPreview();
        }

        private void RefreshWeaponList()
        {
            _weaponPaths.Clear();
            string dir = WeaponPresentationCatalog.WeaponsContentDir;
            if (Directory.Exists(dir))
            {
                foreach (string file in Directory.GetFiles(dir, "*.prefab", SearchOption.TopDirectoryOnly))
                    _weaponPaths.Add(file.Replace('\\', '/'));
            }
            _weaponPaths.Sort(StringComparer.OrdinalIgnoreCase);

            _weaponLabels = new string[_weaponPaths.Count];
            for (int i = 0; i < _weaponPaths.Count; i++)
                _weaponLabels[i] = Path.GetFileNameWithoutExtension(_weaponPaths[i]);

            if (_selectedWeaponIndex >= _weaponPaths.Count)
                _selectedWeaponIndex = 0;
        }

        private string CurrentWeaponPath()
        {
            if (_customWeaponPrefab != null)
                return AssetDatabase.GetAssetPath(_customWeaponPrefab);
            if (_selectedWeaponIndex >= 0 && _selectedWeaponIndex < _weaponPaths.Count)
                return _weaponPaths[_selectedWeaponIndex];
            return null;
        }

        private void SyncArchetypeFromCurrentWeapon()
        {
            string path = CurrentWeaponPath();
            if (string.IsNullOrEmpty(path)) return;
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.IndexOf("Shotgun", StringComparison.OrdinalIgnoreCase) >= 0)
                _archetype = ControllerArchetype.Shotgun;
            else if (name.IndexOf("M1911", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Pistol", StringComparison.OrdinalIgnoreCase) >= 0)
                _archetype = ControllerArchetype.Pistol;
            else
                _archetype = ControllerArchetype.Rifle;
        }

        private string CurrentControllerPath()
        {
            switch (_archetype)
            {
                case ControllerArchetype.Shotgun:
                    return NativeAnimatorContract.ShotgunOverridePath;
                case ControllerArchetype.Pistol:
                    return NativeAnimatorContract.PistolOverridePath;
                default:
                    return NativeAnimatorContract.ControllerPath;
            }
        }

        private void RefreshClipsForArchetype()
        {
            string previousClipName = GetSelectedClip()?.name;
            _availableClips.Clear();

            var seen = new HashSet<AnimationClip>();
            string controllerPath = CurrentControllerPath();
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            if (controller == null)
                controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BakeTargets.ControllerPath);

            if (controller != null)
            {
                foreach (AnimationClip clip in controller.animationClips)
                {
                    if (clip != null && seen.Add(clip))
                        _availableClips.Add(clip);
                }
            }

            if (_availableClips.Count == 0)
            {
                AnimationClip fallback = BakeTargets.LoadReferenceClip();
                if (fallback != null)
                    _availableClips.Add(fallback);
            }

            _availableClips.Sort(CompareClips);

            _clipLabels = new string[_availableClips.Count];
            int restoredIndex = -1;
            for (int i = 0; i < _availableClips.Count; i++)
            {
                AnimationClip clip = _availableClips[i];
                _clipLabels[i] = $"{clip.name}  ({clip.length:0.00}s)";
                if (!string.IsNullOrEmpty(previousClipName)
                    && string.Equals(clip.name, previousClipName, StringComparison.Ordinal))
                    restoredIndex = i;
            }

            _selectedClipIndex = restoredIndex >= 0 ? restoredIndex : 0;
        }

        private static int CompareClips(AnimationClip a, AnimationClip b)
        {
            int rankA = ClipOrderRank(a != null ? a.name : string.Empty);
            int rankB = ClipOrderRank(b != null ? b.name : string.Empty);
            if (rankA != rankB) return rankA.CompareTo(rankB);
            return string.Compare(a != null ? a.name : string.Empty,
                b != null ? b.name : string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        private static int ClipOrderRank(string clipName)
        {
            for (int i = 0; i < PreferredClipOrder.Length; i++)
            {
                if (string.Equals(PreferredClipOrder[i], clipName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return PreferredClipOrder.Length;
        }

        private AnimationClip GetSelectedClip()
        {
            if (_selectedClipIndex >= 0 && _selectedClipIndex < _availableClips.Count)
                return _availableClips[_selectedClipIndex];
            return null;
        }

        private static bool IsInPreviewScene()
        {
            Scene active = SceneManager.GetActiveScene();
            return active.IsValid()
                && string.Equals(active.path.Replace('\\', '/'), PreviewScenePath, StringComparison.OrdinalIgnoreCase);
        }

        private static bool OpenPreviewSceneInteractive()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return false;

            if (IsInPreviewScene())
            {
                EnsureSceneViewLightingOn();
                return true;
            }

            if (!File.Exists(PreviewScenePath))
                return false;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            EditorSceneManager.OpenScene(PreviewScenePath, OpenSceneMode.Single);
            EnsureSceneViewLightingOn();
            return true;
        }

        private static void EnsureSceneViewLightingOn()
        {
            if (SceneView.lastActiveSceneView == null) return;
            SceneView.lastActiveSceneView.sceneLighting = true;
            SceneView.lastActiveSceneView.Repaint();
        }

        private void OnGUI()
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(_scrollPos);
            _scrollPos = scroll.scrollPosition;

            DrawSceneSection();
            EditorGUILayout.Space(6f);
            DrawWeaponAndAnimationSection();
            EditorGUILayout.Space(6f);
            DrawPreviewActionButtons();
            EditorGUILayout.Space(8f);
            DrawAnchorSelectionSection();
            EditorGUILayout.Space(8f);
            DrawSaveSection();
            EditorGUILayout.Space(8f);
            EditorGUILayout.HelpBox(_statusMessage, MessageType.Info);
        }

        private void DrawSceneSection()
        {
            EditorGUILayout.LabelField("0. 预览场景（亮光棚拍）", EditorStyles.boldLabel);
            bool inStudio = IsInPreviewScene();
            using (new EditorGUILayout.HorizontalScope())
            {
                _autoSwitchPreviewScene = EditorGUILayout.ToggleLeft("开启预览时自动切到亮光场景", _autoSwitchPreviewScene);
                using (new EditorGUI.DisabledScope(inStudio || !File.Exists(PreviewScenePath)))
                {
                    if (GUILayout.Button(inStudio ? "已在亮光场景" : "打开亮光场景", GUILayout.Width(104f)))
                    {
                        if (OpenPreviewSceneInteractive())
                            _statusMessage = "已切换到亮光调锚点场景（WeaponAnchorPreview.unity）。";
                    }
                }
            }
        }

        private void DrawWeaponAndAnimationSection()
        {
            EditorGUILayout.LabelField("1. 武器与动画预览", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (_weaponLabels.Length > 0)
                {
                    int next = EditorGUILayout.Popup("武器目录", _selectedWeaponIndex, _weaponLabels);
                    if (next != _selectedWeaponIndex)
                    {
                        _selectedWeaponIndex = next;
                        _customWeaponPrefab = null;
                        SyncArchetypeFromCurrentWeapon();
                        RefreshClipsForArchetype();
                        if (_previewRoot != null) StartPreview();
                    }
                }
                if (GUILayout.Button("刷新", GUILayout.Width(48f)))
                {
                    RefreshWeaponList();
                    RefreshClipsForArchetype();
                }
            }

            var custom = (GameObject)EditorGUILayout.ObjectField("或拖入武器 Prefab", _customWeaponPrefab, typeof(GameObject), false);
            if (custom != _customWeaponPrefab)
            {
                _customWeaponPrefab = custom;
                SyncArchetypeFromCurrentWeapon();
                RefreshClipsForArchetype();
                if (_previewRoot != null && _customWeaponPrefab != null) StartPreview();
            }

            ControllerArchetype nextArch = (ControllerArchetype)EditorGUILayout.Popup("动作套组", (int)_archetype, ArchetypeLabels);
            if (nextArch != _archetype)
            {
                _archetype = nextArch;
                RefreshClipsForArchetype();
                ApplyPreviewPose();
            }

            if (_clipLabels.Length > 0)
            {
                int nextClip = EditorGUILayout.Popup("预览动画", _selectedClipIndex, _clipLabels);
                if (nextClip != _selectedClipIndex)
                {
                    _selectedClipIndex = nextClip;
                    _normalizedTime = 0f;
                    ApplyPreviewPose();
                }
            }

            _mountMode = (WeaponMountMode)EditorGUILayout.Popup("武器挂载模式", (int)_mountMode, MountModeLabels);

            AnimationClip currentClip = GetSelectedClip();
            using (new EditorGUI.DisabledScope(currentClip == null))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(_isPlayingAnimation ? "暂停" : "播放", GUILayout.Width(64f)))
                    {
                        _isPlayingAnimation = !_isPlayingAnimation;
                        _lastUpdateTime = EditorApplication.timeSinceStartup;
                    }
                    if (GUILayout.Button("归零", GUILayout.Width(48f)))
                    {
                        _normalizedTime = 0f;
                        ApplyPreviewPose();
                    }
                    float newNorm = EditorGUILayout.Slider(_normalizedTime, 0f, 1f);
                    if (!Mathf.Approximately(newNorm, _normalizedTime))
                    {
                        _normalizedTime = newNorm;
                        _isPlayingAnimation = false;
                        ApplyPreviewPose();
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    float clipLen = currentClip != null ? currentClip.length : 0f;
                    EditorGUILayout.LabelField($"时间: {clipLen * _normalizedTime:0.00}s / {clipLen:0.00}s", GUILayout.Width(130f));
                    _playbackSpeed = EditorGUILayout.Slider("倍速", _playbackSpeed, 0.1f, 2f);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _enableRightIk = EditorGUILayout.ToggleLeft("右手 IK", _enableRightIk, GUILayout.Width(84f));
                _enableLeftIk = EditorGUILayout.ToggleLeft("左手 IK", _enableLeftIk, GUILayout.Width(84f));
                _showGizmos = EditorGUILayout.ToggleLeft("显示锚点标注", _showGizmos);
            }
        }

        private void DrawPreviewActionButtons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_previewRoot == null)
                {
                    if (GUILayout.Button("开启 Scene 预览", GUILayout.Height(28f)))
                        StartPreview();
                }
                else
                {
                    if (GUILayout.Button("重置预览", GUILayout.Height(28f)))
                        StartPreview();
                    if (GUILayout.Button("关闭预览", GUILayout.Height(28f)))
                        DestroyPreview();
                }
            }
        }

        private void DrawAnchorSelectionSection()
        {
            EditorGUILayout.LabelField("2. 快捷选中锚点（Scene 中直接拖动）", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(_previewRoot == null))
            {
                DrawWeaponScaleControls();
                EditorGUILayout.Space(4f);
                DrawSelectRow("右手握把 (Grip_RightHand)", _gripRight, "左手 Aim (Grip_LeftHand)", _gripLeft);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (_gripLeftRun != null)
                    {
                        if (GUILayout.Button("左手 Run (Grip_LeftHand_Run)"))
                            SelectAnchor(_gripLeftRun);
                    }
                    else
                    {
                        using (new EditorGUI.DisabledScope(_gripLeft == null))
                        {
                            if (GUILayout.Button("+ 创建左手 Run 锚点"))
                                CreateOptionalLeftGripAnchor(WeaponHandIkDriver.LeftHandRunAnchorName, ref _gripLeftRun);
                        }
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (_gripLeftIdle != null)
                    {
                        if (GUILayout.Button("左手 Idle (Grip_LeftHand_Idle)"))
                            SelectAnchor(_gripLeftIdle);
                    }
                    else
                    {
                        using (new EditorGUI.DisabledScope(_gripLeft == null))
                        {
                            if (GUILayout.Button("+ 创建左手 Idle 锚点"))
                                CreateOptionalLeftGripAnchor(WeaponHandIkDriver.LeftHandIdleAnchorName, ref _gripLeftIdle);
                        }
                    }

                    using (new EditorGUI.DisabledScope(_gripReloadAction == null))
                    {
                        if (GUILayout.Button("拉栓/换弹点 (Grip_ReloadAction)"))
                            SelectAnchor(_gripReloadAction);
                    }
                }
                DrawSelectRow("枪托底板 (Stock_Butt)", _stockButt, "枪口 (Muzzle)", _muzzle);
                DrawSelectRow("角色肩窝 (Shoulder_Pocket)", _shoulderPocket, "倍镜眼点 (ScopeEyeAnchor)", _scopeEyeAnchor);
                DrawSelectRow("右肘 Hint", _hintRight, "左肘 Hint", _hintLeft);
                DrawSelectRow("武器模型 (Visual)", _visual, null, null);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("聚焦武器"))
                        FrameWeaponInSceneView();
                    if (GUILayout.Button("聚焦全身"))
                        FrameCharacterInSceneView();
                }
            }
        }

        private void DrawWeaponScaleControls()
        {
            using (new EditorGUI.DisabledScope(_visual == null))
            {
                float currentScale = _visual != null ? _visual.localScale.x : 1f;
                EditorGUI.BeginChangeCheck();
                float nextScale = EditorGUILayout.Slider("模型缩放 (Visual)", currentScale, 0.3f, 2.0f);
                if (EditorGUI.EndChangeCheck() && !Mathf.Approximately(nextScale, currentScale))
                    ApplyWeaponVisualScale(nextScale);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _scaleSyncAnchors = EditorGUILayout.ToggleLeft("联动枪身锚点", _scaleSyncAnchors, GUILayout.Width(108f));
                    if (GUILayout.Button("0.75x", GUILayout.Width(48f))) ApplyWeaponVisualScale(0.75f);
                    if (GUILayout.Button("0.85x", GUILayout.Width(48f))) ApplyWeaponVisualScale(0.85f);
                    if (GUILayout.Button("1.0x", GUILayout.Width(44f))) ApplyWeaponVisualScale(1f);
                }
            }
        }

        private void ApplyWeaponVisualScale(float targetScale)
        {
            if (_previewWeapon == null || _visual == null) return;
            targetScale = Mathf.Clamp(targetScale, 0.1f, 3f);
            float oldScale = Mathf.Abs(_visual.localScale.x) > 1e-4f ? _visual.localScale.x : 1f;
            float ratio = targetScale / oldScale;

            Undo.RecordObject(_visual, "Scale Weapon Visual");
            _visual.localScale = Vector3.one * targetScale;

            if (_scaleSyncAnchors && Mathf.Abs(ratio - 1f) > 1e-5f)
            {
                _visual.localPosition *= ratio;
                Transform root = _previewWeapon.transform;
                Transform[] gunAnchors = { _muzzle, _stockButt, _gripRight, _gripLeft, _gripLeftIdle, _gripLeftRun, _gripReloadAction, _scopeEyeAnchor };
                foreach (Transform anchor in gunAnchors)
                {
                    if (anchor != null && anchor.parent == root)
                    {
                        Undo.RecordObject(anchor, "Scale Weapon Anchor");
                        anchor.localPosition *= ratio;
                    }
                }
            }

            ApplyPreviewPose();
            SceneView.RepaintAll();
        }

        private void DrawSaveSection()
        {
            EditorGUILayout.LabelField("3. 写回 Prefab", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(_previewRoot == null))
            {
                if (GUILayout.Button("保存当前武器锚点回 Prefab", GUILayout.Height(30f)))
                    SaveWeaponAnchorsToPrefab();

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("从 Prefab 还原锚点", GUILayout.Height(24f)))
                        RevertWeaponAnchorsFromPrefab();
                    if (GUILayout.Button("重置为默认 IK", GUILayout.Height(24f)))
                        ResetWeaponIkAnchorsToDefault();
                }

                if (GUILayout.Button("保存角色肩窝 (WeaponPivot / Shoulder_Pocket) 回角色 Prefab", GUILayout.Height(24f)))
                    SaveCharacterPivotToPrefab();
            }
        }

        private void RevertWeaponAnchorsFromPrefab()
        {
            if (_previewWeapon == null || string.IsNullOrEmpty(_previewWeaponAssetPath)) return;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(_previewWeaponAssetPath);
            if (prefab == null) return;

            int restored = 0;
            foreach (string anchorName in SavedWeaponAnchorNames)
            {
                Transform src = BakeTargets.FindDeep(prefab.transform, anchorName);
                Transform dst = BakeTargets.FindDeep(_previewWeapon.transform, anchorName);
                if (src == null || dst == null) continue;
                Undo.RecordObject(dst, "Revert Weapon Anchor");
                dst.localPosition = src.localPosition;
                dst.localRotation = src.localRotation;
                if (string.Equals(anchorName, "Visual", StringComparison.Ordinal))
                    dst.localScale = src.localScale;
                restored++;
            }

            ApplyPreviewPose();
            SceneView.RepaintAll();
            _statusMessage = $"已从 Prefab 还原 {restored} 个锚点（放弃未保存的改动）。";
        }

        private void ResetWeaponIkAnchorsToDefault()
        {
            if (_previewWeapon == null) return;

            GameObject m4Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponAssetBuilder.M4PrefabPath);
            Transform m4Right = m4Prefab != null ? m4Prefab.transform.Find(WeaponHandIkDriver.RightHandAnchorName) : null;
            Transform m4Left = m4Prefab != null ? m4Prefab.transform.Find(WeaponHandIkDriver.LeftHandAnchorName) : null;
            Quaternion rightRot = m4Right != null ? m4Right.localRotation : Quaternion.Euler(270.3f, 78.2f, 12.3f);
            Quaternion leftRot = m4Left != null ? m4Left.localRotation : Quaternion.Euler(18.1f, 140.5f, 356.7f);

            // 计算武器在自身局部空间下的包围盒，推算合理的握把/护木/拉栓初始落点
            Transform root = _previewWeapon.transform;
            Vector3 savedPos = root.position;
            Quaternion savedRot = root.rotation;
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds b = default;
            bool hasBounds = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds) { b = r.bounds; hasBounds = true; }
                else b.Encapsulate(r.bounds);
            }
            root.SetPositionAndRotation(savedPos, savedRot);

            float minZ = hasBounds ? b.min.z : -0.25f;
            float maxZ = hasBounds ? b.max.z : 0.45f;
            float lenZ = Mathf.Max(0.2f, maxZ - minZ);
            float centerY = hasBounds ? b.center.y : 0f;

            Vector3 rightPos = new Vector3(0.015f, centerY - 0.03f, minZ + lenZ * 0.28f);
            Vector3 leftPos = new Vector3(-0.02f, centerY - 0.02f, minZ + lenZ * 0.52f);
            Vector3 reloadPos = new Vector3(0.03f, centerY + 0.03f, minZ + lenZ * 0.30f);

            void ApplyAnchor(Transform t, Vector3 localPos, Quaternion localRot)
            {
                if (t == null) return;
                Undo.RecordObject(t, "Reset Weapon IK Anchor");
                t.localPosition = localPos;
                t.localRotation = localRot;
            }

            ApplyAnchor(_gripRight, rightPos, rightRot);
            ApplyAnchor(_gripLeft, leftPos, leftRot);
            ApplyAnchor(_gripLeftIdle, leftPos, leftRot);
            if (_gripReloadAction != null)
            {
                if (_gripReloadAction.parent == root)
                    ApplyAnchor(_gripReloadAction, reloadPos, rightRot);
                else
                    ApplyAnchor(_gripReloadAction, new Vector3(0.03f, 0.02f, 0f), Quaternion.Euler(0f, 180f, 0f) * rightRot);
            }
            ApplyAnchor(_hintRight, new Vector3(0.28f, -0.22f, -0.14f), Quaternion.identity);
            ApplyAnchor(_hintLeft, new Vector3(-0.32f, -0.22f, 0.16f), Quaternion.identity);

            ApplyPreviewPose();
            SceneView.RepaintAll();
            _statusMessage = "已将当前武器 IK 锚点重置为默认值（支持 Ctrl+Z 撤销；确认后请点击「保存当前武器锚点回 Prefab」）。";
        }

        private static void DrawSelectRow(string labelA, Transform targetA, string labelB, Transform targetB)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(targetA == null))
                {
                    if (GUILayout.Button(labelA))
                        SelectAnchor(targetA);
                }
                if (!string.IsNullOrEmpty(labelB))
                {
                    using (new EditorGUI.DisabledScope(targetB == null))
                    {
                        if (GUILayout.Button(labelB))
                            SelectAnchor(targetB);
                    }
                }
            }
        }

        private void CreateOptionalLeftGripAnchor(string anchorName, ref Transform slot)
        {
            if (_previewWeapon == null || _gripLeft == null || slot != null) return;
            var go = new GameObject(anchorName);
            go.transform.SetParent(_previewWeapon.transform, false);
            go.transform.position = _gripLeft.position;
            go.transform.rotation = _gripLeft.rotation;
            slot = go.transform;
            ApplyPreviewPose();
            SelectAnchor(slot);
            _statusMessage = $"已创建 {anchorName}（初始值复制自 Grip_LeftHand）；切到对应动画调好后点击「保存当前武器锚点回 Prefab」即可写入。";
        }

        private static void SelectAnchor(Transform target)
        {
            if (target == null) return;
            Selection.activeGameObject = target.gameObject;
            EditorGUIUtility.PingObject(target.gameObject);
            SceneView.RepaintAll();
        }

        private void StartPreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                _statusMessage = "请先退出 Play Mode 再开启校准预览。";
                return;
            }

            if (_autoSwitchPreviewScene && !IsInPreviewScene() && File.Exists(PreviewScenePath))
            {
                if (!OpenPreviewSceneInteractive())
                {
                    _statusMessage = "已取消切换场景，预览未开启。";
                    return;
                }
            }

            DestroyPreview();

            string weaponPath = CurrentWeaponPath();
            if (string.IsNullOrEmpty(weaponPath))
            {
                _statusMessage = "未找到武器 Prefab，请先运行「LiteGame/武器/构建独立武器与角色挂点资产」。";
                return;
            }

            var charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NativeAnimatorContract.ViewPrefabPath);
            var weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(weaponPath);
            if (charPrefab == null || weaponPrefab == null)
            {
                _statusMessage = "载入角色或武器 Prefab 失败：" + weaponPath;
                return;
            }

            if (_availableClips.Count == 0)
                RefreshClipsForArchetype();

            _previewRoot = new GameObject("[WeaponGripCalibrator_Preview]");
            _previewRoot.hideFlags = HideFlags.DontSave;

            _previewChar = Object.Instantiate(charPrefab, _previewRoot.transform);
            _previewChar.name = charPrefab.name + "_Preview";
            _previewChar.hideFlags = HideFlags.DontSave;
            _previewAnimator = _previewChar.GetComponent<Animator>();

            if (_previewAnimator != null && _previewAnimator.avatar != null && _previewAnimator.isHuman)
            {
                _rightUpper = _previewAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rightLower = _previewAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rightHand = _previewAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                _leftUpper = _previewAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _leftLower = _previewAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _leftHand = _previewAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
            }

            _socket = WeaponMounts.FindWeaponSocket(_previewChar.transform);
            _pivot = WeaponMounts.FindWeaponPivot(_previewChar.transform);
            _shoulderPocket = _pivot != null ? _pivot.Find(WeaponMounts.ShoulderPocketName) : null;

            Transform mountParent = _pivot != null ? _pivot : (_socket != null ? _socket : _previewChar.transform);
            _previewWeapon = Object.Instantiate(weaponPrefab, mountParent, false);
            _previewWeapon.name = weaponPrefab.name + "_Preview";
            _previewWeapon.hideFlags = HideFlags.DontSave;
            _previewWeaponAssetPath = weaponPath;

            _visual = _previewWeapon.transform.Find("Visual");
            _stockButt = BakeTargets.FindDeep(_previewWeapon.transform, WeaponMounts.StockButtName);
            _muzzle = BakeTargets.FindDeep(_previewWeapon.transform, "Muzzle");
            _scopeEyeAnchor = BakeTargets.FindDeep(_previewWeapon.transform, ScopeEyeAnchorName);
            _gripRight = BakeTargets.FindDeep(_previewWeapon.transform, WeaponHandIkDriver.RightHandAnchorName);
            _hintRight = BakeTargets.FindDeep(_previewWeapon.transform, WeaponHandIkDriver.RightElbowHintName);
            _gripReloadAction = BakeTargets.FindDeep(_previewWeapon.transform, WeaponHandIkDriver.ReloadActionAnchorName);
            _gripLeft = BakeTargets.FindDeep(_previewWeapon.transform, WeaponHandIkDriver.LeftHandAnchorName);
            _gripLeftIdle = BakeTargets.FindDeep(_previewWeapon.transform, WeaponHandIkDriver.LeftHandIdleAnchorName);
            _gripLeftRun = BakeTargets.FindDeep(_previewWeapon.transform, WeaponHandIkDriver.LeftHandRunAnchorName);
            _hintLeft = BakeTargets.FindDeep(_previewWeapon.transform, WeaponHandIkDriver.LeftElbowHintName);

            _lastUpdateTime = EditorApplication.timeSinceStartup;
            EnsureSceneViewLightingOn();
            ApplyPreviewPose();
            FrameWeaponInSceneView();
            SelectAnchor(_gripRight ?? _gripLeft);
            _statusMessage = $"预览已开启：{Path.GetFileName(weaponPath)}。可切换上方动画并点击播放/拖进度条检查握持，完成后点「保存当前武器锚点回 Prefab」。";
        }

        private void DestroyPreview()
        {
            if (_previewRoot != null)
                Object.DestroyImmediate(_previewRoot);
            _previewRoot = null;
            _previewChar = null;
            _previewAnimator = null;
            _previewWeapon = null;
            _previewWeaponAssetPath = null;
            _socket = _pivot = _shoulderPocket = null;
            _visual = _stockButt = _muzzle = _scopeEyeAnchor = _gripRight = _hintRight = _gripReloadAction = _gripLeft = _gripLeftIdle = _gripLeftRun = _hintLeft = null;
            _rightUpper = _rightLower = _rightHand = _leftUpper = _leftLower = _leftHand = null;
        }

        private void OnEditorUpdate()
        {
            if (_previewRoot == null || _previewChar == null || _previewWeapon == null) return;

            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastUpdateTime), 0f, 0.1f);
            _lastUpdateTime = now;

            AnimationClip clip = GetSelectedClip();
            if (_isPlayingAnimation && clip != null && clip.length > 0.001f)
            {
                _normalizedTime = (_normalizedTime + (dt * _playbackSpeed) / clip.length) % 1f;
                Repaint();
            }

            ApplyPreviewPose();
            SceneView.RepaintAll();
        }

        private WeaponMountMode ResolveEffectiveMountMode(AnimationClip clip)
        {
            if (_mountMode != WeaponMountMode.AutoByClip)
                return _mountMode;

            string name = clip != null ? clip.name : string.Empty;
            if (name.IndexOf("Reload", StringComparison.OrdinalIgnoreCase) >= 0)
                return _archetype == ControllerArchetype.Pistol
                    ? WeaponMountMode.ReloadLeftHandFree
                    : WeaponMountMode.ReloadRightHandFree;
            if (name.IndexOf("Aim", StringComparison.OrdinalIgnoreCase) >= 0)
                return WeaponMountMode.AdsShouldered;
            return WeaponMountMode.FollowRightHand;
        }

        private void ApplyPreviewPose()
        {
            if (_previewChar == null || _previewWeapon == null) return;

            AnimationClip clip = GetSelectedClip();
            if (clip != null)
            {
                float sampleTime = Mathf.Clamp01(_normalizedTime) * clip.length;
                clip.SampleAnimation(_previewChar, sampleTime);
                Physics.SyncTransforms();
            }

            WeaponMountMode effectiveMode = ResolveEffectiveMountMode(clip);
            bool pistolReloadFollowRight = effectiveMode == WeaponMountMode.ReloadLeftHandFree;
            bool shouldered = effectiveMode == WeaponMountMode.AdsShouldered
                || effectiveMode == WeaponMountMode.ReloadRightHandFree;

            if (shouldered && _pivot != null)
            {
                Vector3 localPos = WeaponMounts.ShoulderedLocalPosition(_pivot, _previewWeapon.transform);
                _previewWeapon.transform.SetPositionAndRotation(_pivot.TransformPoint(localPos), _pivot.rotation);
            }
            else if (_rightHand != null && _gripRight != null)
            {
                Quaternion gripRInWeaponRot = Quaternion.Inverse(_previewWeapon.transform.rotation) * _gripRight.rotation;
                Vector3 gripRInWeaponPos = _previewWeapon.transform.InverseTransformPoint(_gripRight.position);
                Quaternion rot = _rightHand.rotation * Quaternion.Inverse(gripRInWeaponRot);
                Vector3 pos = _rightHand.position - rot * Vector3.Scale(gripRInWeaponPos, _previewWeapon.transform.lossyScale);
                _previewWeapon.transform.SetPositionAndRotation(pos, rot);
            }
            else if (_socket != null)
            {
                _previewWeapon.transform.SetPositionAndRotation(_socket.position, _socket.rotation);
            }

            bool applyRightIk = _enableRightIk && effectiveMode != WeaponMountMode.ReloadRightHandFree && !pistolReloadFollowRight;
            bool applyLeftIk = _enableLeftIk && effectiveMode != WeaponMountMode.ReloadLeftHandFree;

            if (applyRightIk && _gripRight != null)
            {
                Vector3? hint = _hintRight != null ? (Vector3?)_hintRight.position : null;
                TwoBoneIkSolver.Solve(_rightUpper, _rightLower, _rightHand, _gripRight.position, _gripRight.rotation, hint, 1f);
            }

            if (pistolReloadFollowRight && _enableLeftIk && _gripReloadAction != null)
            {
                float nt = Mathf.Clamp01(_normalizedTime);
                float leftIn = Mathf.InverseLerp(0.38f, 0.56f, nt);
                float leftOut = 1f - Mathf.InverseLerp(0.68f, 0.78f, nt);
                float leftReloadW = Mathf.Clamp01(Mathf.Min(leftIn, leftOut));
                if (leftReloadW > 0.0001f)
                {
                    Vector3? hint = _hintLeft != null ? (Vector3?)_hintLeft.position : null;
                    TwoBoneIkSolver.Solve(_leftUpper, _leftLower, _leftHand, _gripReloadAction.position, _gripReloadAction.rotation, hint, leftReloadW);
                }
                return;
            }

            bool isMovePreview = clip != null
                && (string.Equals(clip.name, NativeAnimatorContract.RunClip, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clip.name, NativeAnimatorContract.WalkClip, StringComparison.OrdinalIgnoreCase));
            Transform activeLeftGrip = shouldered
                ? _gripLeft
                : (isMovePreview
                    ? (_gripLeftRun != null ? _gripLeftRun : _gripLeft)
                    : (_gripLeftIdle != null ? _gripLeftIdle : _gripLeft));
            if (applyLeftIk && activeLeftGrip != null)
            {
                Vector3? hint = _hintLeft != null ? (Vector3?)_hintLeft.position : null;
                TwoBoneIkSolver.Solve(_leftUpper, _leftLower, _leftHand, activeLeftGrip.position, activeLeftGrip.rotation, hint, 1f);
            }
        }

        private void OnSceneGui(SceneView view)
        {
            if (!_showGizmos || _previewRoot == null || _previewWeapon == null) return;

            DrawAnchorGizmo(_gripRight, Color.green, "Grip_R");
            DrawAnchorGizmo(_gripReloadAction, Color.magenta, "Reload_Act");
            DrawAnchorGizmo(_gripLeft, Color.cyan, "Grip_L");
            DrawAnchorGizmo(_gripLeftRun, new Color(0.2f, 0.8f, 1f), "Grip_L_Run");
            DrawAnchorGizmo(_gripLeftIdle, new Color(0.2f, 1f, 0.7f), "Grip_L_Idle");
            DrawAnchorGizmo(_stockButt, new Color(1f, 0.6f, 0.1f), "Stock_Butt");
            DrawAnchorGizmo(_shoulderPocket, Color.yellow, "Shoulder_Pocket");
            DrawAnchorGizmo(_muzzle, Color.red, "Muzzle");
            DrawAnchorGizmo(_scopeEyeAnchor, new Color(0.35f, 0.75f, 1f), "ScopeEye");
        }

        private static void DrawAnchorGizmo(Transform t, Color color, string label)
        {
            if (t == null) return;
            Handles.color = color;
            Handles.SphereHandleCap(0, t.position, Quaternion.identity, 0.016f, EventType.Repaint);
            Handles.Label(t.position + Vector3.up * 0.025f, label);
        }

        private void FrameWeaponInSceneView()
        {
            if (_previewWeapon == null || SceneView.lastActiveSceneView == null) return;
            Vector3 center = _previewWeapon.transform.position + _previewWeapon.transform.forward * 0.1f;
            SceneView.lastActiveSceneView.LookAt(center, Quaternion.Euler(14f, -135f, 0f), 0.75f);
        }

        private void FrameCharacterInSceneView()
        {
            if (_previewChar == null || SceneView.lastActiveSceneView == null) return;
            Vector3 center = _previewChar.transform.position + Vector3.up * 1.05f;
            SceneView.lastActiveSceneView.LookAt(center, Quaternion.Euler(12f, -145f, 0f), 2.1f);
        }

        private void SaveWeaponAnchorsToPrefab()
        {
            if (_previewWeapon == null || string.IsNullOrEmpty(_previewWeaponAssetPath)) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(_previewWeaponAssetPath);
            if (contents == null)
            {
                _statusMessage = "无法打开武器 Prefab：" + _previewWeaponAssetPath;
                return;
            }

            try
            {
                int updated = 0;
                foreach (string anchorName in SavedWeaponAnchorNames)
                {
                    Transform src = BakeTargets.FindDeep(_previewWeapon.transform, anchorName);
                    if (src == null) continue;
                    Transform dst = BakeTargets.FindDeep(contents.transform, anchorName);
                    if (dst == null && string.Equals(anchorName, WeaponHandIkDriver.LeftHandIdleAnchorName, StringComparison.Ordinal))
                    {
                        var created = new GameObject(anchorName);
                        created.transform.SetParent(contents.transform, false);
                        dst = created.transform;
                    }
                    if (dst == null) continue;

                    dst.localPosition = src.localPosition;
                    dst.localRotation = src.localRotation;
                    if (string.Equals(anchorName, "Visual", StringComparison.Ordinal))
                        dst.localScale = src.localScale;
                    updated++;
                }

                PrefabUtility.SaveAsPrefabAsset(contents, _previewWeaponAssetPath);
                AssetDatabase.SaveAssets();
                _statusMessage = $"已写回 {updated} 个锚点到 {Path.GetFileName(_previewWeaponAssetPath)}（后续运行 WeaponAssetBuilder 会保留这些手调值）。";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private void SaveCharacterPivotToPrefab()
        {
            if (_previewChar == null || _pivot == null) return;

            string charPath = NativeAnimatorContract.ViewPrefabPath;
            GameObject contents = PrefabUtility.LoadPrefabContents(charPath);
            if (contents == null)
            {
                _statusMessage = "无法打开角色 Prefab：" + charPath;
                return;
            }

            try
            {
                Transform dstPivot = WeaponMounts.FindWeaponPivot(contents.transform);
                if (dstPivot == null)
                {
                    _statusMessage = "角色 Prefab 缺少 WeaponPivot。";
                    return;
                }

                dstPivot.localPosition = _pivot.localPosition;
                dstPivot.localRotation = _pivot.localRotation;

                Transform dstPocket = dstPivot.Find(WeaponMounts.ShoulderPocketName);
                if (dstPocket != null && _shoulderPocket != null)
                {
                    dstPocket.localPosition = _shoulderPocket.localPosition;
                    dstPocket.localRotation = _shoulderPocket.localRotation;
                }

                PrefabUtility.SaveAsPrefabAsset(contents, charPath);
                AssetDatabase.SaveAssets();
                _statusMessage = "已写回 WeaponPivot / Shoulder_Pocket 到 " + Path.GetFileName(charPath) + "。";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
