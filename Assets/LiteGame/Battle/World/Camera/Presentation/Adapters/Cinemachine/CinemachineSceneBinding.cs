using LiteGame.App.Contracts;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using UnityEngine;
using Cinemachine;

namespace LiteGame.Battle.World.Camera.Presentation.Adapters.Cinemachine
{
    /// <summary>场景相机及焦点引用的唯一持有者；只销毁自建焦点。</summary>
    internal sealed class CinemachineSceneBinding
    {
        private const string AimCameraName = "Aim Camera";
        private readonly Transform _preferredTarget;
        private Transform _followAtBind;
        private bool _ownsTarget;
        private readonly System.Collections.Generic.List<Transform> _warpTargets =
            new System.Collections.Generic.List<Transform>(8);

        internal CinemachineVirtualCamera Main { get; private set; }
        internal CinemachineVirtualCamera Aim { get; private set; }
        internal Transform Target { get; private set; }
        internal string LastResolveReason { get; private set; }
        internal string LastAimResolveReason { get; private set; }

        internal CinemachineSceneBinding(Transform preferredTarget) => _preferredTarget = preferredTarget;

        internal bool ResolveMain()
        {
            CinemachineVirtualCamera best = null;
            var all = UnityEngine.Object.FindObjectsByType<CinemachineVirtualCamera>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].gameObject.activeInHierarchy) continue;
                if (all[i].name == AimCameraName) continue;   // 瞄准机不参与主跟随竞选
                if (best == null || all[i].Priority > best.Priority) best = all[i];
            }

            if (best == null)
            {
                LastResolveReason = "场景里没有启用的 CinemachineVirtualCamera"
                    + "（相机配置归场景/预制，不由代码自建）";
                return false;
            }

            Main = best;
            _followAtBind = Main.Follow;
            LastResolveReason = null;
            return true;
        }

        internal void BindFollowTarget()
        {
            if (_preferredTarget != null)
            {
                Target = _preferredTarget;
                _ownsTarget = false;
            }
            else if (Main.Follow != null)
            {
                Target = Main.Follow;          // 尊重场景配置：目标可自带偏移/阻尼组件
                _ownsTarget = false;
            }
            else
            {
                var go = new GameObject("[CameraFocus]");
                Target = go.transform;
                _ownsTarget = true;
            }

            Main.Follow = Target;
            if (Main.LookAt == null) Main.LookAt = Target;   // 已配置的 LookAt 不覆盖（可能是独立的看向目标）

        }

        internal void Unbind()
        {
            if (Main != null && !ReferenceEquals(Main, null) && Main.Follow == Target)
                Main.Follow = _followAtBind;
            if (_ownsTarget && Target != null && !ReferenceEquals(Target, null))
                UnityObjects.Destroy(Target.gameObject);
            Main = null;
            Aim = null;
            Target = null;
            _ownsTarget = false;
            _followAtBind = null;
        }

        public bool IsAlive()
        {
            if (Main == null || ReferenceEquals(Main, null)) return false;   // 已随场景销毁（伪 null 走 ReferenceEquals）
            return Main.gameObject.scene.IsValid();
        }

        public UnityEngine.Camera TryGetRenderCamera()
            => TryGetBrain()?.OutputCamera;

        internal CinemachineBrain TryGetBrain()
        {
            if (Main == null || ReferenceEquals(Main, null)) return null;

            CinemachineBrain own = Main.GetComponentInParent<CinemachineBrain>();
            if (own != null) return own;

            var brains = UnityEngine.Object.FindObjectsByType<CinemachineBrain>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < brains.Length; i++)
            {
                if (brains[i] != null && brains[i].IsLive(Main)) return brains[i];
            }
            return brains != null && brains.Length > 0 ? brains[0] : null;
        }

        public void Warp(Vector3 delta)
        {
            _warpTargets.Clear();
            AddWarpTarget(Target);
            if (Main != null && !ReferenceEquals(Main, null)) { AddWarpTarget(Main.Follow); AddWarpTarget(Main.LookAt); }
            if (Aim != null && !ReferenceEquals(Aim, null)) { AddWarpTarget(Aim.Follow); AddWarpTarget(Aim.LookAt); }

            var core = CinemachineCore.Instance;
            for (int i = 0; i < _warpTargets.Count; i++)
                core.OnTargetObjectWarped(_warpTargets[i], delta);

        }

        private void AddWarpTarget(Transform t)
        {
            if (t == null || ReferenceEquals(t, null)) return;
            for (int i = 0; i < _warpTargets.Count; i++)
                if (ReferenceEquals(_warpTargets[i], t)) return;
            _warpTargets.Add(t);
        }

        public bool EnsureAimCameraResolved(out bool newlyResolved)
        {
            newlyResolved = false;
            if (Aim != null && !ReferenceEquals(Aim, null)
                && Aim.gameObject.scene.IsValid())
            { LastAimResolveReason = null; return true; }

            Aim = null;
            var all = UnityEngine.Object.FindObjectsByType<CinemachineVirtualCamera>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].name != AimCameraName) continue;
                Aim = all[i];
                newlyResolved = true;
                LastAimResolveReason = null;
                return true;
            }

            string reason = $"场景里没有启用的「{AimCameraName}」——ADS 接管 no-op（瞄准相机配置归场景，不由代码自建）";
            if (LastAimResolveReason != reason)               // 只在原因变化时打（防每帧重试刷屏）
            {
                Log.Warning("[Camera] " + reason, GameLogTags.Camera);   // 装配缺口＝内容降级口径（Warning 可见化，修审计 L42"静默 no-op"面）
                LastAimResolveReason = reason;
            }
            return false;
        }
    }
}
