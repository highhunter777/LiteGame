using System.Collections.Generic;
using UnityEngine;

namespace LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers
{
    /// <summary>
    /// 贴身金身发光层：把角色自身的 SkinnedMeshRenderer 复制一份作为影子渲染，
    /// 赋予相加混合的发光材质。影子与原网格共享 mesh / bones / rootBone，
    /// 因此发光严格贴合身体轮廓与动画变形（不是外罩一个胶囊壳）。
    /// </summary>
    /// <remarks>
    /// 只读原渲染器的共享网格与骨骼，不改动原材质、不改动第三方 UTS3 着色器。
    /// 启用时建层，禁用时销毁层；幂等，可反复开关。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class BodyGlow : MonoBehaviour
    {
        [Tooltip("发光材质（Custom/FX/BodyGlow）。为空则不显示。")]
        [SerializeField] private Material _glowMaterial;

        [Tooltip("勾选后启动即点亮（预览用）。运行时由保护期驱动时应关闭。")]
        [SerializeField] private bool _litOnEnable;

        [Tooltip("是否一并处理子层级的 SkinnedMeshRenderer（角色通常需要）。")]
        [SerializeField] private bool _includeChildren = true;

        [Tooltip("是否跳过名字含 Cloth/Collider 的节点（MagicaCloth 的碰撞体无网格，跳过更快）。")]
        [SerializeField] private bool _skipClothNodes = true;

        private readonly List<SkinnedMeshRenderer> _shadows = new List<SkinnedMeshRenderer>();
        private bool _built;

        /// <summary>当前发光的影子渲染器数量（诊断/测试面）。</summary>
        public int ShadowCount => _shadows.Count;

        /// <summary>当前是否点亮。</summary>
        public bool IsLit { get; private set; }

        /// <summary>运行时指定材质（驱动侧注入用）。</summary>
        public void SetMaterial(Material material) => _glowMaterial = material;

        private void OnEnable()
        {
            if (_litOnEnable) SetLit(true);
        }

        private void OnDisable() => SetLit(false);

        private void OnDestroy() => DestroyShadows();

        /// <summary>点亮/熄灭。重复调用同值幂等。</summary>
        public void SetLit(bool lit)
        {
            if (lit == IsLit) return;
            IsLit = lit;
            if (lit) BuildShadows();
            else DestroyShadows();
        }

        private void BuildShadows()
        {
            if (_built || _glowMaterial == null) return;
            _built = true;

            var sources = GetComponentsInChildren<SkinnedMeshRenderer>(_includeChildren);
            for (int i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source == null || source.sharedMesh == null) continue;
                if (_skipClothNodes && IsClothNode(source.transform)) continue;

                var shadowGo = new GameObject(source.name + "_Glow");
                shadowGo.layer = source.gameObject.layer;
                var shadow = shadowGo.AddComponent<SkinnedMeshRenderer>();

                // 完全镜像原网格的形变来源，发光才会跟着动作走。
                shadow.sharedMesh = source.sharedMesh;
                shadow.bones = source.bones;
                shadow.rootBone = source.rootBone;
                shadow.localBounds = source.localBounds;
                shadow.updateWhenOffscreen = source.updateWhenOffscreen;
                shadow.sharedMaterial = _glowMaterial;

                // 影子渲染器本身不出阴影、不参与光照。
                shadow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shadow.receiveShadows = false;
                shadow.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                shadow.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                shadow.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

                // 挂在原渲染器同一父级、同一变换下，避免任何相对位移。
                var t = shadowGo.transform;
                t.SetParent(source.transform.parent, false);
                t.localPosition = source.transform.localPosition;
                t.localRotation = source.transform.localRotation;
                t.localScale = source.transform.localScale;

                _shadows.Add(shadow);
            }
        }

        private static bool IsClothNode(Transform t)
        {
            for (var cur = t; cur != null; cur = cur.parent)
            {
                string n = cur.name;
                if (n.IndexOf("Cloth", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("Collider", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private void DestroyShadows()
        {
            for (int i = 0; i < _shadows.Count; i++)
            {
                if (_shadows[i] == null) continue;
                var go = _shadows[i].gameObject;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
            _shadows.Clear();
            _built = false;
        }
    }
}
