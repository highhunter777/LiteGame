using System;
using System.Collections.Generic;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteSim.Combat.Config;
using LiteSim.Combat.Events;
using UnityEngine;

namespace LiteGame.Battle.Combat.Weapons.Presentation.Fx
{
    /// <summary>
    /// 正式版 Hitscan 体积曳光弹表现组件（单动态网格合批渲染，零运行时 GameObject 抖动）：
    /// 订阅 Match EventBus 的 <see cref="HitFeedbackContext"/> 信号，从 3D 枪口挂点高速飞向逻辑精确落点。
    /// </summary>
    public sealed class BattleTracerDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.WorldFx;
        public int Order => 30;

        public void Attach(IEventBus events, SubscriptionBag subscriptions)
        {
            if (events != null && !events.IsDisposed && subscriptions != null)
                events.SubscribeSignal<HitFeedbackContext>(subscriptions, OnHitFeedback);
        }
        private const int MaxActiveTracers = 64;
        private const float TracerSpeed = 220f;
        private const float MaxBoltLength = 4.8f;
        private const float MinLifetimeSeconds = 0.045f;
        private const float NormalHalfWidth = 0.022f;
        private const float CritHalfWidth = 0.032f;
        private const float EnergyBeamLifetimeSeconds = 0.16f;
        private const float EnergyCoreHalfWidth = 0.022f;
        private const float EnergyGlowHalfWidth = 0.056f;

        private static readonly Color NormalTint = new Color(1.0f, 0.88f, 0.62f, 1.0f);
        private static readonly Color CritTint = new Color(1.0f, 0.42f, 0.32f, 1.0f);
        private static readonly Color EnergyCoreTint = new Color(0.82f, 0.98f, 1.0f, 1.0f);
        private static readonly Color EnergyGlowTint = new Color(0.10f, 0.72f, 1.0f, 0.82f);
        private static readonly Color EnergyCritGlowTint = new Color(0.42f, 0.88f, 1.0f, 0.95f);

        private struct TracerBolt
        {
            public Vector3 Start;
            public Vector3 Dir;
            public float TotalDistance;
            public float Travelled;
            public float BoltLength;
            public float HalfWidth;
            public float Elapsed;
            public float MinLife;
            public Color Tint;
            public bool IsEnergyBeam;
            public Color GlowTint;
        }

        private readonly BattleEntityView _view;
        private readonly Func<int, Transform> _activeMuzzleOf;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly List<TracerBolt> _bolts = new List<TracerBolt>(MaxActiveTracers);
        private readonly List<Vector3> _verts = new List<Vector3>(MaxActiveTracers * 8);
        private readonly List<Vector2> _uvs = new List<Vector2>(MaxActiveTracers * 8);
        private readonly List<Color> _colors = new List<Color>(MaxActiveTracers * 8);
        private readonly List<int> _indices = new List<int>(MaxActiveTracers * 12);

        private GameObject _host;
        private Mesh _mesh;
        private Material _material;
        private bool _disposed;

        public BattleTracerDriver(BattleEntityView view, Func<int, Transform> activeMuzzleOf = null,
            WeaponPresentationCatalog weaponPresentation = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _activeMuzzleOf = activeMuzzleOf;
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
        }

        public int ActiveCount => _bolts.Count;

        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (_disposed) return;

            bool isCrit = ctx.Kind == FrameEventKind.Crit;
            bool isHit = ctx.Kind == FrameEventKind.Hit;
            bool isWall = ctx.Kind == FrameEventKind.ObstacleHit;
            if (!isCrit && !isHit && !isWall) return;

            int shooterSlot = isWall ? ctx.Slot : ctx.OtherSlot;
            if (!TryResolveMuzzle(shooterSlot, out Vector3 start)) return;

            Vector3 delta = ctx.WorldPos - start;
            float dist = delta.magnitude;
            if (dist < 0.25f) return;

            if (_bolts.Count >= MaxActiveTracers)
                _bolts.RemoveAt(0);

            bool isEnergy = IsEnergyWeapon(shooterSlot);
            if (isEnergy)
            {
                _bolts.Add(new TracerBolt
                {
                    Start = start,
                    Dir = delta / dist,
                    TotalDistance = dist,
                    Travelled = dist,
                    BoltLength = dist,
                    HalfWidth = isCrit ? EnergyCoreHalfWidth * 1.3f : EnergyCoreHalfWidth,
                    Elapsed = 0f,
                    MinLife = EnergyBeamLifetimeSeconds,
                    Tint = EnergyCoreTint,
                    IsEnergyBeam = true,
                    GlowTint = isCrit ? EnergyCritGlowTint : EnergyGlowTint,
                });
                return;
            }

            _bolts.Add(new TracerBolt
            {
                Start = start,
                Dir = delta / dist,
                TotalDistance = dist,
                Travelled = 0f,
                BoltLength = Mathf.Min(MaxBoltLength, dist * 0.65f),
                HalfWidth = isCrit ? CritHalfWidth : NormalHalfWidth,
                Elapsed = 0f,
                MinLife = MinLifetimeSeconds,
                Tint = isCrit ? CritTint : NormalTint,
            });
        }

        private bool IsEnergyWeapon(int slot)
        {
            if (slot < 0 || !_view.TryGetWeaponDefId(slot, out int defId)) return false;
            return _weaponPresentation.TryGet(defId, out WeaponVisualSpec spec)
                && !string.IsNullOrEmpty(spec.FireSfxLocation)
                && spec.FireSfxLocation.IndexOf("energy", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void Tick(float deltaSeconds)
        {
            if (_disposed) return;
            if (_bolts.Count == 0)
            {
                if (_host != null && _host.activeSelf) _host.SetActive(false);
                return;
            }

            float dt = deltaSeconds > 0f ? deltaSeconds : 0f;
            _verts.Clear();
            _uvs.Clear();
            _colors.Clear();
            _indices.Clear();

            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                TracerBolt bolt = _bolts[i];
                bolt.Elapsed += dt;

                if (bolt.IsEnergyBeam)
                {
                    if (bolt.Elapsed >= bolt.MinLife)
                    {
                        _bolts.RemoveAt(i);
                        continue;
                    }
                    _bolts[i] = bolt;
                    float t = Mathf.Clamp01(bolt.Elapsed / bolt.MinLife);
                    float beamFade = (1f - t) * (1f - t);
                    Vector3 pStart = bolt.Start;
                    Vector3 pEnd = bolt.Start + bolt.Dir * bolt.TotalDistance;

                    Color glow = bolt.GlowTint;
                    glow.a *= beamFade;
                    AppendCrossRibbon(pStart, pEnd, bolt.Dir, EnergyGlowHalfWidth * (1f - t * 0.45f), glow);

                    Color core = bolt.Tint;
                    core.a *= beamFade;
                    AppendCrossRibbon(pStart, pEnd, bolt.Dir, bolt.HalfWidth * (1f - t * 0.35f), core);
                    continue;
                }

                bolt.Travelled += TracerSpeed * dt;

                float tailDist = bolt.Travelled - bolt.BoltLength;
                bool finished = tailDist >= bolt.TotalDistance && bolt.Elapsed >= bolt.MinLife;
                if (finished)
                {
                    _bolts.RemoveAt(i);
                    continue;
                }

                _bolts[i] = bolt;

                float clampedHead = Mathf.Min(bolt.Travelled, bolt.TotalDistance);
                float clampedTail = Mathf.Clamp(tailDist, 0f, clampedHead);
                if (clampedHead - clampedTail < 0.05f)
                    clampedTail = Mathf.Max(0f, clampedHead - Mathf.Min(bolt.BoltLength, clampedHead));

                Vector3 pTail = bolt.Start + bolt.Dir * clampedTail;
                Vector3 pHead = bolt.Start + bolt.Dir * clampedHead;

                // 到达终点后按尾段剩余时间快速淡出
                float fade = bolt.Travelled > bolt.TotalDistance
                    ? Mathf.Clamp01(1f - (bolt.Travelled - bolt.TotalDistance) / Mathf.Max(0.1f, bolt.BoltLength))
                    : 1f;
                Color col = bolt.Tint;
                col.a *= fade;

                AppendCrossRibbon(pTail, pHead, bolt.Dir, bolt.HalfWidth, col);
            }

            if (_verts.Count == 0)
            {
                if (_host != null && _host.activeSelf) _host.SetActive(false);
                return;
            }

            EnsureRenderer();
            if (!_host.activeSelf) _host.SetActive(true);

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0, calculateBounds: true);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _bolts.Clear();
            _verts.Clear();
            _uvs.Clear();
            _colors.Clear();
            _indices.Clear();
            if (_mesh != null) { UnityObjects.Destroy(_mesh); _mesh = null; }
            if (_material != null) { UnityObjects.Destroy(_material); _material = null; }
            if (_host != null) { UnityObjects.Destroy(_host); _host = null; }
        }

        private bool TryResolveMuzzle(int slot, out Vector3 muzzle)
        {
            muzzle = default;
            if (slot < 0) return false;

            Transform mount = _activeMuzzleOf != null ? _activeMuzzleOf(slot) : null;
            if (mount != null)
            {
                muzzle = mount.position;
                return true;
            }

            if (_view.TryGetView(slot, out GameObject go) && go != null)
            {
                Transform fallback = WeaponMounts.FindMuzzle(go.transform);
                if (fallback != null)
                {
                    muzzle = fallback.position;
                    return true;
                }
                muzzle = go.transform.position + Vector3.up * CombatConfigPort.Geometry.MuzzleHeight;
                return true;
            }

            return false;
        }

        /// <summary>正交双十字面片体积带：任意视角（含迎面飞来）均有稳定立体厚度。</summary>
        private void AppendCrossRibbon(Vector3 p0, Vector3 p1, Vector3 dir, float halfWidth, Color col)
        {
            Vector3 refAxis = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) < 0.95f ? Vector3.up : Vector3.right;
            Vector3 sideA = Vector3.Cross(dir, refAxis).normalized * halfWidth;
            Vector3 sideB = Vector3.Cross(dir, sideA).normalized * halfWidth;

            AppendQuad(p0, p1, sideA, col);
            AppendQuad(p0, p1, sideB, col);
        }

        private void AppendQuad(Vector3 p0, Vector3 p1, Vector3 side, Color col)
        {
            int b = _verts.Count;
            _verts.Add(p0 - side);
            _verts.Add(p0 + side);
            _verts.Add(p1 + side);
            _verts.Add(p1 - side);

            _uvs.Add(new Vector2(0f, 0f));
            _uvs.Add(new Vector2(0f, 1f));
            _uvs.Add(new Vector2(1f, 1f));
            _uvs.Add(new Vector2(1f, 0f));

            _colors.Add(col);
            _colors.Add(col);
            _colors.Add(col);
            _colors.Add(col);

            _indices.Add(b);
            _indices.Add(b + 1);
            _indices.Add(b + 2);
            _indices.Add(b);
            _indices.Add(b + 2);
            _indices.Add(b + 3);
        }

        private void EnsureRenderer()
        {
            if (_host != null) return;
            _host = new GameObject("Battle_VolumetricTracers");
            _host.hideFlags = HideFlags.DontSave;

            _mesh = new Mesh { name = "Battle_VolumetricTracersMesh" };
            _mesh.MarkDynamic();

            Shader shader = Shader.Find("LiteGame/FX/VolumetricTracer")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };

            var mf = _host.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;

            var mr = _host.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }
}
