using System;
using LiteGame.HotFramework.UI.Anim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LiteGame.Editor.UI
{
    /// <summary>
    /// EditMode / Prefab Mode 零脏盘预览会话：
    /// 播放前快照 RectTransform / CanvasGroup / Graphic 基线，通过 <see cref="UIFx.ManualPreviewUpdate"/> 推进，
    /// 在播完、切选、保存 Prefab/Scene 或进入 PlayMode 时强制恢复基线。
    /// </summary>
    internal sealed class UIMotionPreviewSession : IDisposable
    {
        private const float MaxPreviewDelta = 0.05f;
        private const double HoldBeforeRestoreSeconds = 0.25;

        private RectTransform _rect;
        private Vector2 _originAnchoredPos;
        private Vector3 _originLocalScale;

        private CanvasGroup _canvasGroup;
        private float _originAlpha;

        private Graphic _graphic;
        private Color _originColor;

        private UIFxHandle _handle;
        private bool _hasBaseline;
        private bool _isSubscribed;
        private double _lastTickTime;
        private double _holdUntilTime;

        public bool IsPlaying => _hasBaseline;

        public void Start(RectTransform rt, CanvasGroup cg, Graphic graphic, Func<UIFxHandle> playFactory)
        {
            if (Application.isPlaying || rt == null || playFactory == null) return;

            RestoreBaseline();

            _rect = rt;
            _originAnchoredPos = rt.anchoredPosition;
            _originLocalScale = rt.localScale;

            _canvasGroup = cg;
            if (cg != null) _originAlpha = cg.alpha;

            _graphic = graphic;
            if (graphic != null) _originColor = graphic.color;

            _hasBaseline = true;
            _holdUntilTime = 0;
            _lastTickTime = EditorApplication.timeSinceStartup;

            Subscribe();
            _handle = playFactory();
            if (_handle == null || !_handle.IsActive)
            {
                _holdUntilTime = EditorApplication.timeSinceStartup + HoldBeforeRestoreSeconds;
            }

            RepaintViews();
        }

        public void RestoreBaseline()
        {
            if (_handle != null)
            {
                _handle.Stop(complete: false);
                _handle = null;
            }

            if (_hasBaseline)
            {
                if (_rect != null)
                {
                    _rect.anchoredPosition = _originAnchoredPos;
                    _rect.localScale = _originLocalScale;
                }

                if (_canvasGroup != null) _canvasGroup.alpha = _originAlpha;
                if (_graphic != null) _graphic.color = _originColor;
                _hasBaseline = false;
                RepaintViews();
            }

            _rect = null;
            _canvasGroup = null;
            _graphic = null;
            _holdUntilTime = 0;
            Unsubscribe();
        }

        public void Dispose() => RestoreBaseline();

        private void OnEditorUpdate()
        {
            if (!_hasBaseline || Application.isPlaying || _rect == null)
            {
                RestoreBaseline();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastTickTime), 0f, MaxPreviewDelta);
            _lastTickTime = now;

            if (_handle != null && _handle.IsActive)
            {
                UIFx.ManualPreviewUpdate(dt);
                RepaintViews();
                return;
            }

            if (_holdUntilTime <= 0)
            {
                _holdUntilTime = now + HoldBeforeRestoreSeconds;
                RepaintViews();
                return;
            }

            if (now >= _holdUntilTime)
                RestoreBaseline();
        }

        private void OnPrefabSaving(GameObject _) => RestoreBaseline();
        private void OnSceneSaving(Scene _, string __) => RestoreBaseline();
        private void OnPlayModeChanged(PlayModeStateChange _) => RestoreBaseline();

        private void Subscribe()
        {
            if (_isSubscribed) return;
            _isSubscribed = true;
            EditorApplication.update += OnEditorUpdate;
            PrefabStage.prefabSaving += OnPrefabSaving;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed) return;
            _isSubscribed = false;
            EditorApplication.update -= OnEditorUpdate;
            PrefabStage.prefabSaving -= OnPrefabSaving;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        }

        private static void RepaintViews()
        {
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
    }

    [CustomEditor(typeof(UIMotionPlayer))]
    internal sealed class UIMotionPlayerEditor : UnityEditor.Editor
    {
        private readonly UIMotionPreviewSession _preview = new UIMotionPreviewSession();

        private void OnDisable() => _preview.RestoreBaseline();
        private void OnDestroy() => _preview.Dispose();

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var player = (UIMotionPlayer)target;
            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Prefab / EditMode 零脏盘预览", EditorStyles.boldLabel);

                if (Application.isPlaying)
                {
                    EditorGUILayout.HelpBox("运行态请直接触发业务或调用 PlayShow / PlayHide。", MessageType.Info);
                    return;
                }

                if (player.Preset == null)
                {
                    EditorGUILayout.HelpBox("请先指定 UIMotionPreset 资产后再预览。", MessageType.Warning);
                    return;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("▶ 预览入场"))
                        StartPreview(player, reverse: false);

                    if (GUILayout.Button("◀ 预览退场"))
                        StartPreview(player, reverse: true);

                    using (new EditorGUI.DisabledScope(!_preview.IsPlaying))
                    {
                        if (GUILayout.Button("↺ 复位基线"))
                            _preview.RestoreBaseline();
                    }
                }
            }
        }

        private void StartPreview(UIMotionPlayer player, bool reverse)
        {
            _preview.Start(
                player.ResolveRectTransform(),
                player.ResolveCanvasGroup(),
                player.ResolveGraphic(),
                () => reverse ? player.PlayHide() : player.PlayShow());
        }
    }

    [CustomEditor(typeof(UIButtonMotion))]
    internal sealed class UIButtonMotionEditor : UnityEditor.Editor
    {
        private readonly UIMotionPreviewSession _preview = new UIMotionPreviewSession();

        private void OnDisable() => _preview.RestoreBaseline();
        private void OnDestroy() => _preview.Dispose();

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var buttonMotion = (UIButtonMotion)target;
            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Prefab / EditMode 零脏盘预览", EditorStyles.boldLabel);

                if (Application.isPlaying)
                {
                    EditorGUILayout.HelpBox("运行态请直接点击按钮观察按压反馈。", MessageType.Info);
                    return;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("▶ 预览按下"))
                    {
                        _preview.Start(
                            buttonMotion.ResolveRectTransform(),
                            null,
                            null,
                            buttonMotion.PlayPress);
                    }

                    if (GUILayout.Button("◀ 预览抬起"))
                    {
                        _preview.Start(
                            buttonMotion.ResolveRectTransform(),
                            null,
                            null,
                            buttonMotion.PlayRelease);
                    }

                    using (new EditorGUI.DisabledScope(!_preview.IsPlaying))
                    {
                        if (GUILayout.Button("↺ 复位基线"))
                            _preview.RestoreBaseline();
                    }
                }
            }
        }
    }
}
