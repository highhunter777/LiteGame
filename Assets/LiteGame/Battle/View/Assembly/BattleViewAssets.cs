using LiteGame.App.Diagnostics.Logging;
using LiteGame.Battle.View.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Adapters.Unity.Objects;
using LiteFramework.Services.Animation.Loading;
using UnityEngine;
using LiteFramework.Services.UI.Style;
using LiteFramework.Services.UI.Style.Theme;

using LiteGame.Battle.Characters.Profiles;
using LiteGame.Battle.Feedback;
using LiteGame.Battle.Feedback.DamageNumbers;
using LiteGame.Battle.Hud.Model;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Content.Loading;


namespace LiteGame.Battle.View.Assembly
{
    /// <summary>
    /// 对局视图的**资源取件域**：角色 prefab / 激光束 / HUD prefab / 出生保护壳 / 飘字底件与四档材质 / 片段清单 / 四组音效——全部经内容服务租约并登记视图作用域。
    /// </summary>
    internal sealed class BattleViewAssets
    {
        /// <summary>玩家实体 prefab（内容包路径；资源缺失时**无角色视图**——不造占位替身）。</summary>
        internal const string EntityPrefab = SimView.DefaultEntityPrefab;

        /// <summary>瞄准激光束 prefab（内容包路径：Assets/FX 归置副本 fx_lazer_sight——KriptoFX Lazer 单源）。</summary>
        internal const string LaserSightPrefab = "Assets/LiteGame/Battle/Content/FX/fx_lazer_sight.prefab";

        /// <summary>伤害数字底件 prefab（世界空间 TMP 飘字；实例由驱动按预算逐条实例化）。</summary>
        internal const string DamageNumberPrefab = "Assets/LiteGame/Battle/Content/FX/fx_damage_number.prefab";

        /// <summary>出生保护壳件 prefab（FX 域；**金色**半透明包裹壳——表现件走 ShareResource/FX，收集组件级热更）。</summary>
        private const string ProtectionShellPrefab = "Assets/LiteGame/Battle/Content/FX/fx_spawn_protection.prefab";

        /// <summary>伤害数字逐档材质（黑描边+软影+按档光晕；面部颜色归顶点渐变，不进材质）。
        /// **四档路径与 builder（AgentScripts/BuildDamageNumberAssets）单源同串**——任缺整组不注入。</summary>
        private const string DamageNumberMatCaused = "Assets/LiteGame/Battle/Content/FX/fx_damage_number_caused.mat";
        private const string DamageNumberMatCausedCrit = "Assets/LiteGame/Battle/Content/FX/fx_damage_number_caused_crit.mat";
        private const string DamageNumberMatReceived = "Assets/LiteGame/Battle/Content/FX/fx_damage_number_received.mat";
        private const string DamageNumberMatReceivedCrit = "Assets/LiteGame/Battle/Content/FX/fx_damage_number_received_crit.mat";

        /// <summary>角色片段清单（去 AC 主路径的片源：键→Clip 显式引用的纯配置资产）。
        /// 路径单源在动画 Profile——角色族配置归一处。</summary>
        private const string ClipManifestPath = CombatGirlsAnimationProfile.ClipManifestPath;

        private readonly IContentService _content;
        private readonly ClientScope _viewScope;
        private readonly Transform _viewRoot;
        private readonly Func<UIThemeAsset> _themeProvider;
        private readonly List<AssetLease<AudioClip>> _audioLeases = new List<AssetLease<AudioClip>>(4);

        public BattleViewAssets(IContentService content, ClientScope viewScope, Transform viewRoot,
            Func<UIThemeAsset> themeProvider)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _viewScope = viewScope ?? throw new ArgumentNullException(nameof(viewScope));
            _viewRoot = viewRoot ?? throw new ArgumentNullException(nameof(viewRoot));
            _themeProvider = themeProvider;
        }

        public GameObject Prefab { get; private set; }
        public AssetLease<GameObject> PrefabLease { get; private set; }
        public GameObject LaserBeam { get; private set; }
        public AssetLease<GameObject> LaserLease { get; private set; }
        public GameObject HudInstance { get; private set; }
        public BattleHudView HudView { get; private set; }
        public AssetLease<GameObject> HudLease { get; private set; }
        public AssetLease<GameObject> ProtectionShellLease { get; private set; }
        public AssetLease<GameObject> DamageNumberLease { get; private set; }
        public DamageNumberMaterialSet DamageNumberMaterials { get; private set; }
        public AssetLease<AnimationClipManifest> ClipManifestLease { get; private set; }
        public IReadOnlyList<AssetLease<AudioClip>> AudioLeases => _audioLeases;

        /// <summary>取全部对局表现资源（角色 prefab → 激光束 → HUD → 保护壳 → 飘字底件 → 逐档材质 → 片段清单 → 音效 clip）。
        /// 逐项失败只降级该项（缺角色资源＝无角色视图），不把缺美术当对局失败。</summary>
        public async UniTask LoadAsync(CancellationToken ct)
        {
            ThrowIfCancellationRequested(ct);
            await AcquireEntityPrefabAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireLaserSightAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireHudAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireProtectionShellAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireDamageNumberAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireDamageNumberMaterialsAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireClipManifestAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireAudioClipsAsync(ct);
            ThrowIfCancellationRequested(ct);
        }

        /// <summary>按 location 反查已取得的 clip（缺 = null——驱动按 kind 降级）。</summary>
        public AudioClip LeasedClip(string location)
        {
            for (int i = 0; i < _audioLeases.Count; i++)
                if (_audioLeases[i].Key == location)
                    return _audioLeases[i].Asset;
            return null;
        }

        /// <summary>把 HUD 根件移交给 HUD 装配器；移交后取件域只保留借用的视图读口。</summary>
        public GameObject TakeHudInstance()
        {
            GameObject instance = HudInstance;
            HudInstance = null;
            return instance;
        }

        /// <summary>归还前清引用；尚未移交的 HUD 根件由取件域销毁。</summary>
        public void ClearReferences()
        {
            if (HudInstance != null)
            {
                UnityObjects.Destroy(HudInstance);
            }
            HudInstance = null;
            HudView = null;
            Prefab = null;
            PrefabLease = null;
            LaserBeam = null;
            LaserLease = null;
            HudLease = null;
            ProtectionShellLease = null;
            DamageNumberLease = null;
            DamageNumberMaterials = null;
            ClipManifestLease = null;
            _audioLeases.Clear();
        }

        /// <summary>
        /// 单件取件收口：租约 → 登记视图作用域 → 交给调用点实例化/注入；内容失败警告并降级，取消/关闭向上传播。
        /// 日志前缀由调用点给（各件文案单源在调用点），返回 null = 已降级。
        /// </summary>
        private async UniTask<AssetLease<T>> AcquireAsync<T>(string location, string degradePrefix,
            Action<AssetLease<T>> use, CancellationToken ct, Action onFail = null) where T : UnityEngine.Object
        {
            AssetLease<T> lease = null;
            bool registered = false;
            try
            {
                ThrowIfCancellationRequested(ct);
                lease = await _content.AcquireAsync<T>(location, ct: ct);
                ThrowIfCancellationRequested(ct);
                _viewScope.Register(lease);
                registered = true;
                ThrowIfCancellationRequested(ct);
                use?.Invoke(lease);
                ThrowIfCancellationRequested(ct);
                return lease;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException) && !(ex is ObjectDisposedException))
            {
                ThrowIfCancellationRequested(ct);
                Log.Warning($"{degradePrefix}:{location}（{ex.Message}）", GameLogTags.Battle);
                onFail?.Invoke();
                return null;
            }
            finally
            {
                if (!registered) lease?.Dispose();
            }
        }

        private void ThrowIfCancellationRequested(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _viewScope.Token.ThrowIfCancellationRequested();
        }

        /// <summary>取玩家实体 prefab（经内容服务租约）。资源包未入库的克隆或加载失败时**无角色视图**——
        /// 工厂拒绝＝无实体可见（EntityViewMap 契约），不造占位替身。</summary>
        private async UniTask AcquireEntityPrefabAsync(CancellationToken ct)
        {
            AssetLease<GameObject> lease = await AcquireAsync<GameObject>(EntityPrefab, "实体 prefab 缺失，本局无角色视图",
                acquired => Prefab = acquired.Asset, ct, onFail: () => Prefab = null);
            ThrowIfCancellationRequested(ct);
            PrefabLease = lease;
        }

        /// <summary>取瞄准激光束 prefab 并实例化（实例挂 _viewRoot 随离场拆）。资源缺失/加载失败 → **静默降级**。</summary>
        private async UniTask AcquireLaserSightAsync(CancellationToken ct)
        {
            AssetLease<GameObject> lease = await AcquireAsync<GameObject>(LaserSightPrefab, "激光束 prefab 缺失/加载失败，瞄准激光降级",
                acquired =>
                {
                    LaserBeam = UnityEngine.Object.Instantiate(acquired.Asset, _viewRoot);
                    LaserBeam.name = "LaserSight";
                    LaserBeam.SetActive(false);
                }, ct, onFail: () => LaserBeam = null);
            ThrowIfCancellationRequested(ct);
            LaserLease = lease;
        }

        /// <summary>
        /// 取战斗 HUD prefab 并实例化（ScreenSpace Overlay 根件随离场销毁）。资源缺失/加载失败 → **静默降级**；
        /// 实例化后失败不留在场景（孤儿清理）。
        /// </summary>
        private async UniTask AcquireHudAsync(CancellationToken ct)
        {
            AssetLease<GameObject> lease = await AcquireAsync<GameObject>(BattleHudView.PrefabLocation, "[Battle] HUD prefab 缺失/加载失败，HUD 降级",
                acquired =>
                {
                    HudInstance = UnityEngine.Object.Instantiate(acquired.Asset);
                    HudInstance.name = "Hud_Battle";
                    HudView = HudInstance.GetComponent<BattleHudView>();
                    ApplyHudTheme();
                }, ct, onFail: () =>
                {
                    if (HudInstance != null) UnityObjects.Destroy(HudInstance);
                    HudInstance = null;
                    HudView = null;
                });
            ThrowIfCancellationRequested(ct);
            HudLease = lease;
        }

        /// <summary>HUD 状态色注入（P2-3 B4）：provider 已装载 → `UIThemeBinder` 注入；null/资产缺失保持烘焙值并 Warning 一次（本局）。</summary>
        private void ApplyHudTheme()
        {
            if (_themeProvider == null || HudInstance == null) return;
            SafeCall.Invoke(() =>
            {
                UIThemeAsset asset = _themeProvider();
                if (asset == null)
                {
                    Log.Warning("[Battle] 主题资产未就绪——HUD 保持 prefab 烘焙值（状态色不注入）", LogTag.UI);
                    return;
                }
                UIThemeBinder.Apply(HudInstance, UIStyleResolver.FromAsset(asset), "HUD");
            }, "BattleViewAssets.ApplyHudTheme");
        }

        /// <summary>取出生保护壳 prefab 租约（FX 域；实例由保护壳驱动按槽位惰性创建）。资源缺失 → **静默降级**。</summary>
        private async UniTask AcquireProtectionShellAsync(CancellationToken ct)
        {
            AssetLease<GameObject> lease = await AcquireAsync<GameObject>(ProtectionShellPrefab,
                "出生保护壳缺失/加载失败，保护特效降级", null, ct);
            ThrowIfCancellationRequested(ct);
            ProtectionShellLease = lease;
        }

        /// <summary>取伤害数字底件 prefab（只取租约不实例化——实例由驱动工厂按预算逐条实例化）。资源缺失 → **静默降级**。</summary>
        private async UniTask AcquireDamageNumberAsync(CancellationToken ct)
        {
            AssetLease<GameObject> lease = await AcquireAsync<GameObject>(DamageNumberPrefab,
                "伤害数字底件缺失/加载失败，飘字降级", null, ct);
            ThrowIfCancellationRequested(ct);
            DamageNumberLease = lease;
        }

        /// <summary>
        /// 取伤害数字逐档材质（黑描边/软影/按档光晕）。**整组注入**：任缺一档 → 整组不注入
        /// （警告），飘字退回底件默认材质——不做部分档位的混合观感。取件序 = 构造参数序（enum 序）。
        /// </summary>
        private async UniTask AcquireDamageNumberMaterialsAsync(CancellationToken ct)
        {
            string[] locations =
            {
                DamageNumberMatCaused,
                DamageNumberMatCausedCrit,
                DamageNumberMatReceived,
                DamageNumberMatReceivedCrit,
            };
            var materials = new Material[locations.Length];
            for (int i = 0; i < locations.Length; i++)
            {
                AssetLease<Material> lease = await AcquireAsync<Material>(locations[i],
                    "伤害数字材质缺失/加载失败，飘字退回默认材质", null, ct);
                ThrowIfCancellationRequested(ct);
                if (lease == null) return;                       // 整组不注入（已取件租约已登记，随作用域归还）
                materials[i] = lease.Asset;
            }
            DamageNumberMaterials = new DamageNumberMaterialSet(
                materials[0], materials[1], materials[2], materials[3]);
        }

        /// <summary>取角色片段清单（键→Clip 显式引用的纯配置）。资源缺失 → **静默降级**：驱动回退控制器便利源。</summary>
        private async UniTask AcquireClipManifestAsync(CancellationToken ct)
        {
            AssetLease<AnimationClipManifest> lease = await AcquireAsync<AnimationClipManifest>(ClipManifestPath,
                "片段清单缺失/加载失败，动画回退控制器便利源", null, ct);
            ThrowIfCancellationRequested(ct);
            ClipManifestLease = lease;
        }

        /// <summary>取对局音效 clip 租约（开火/命中/爆头/死亡——逐条独立降级，单条缺失只静默该 kind）。</summary>
        private async UniTask AcquireAudioClipsAsync(CancellationToken ct)
        {
            string[] locations =
            {
                BattleAudioDriver.FireClipLocation,
                BattleAudioDriver.HitClipLocation,
                BattleAudioDriver.CritClipLocation,
                BattleAudioDriver.DeathClipLocation,
            };
            foreach (string location in locations)
            {
                AssetLease<AudioClip> lease = await AcquireAsync<AudioClip>(location,
                    "音效缺失/加载失败，该音降级", null, ct);
                ThrowIfCancellationRequested(ct);
                if (lease != null) _audioLeases.Add(lease);
            }
        }
    }
}
