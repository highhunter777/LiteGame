#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;
using LiteFramework.Adapters.Unity;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Simulation.Prediction.Logic;
using LiteSim.Combat.Config;
using LiteSim.Combat.Events;
using LiteSim.Determinism;
using LiteSim.Pipeline;
using LiteSim.World;
using UnityEngine;

namespace LiteGame.Dev.Diagnostics
{
    /// <summary>
    /// 开发调试可视化（仅编辑器/开发包，发布剥离）：
    /// 1) 人形多胶囊受击盒（与 <see cref="LiteSim.Combat.Shooting.SimRaycast"/> 同源局部坐标与 Yaw 变换）；
    /// 2) 测试弹道射线与命中点标记（Game 视图与 Scene 视图均可见，不依赖 Gizmos 开关）。
    /// </summary>
    public sealed class BattleHeadshotDebugDrawer : IHitFeedbackConsumer, IDisposable
    {
        private const int CircleSegments = 16;
        private const float RayLifetimeSeconds = 1.2f;
        private const float MissRayFallbackLength = 40f;
        private const float HitMarkerHalfSize = 0.06f;

        private static readonly Color HeadColor = new Color(1.0f, 0.2f, 0.2f, 0.72f);
        private static readonly Color TorsoColor = new Color(1.0f, 0.85f, 0.15f, 0.62f);
        private static readonly Color LimbColor = new Color(0.2f, 0.9f, 1.0f, 0.55f);

        private static readonly Color CritRayColor = new Color(1.0f, 0.15f, 0.25f, 1.0f);
        private static readonly Color HitRayColor = new Color(0.2f, 1.0f, 0.35f, 1.0f);
        private static readonly Color WallRayColor = new Color(1.0f, 0.65f, 0.15f, 0.95f);
        private static readonly Color MissRayColor = new Color(0.75f, 0.8f, 0.88f, 0.65f);

        private readonly struct DebugRay
        {
            public readonly Vector3 Start;
            public readonly Vector3 End;
            public readonly Color Color;
            public readonly float ExpireTime;
            public readonly bool DrawHitMarker;

            public DebugRay(Vector3 start, Vector3 end, Color color, float expireTime, bool drawHitMarker)
            {
                Start = start;
                End = end;
                Color = color;
                ExpireTime = expireTime;
                DrawHitMarker = drawHitMarker;
            }
        }

        private readonly WorldState _state;
        private readonly long _localEntityId;
        private readonly VisualDebugSettings _settings;
        private readonly Func<Vector3?> _aimPointOf;
        private readonly List<DebugRay> _rays = new List<DebugRay>(64);
        private readonly List<Vector3> _verts = new List<Vector3>(2048);
        private readonly List<Color> _colors = new List<Color>(2048);
        private readonly List<int> _indices = new List<int>(2048);

        private GameObject _host;
        private Mesh _mesh;
        private Material _material;
        private int _lastHitFrame = -1;
        private long _lastHitShooter;
        private bool _disposed;

        public BattleHeadshotDebugDrawer(RollbackSim sim, VisualDebugSettings settings, long localEntityId = 0, Func<Vector3?> aimPointOf = null)
            : this(sim != null ? sim.State : throw new ArgumentNullException(nameof(sim)), settings, localEntityId, aimPointOf)
        {
        }

        public BattleHeadshotDebugDrawer(WorldState state, VisualDebugSettings settings, long localEntityId = 0, Func<Vector3?> aimPointOf = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _localEntityId = localEntityId;
            _aimPointOf = aimPointOf;
        }

        public void OnHitFeedback(in HitFeedbackContext ctx)
        {
            if (_disposed || !_settings.DrawBallisticsRays) return;

            float now = Time.unscaledTime;
            float expire = now + RayLifetimeSeconds;

            if (ctx.Kind == FrameEventKind.Crit || ctx.Kind == FrameEventKind.Hit)
            {
                long shooterId = ctx.OtherId;
                if (!TryGetMuzzle(shooterId, out Vector3 muzzle)) return;
                _lastHitFrame = _state.Frame;
                _lastHitShooter = shooterId;
                Color col = ctx.Kind == FrameEventKind.Crit ? CritRayColor : HitRayColor;
                _rays.Add(new DebugRay(muzzle, ctx.WorldPos, col, expire, drawHitMarker: true));
                return;
            }

            if (ctx.Kind == FrameEventKind.ObstacleHit)
            {
                long shooterId = ctx.EntityId;
                if (!TryGetMuzzle(shooterId, out Vector3 muzzle)) return;
                _lastHitFrame = _state.Frame;
                _lastHitShooter = shooterId;
                _rays.Add(new DebugRay(muzzle, ctx.WorldPos, WallRayColor, expire, drawHitMarker: true));
                return;
            }

            if (ctx.Kind == FrameEventKind.Fire)
            {
                // 同帧若有 Hit/Crit/ObstacleHit 紧随其后，Fire 会在它们之前到达；先跳过脱靶回退，
                // 仅在有瞄准点且为本地开火时画一条参考脱靶线（命中时会叠加更亮的命中线）。
                if (ctx.EntityId != _localEntityId) return;
                if (_lastHitFrame == _state.Frame && _lastHitShooter == ctx.EntityId) return;
                if (!TryGetMuzzle(ctx.EntityId, out Vector3 muzzle)) return;

                Vector3? aim = _aimPointOf?.Invoke();
                Vector3 end;
                if (aim.HasValue)
                {
                    Vector3 delta = aim.Value - muzzle;
                    end = delta.sqrMagnitude > 1e-4f
                        ? muzzle + delta.normalized * Mathf.Max(delta.magnitude, 2f)
                        : muzzle + Vector3.forward * MissRayFallbackLength;
                }
                else
                {
                    end = muzzle + ForwardOf(ctx.EntityId) * MissRayFallbackLength;
                }
                _rays.Add(new DebugRay(muzzle, end, MissRayColor, expire, drawHitMarker: false));
            }
        }

        /// <summary>每渲染帧重建调试线段网格（双开关均关时清空并隐藏，零绘制开销）。</summary>
        public void Tick()
        {
            if (_disposed) return;

            bool drawHitbox = _settings.DrawHitboxCapsules;
            bool drawRays = _settings.DrawBallisticsRays;

            if (!drawRays && _rays.Count > 0) _rays.Clear();
            if (!drawHitbox && !drawRays)
            {
                if (_host != null && _host.activeSelf) _host.SetActive(false);
                return;
            }

            _verts.Clear();
            _colors.Clear();
            _indices.Clear();

            if (drawHitbox) AppendHitboxCapsules();
            if (drawRays) AppendBallisticRays();

            if (_verts.Count == 0)
            {
                if (_host != null && _host.activeSelf) _host.SetActive(false);
                return;
            }

            EnsureRenderer();
            if (!_host.activeSelf) _host.SetActive(true);

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetIndices(_indices, MeshTopology.Lines, 0, calculateBounds: true);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _rays.Clear();
            _verts.Clear();
            _colors.Clear();
            _indices.Clear();
            if (_mesh != null) { UnityObjects.Destroy(_mesh); _mesh = null; }
            if (_material != null) { UnityObjects.Destroy(_material); _material = null; }
            if (_host != null) { UnityObjects.Destroy(_host); _host = null; }
        }

        private void AppendHitboxCapsules()
        {
            HitboxCapsule[] stateCapsules = _state.HitboxCapsules != null && _state.HitboxCapsules.Length > 0
                ? _state.HitboxCapsules : null;
            HumanoidHitboxProfile fallback = stateCapsules == null ? HumanoidHitboxProfile.Default : null;
            int capsuleCount = stateCapsules != null ? stateCapsules.Length : fallback.Count;

            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((_state.AliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;
                ref EntityState e = ref _state.Entities[i];
                if (e.Hp <= 0) continue;
                if (_localEntityId != 0 && e.Id == _localEntityId) continue;

                float cy = SimTrig.Cos(e.Yaw);
                float sy = SimTrig.Sin(e.Yaw);

                for (int k = 0; k < capsuleCount; k++)
                {
                    ref readonly HitboxCapsule cap = ref (stateCapsules != null ? ref stateCapsules[k] : ref fallback[k]);
                    Vector3 a = LocalToWorld(in e.Pos, cy, sy, in cap.LocalA);
                    Vector3 b = LocalToWorld(in e.Pos, cy, sy, in cap.LocalB);
                    Color col = ColorForZone(cap.Zone);
                    AddCapsuleWire(a, b, cap.Radius, col);
                }
            }
        }

        private void AppendBallisticRays()
        {
            float now = Time.unscaledTime;
            for (int i = _rays.Count - 1; i >= 0; i--)
            {
                DebugRay ray = _rays[i];
                float remain = ray.ExpireTime - now;
                if (remain <= 0f)
                {
                    _rays.RemoveAt(i);
                    continue;
                }

                float alpha = Mathf.Clamp01(remain / RayLifetimeSeconds);
                Color col = ray.Color;
                col.a *= alpha;
                AddLine(ray.Start, ray.End, col);

                if (ray.DrawHitMarker)
                {
                    Vector3 p = ray.End;
                    AddLine(p + Vector3.left * HitMarkerHalfSize, p + Vector3.right * HitMarkerHalfSize, col);
                    AddLine(p + Vector3.down * HitMarkerHalfSize, p + Vector3.up * HitMarkerHalfSize, col);
                    AddLine(p + Vector3.back * HitMarkerHalfSize, p + Vector3.forward * HitMarkerHalfSize, col);
                }
            }
        }

        private bool TryGetMuzzle(long entityId, out Vector3 muzzle)
        {
            muzzle = default;
            if (entityId == 0 || !_state.TryResolve(entityId, out int slot)) return false;
            ref EntityState shooter = ref _state.Entities[slot];
            SimVector3 m = _state.Values.Geometry.MuzzleOrigin(shooter.Pos, shooter.Yaw);
            muzzle = new Vector3(m.X, m.Y, m.Z);
            return true;
        }

        private Vector3 ForwardOf(long entityId)
        {
            if (entityId == 0 || !_state.TryResolve(entityId, out int slot)) return Vector3.forward;
            float yaw = _state.Entities[slot].Yaw;
            return new Vector3(SimTrig.Cos(yaw), 0f, SimTrig.Sin(yaw));
        }

        /// <summary>
        /// 与 <see cref="LiteSim.Combat.Shooting.SimRaycast.RaycastEntities"/> 互逆的局部→世界变换：
        /// 局部 X=右、Y=上、Z=前。
        /// </summary>
        private static Vector3 LocalToWorld(in SimVector3 pos, float cy, float sy, in SimVector3 local)
        {
            float wx = pos.X + local.X * sy + local.Z * cy;
            float wy = pos.Y + local.Y;
            float wz = pos.Z - local.X * cy + local.Z * sy;
            return new Vector3(wx, wy, wz);
        }

        private static Color ColorForZone(HitboxZone zone)
        {
            switch (zone)
            {
                case HitboxZone.Head: return HeadColor;
                case HitboxZone.Torso: return TorsoColor;
                default: return LimbColor;
            }
        }

        private void AddCapsuleWire(Vector3 a, Vector3 b, float radius, Color col)
        {
            Vector3 axis = b - a;
            float len = axis.magnitude;
            Vector3 up = len > 1e-5f ? axis / len : Vector3.up;
            Vector3 refVec = Mathf.Abs(Vector3.Dot(up, Vector3.up)) < 0.95f ? Vector3.up : Vector3.right;
            Vector3 right = Vector3.Cross(refVec, up).normalized;
            Vector3 forward = Vector3.Cross(up, right).normalized;

            AddCircle(a, right, forward, radius, col);
            AddCircle(b, right, forward, radius, col);

            AddLine(a + right * radius, b + right * radius, col);
            AddLine(a - right * radius, b - right * radius, col);
            AddLine(a + forward * radius, b + forward * radius, col);
            AddLine(a - forward * radius, b - forward * radius, col);

            AddHalfArc(b, right, up, radius, col);
            AddHalfArc(b, forward, up, radius, col);
            AddHalfArc(a, right, -up, radius, col);
            AddHalfArc(a, forward, -up, radius, col);
        }

        private void AddCircle(Vector3 center, Vector3 u, Vector3 v, float radius, Color col)
        {
            float step = 2f * Mathf.PI / CircleSegments;
            Vector3 prev = center + u * radius;
            for (int i = 1; i <= CircleSegments; i++)
            {
                float angle = step * i;
                Vector3 cur = center + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
                AddLine(prev, cur, col);
                prev = cur;
            }
        }

        private void AddHalfArc(Vector3 center, Vector3 u, Vector3 pole, float radius, Color col)
        {
            const int halfSegs = CircleSegments / 2;
            float step = Mathf.PI / halfSegs;
            Vector3 prev = center + u * radius;
            for (int i = 1; i <= halfSegs; i++)
            {
                float angle = step * i;
                Vector3 cur = center + (u * Mathf.Cos(angle) + pole * Mathf.Sin(angle)) * radius;
                AddLine(prev, cur, col);
                prev = cur;
            }
        }

        private void AddLine(Vector3 p0, Vector3 p1, Color col)
        {
            int baseIdx = _verts.Count;
            _verts.Add(p0);
            _verts.Add(p1);
            _colors.Add(col);
            _colors.Add(col);
            _indices.Add(baseIdx);
            _indices.Add(baseIdx + 1);
        }

        private void EnsureRenderer()
        {
            if (_host != null) return;
            _host = new GameObject("Dev_CombatDebugLines");
            _host.hideFlags = HideFlags.DontSave;

            _mesh = new Mesh { name = "Dev_CombatDebugLinesMesh" };
            _mesh.MarkDynamic();

            Shader shader = Shader.Find("Hidden/Internal-Colored")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            // 透视半透明叠画：忽略深度测试（ZTest Always），不被角色模型遮挡头/躯干受击盒。
            _material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            _material.SetInt("_ZWrite", 0);
            _material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay;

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
#endif
