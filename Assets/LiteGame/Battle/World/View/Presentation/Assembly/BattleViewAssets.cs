using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.Hud.Presentation.Model;
using LiteGame.App.Contracts;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Adapters.Unity;
using UnityEngine;

using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Content.Loading;


namespace LiteGame.Battle.World.View.Presentation.Assembly
{
    /// <summary>
    /// 对局视图的**资源取件域**：角色 prefab / 激光束 / HUD prefab / 出生保护壳 / 飘字底件与四档材质 / 四组音效——全部经内容服务租约并登记视图作用域。
    /// </summary>
    internal sealed class BattleViewAssets
    {
        internal const string EntityPrefab = AssetKeys.Battle.DefaultEntityPrefab;
        internal const string LaserSightPrefab = AssetKeys.Battle.LaserSightPrefab;
        internal const string DamageNumberPrefab = AssetKeys.Battle.DamageNumberPrefab;

        private const string BodyGlowMaterialPath = AssetKeys.Battle.BodyGlowMaterial;
        private const string DamageNumberMatCaused = AssetKeys.Battle.DamageNumberMatCaused;
        private const string DamageNumberMatCausedCrit = AssetKeys.Battle.DamageNumberMatCausedCrit;
        private const string DamageNumberMatReceived = AssetKeys.Battle.DamageNumberMatReceived;
        private const string DamageNumberMatReceivedCrit = AssetKeys.Battle.DamageNumberMatReceivedCrit;

        private readonly IContentService _content;
        private readonly ClientScope _viewScope;
        private readonly Transform _viewRoot;
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly List<AssetLease<AudioClip>> _audioLeases = new List<AssetLease<AudioClip>>(8);
        private readonly Dictionary<int, GameObject> _weaponPrefabs = new Dictionary<int, GameObject>(4);
        private readonly Dictionary<string, RuntimeAnimatorController> _archetypeControllers =
            new Dictionary<string, RuntimeAnimatorController>(StringComparer.OrdinalIgnoreCase);

        public BattleViewAssets(IContentService content, ClientScope viewScope, Transform viewRoot,
            WeaponPresentationCatalog weaponPresentation = null)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _viewScope = viewScope ?? throw new ArgumentNullException(nameof(viewScope));
            _viewRoot = viewRoot ?? throw new ArgumentNullException(nameof(viewRoot));
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
        }

        public GameObject Prefab { get; private set; }
        public AssetLease<GameObject> PrefabLease { get; private set; }
        public GameObject LaserBeam { get; private set; }
        public AssetLease<GameObject> LaserLease { get; private set; }
        public GameObject HudInstance { get; private set; }
        public BattleHudView HudView { get; private set; }
        public AssetLease<GameObject> HudLease { get; private set; }
        public AssetLease<Material> BodyGlowMaterialLease { get; private set; }
        public AssetLease<GameObject> DamageNumberLease { get; private set; }
        public DamageNumberMaterialSet DamageNumberMaterials { get; private set; }
        public WeaponReloadAudioPreset ReloadAudioPreset { get; private set; }
        public CharacterMovementAudioPreset MovementAudioPreset { get; private set; }
        public IReadOnlyList<AssetLease<AudioClip>> AudioLeases => _audioLeases;
        public IReadOnlyDictionary<int, GameObject> WeaponPrefabs => _weaponPrefabs;
        public IReadOnlyDictionary<string, RuntimeAnimatorController> ArchetypeControllers => _archetypeControllers;

        /// <summary>取全部对局表现资源（角色 prefab → 武器 prefab/覆写控制器 → 激光束 → HUD → 保护壳 → 飘字底件 → 逐档材质 → 音效 clip）。
        /// 逐项失败只降级该项（缺角色资源＝无角色视图），不把缺美术当对局失败。</summary>
        public async UniTask LoadAsync(CancellationToken ct)
        {
            ThrowIfCancellationRequested(ct);
            await AcquireEntityPrefabAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireWeaponAssetsAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireLaserSightAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireHudAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireBodyGlowMaterialAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireDamageNumberAsync(ct);
            ThrowIfCancellationRequested(ct);
            await AcquireDamageNumberMaterialsAsync(ct);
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
            BodyGlowMaterialLease = null;
            DamageNumberLease = null;
            DamageNumberMaterials = null;
            ReloadAudioPreset = null;
            MovementAudioPreset = null;
            _audioLeases.Clear();
            _weaponPrefabs.Clear();
            _archetypeControllers.Clear();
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

                }, ct, onFail: () =>
                {
                    if (HudInstance != null) UnityObjects.Destroy(HudInstance);
                    HudInstance = null;
                    HudView = null;
                });
            ThrowIfCancellationRequested(ct);
            HudLease = lease;
        }

        /// <summary>取出生保护贴身流光材质租约（FX 域）。资源缺失 → 静默降级。</summary>
        private async UniTask AcquireBodyGlowMaterialAsync(CancellationToken ct)
        {
            AssetLease<Material> lease = await AcquireAsync<Material>(BodyGlowMaterialPath,
                "出生保护流光材质缺失/加载失败，保护特效降级", null, ct);
            ThrowIfCancellationRequested(ct);
            BodyGlowMaterialLease = lease;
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

        /// <summary>取在册武器 Prefab 与按原型区分的 AnimatorOverrideController（缺件仅降级该武器）。</summary>
        private async UniTask AcquireWeaponAssetsAsync(CancellationToken ct)
        {
            IReadOnlyList<WeaponVisualSpec> specs = _weaponPresentation.Specs;
            for (int i = 0; i < specs.Count; i++)
            {
                WeaponVisualSpec spec = specs[i];
                if (!string.IsNullOrEmpty(spec.ViewPrefabLocation))
                {
                    AssetLease<GameObject> prefabLease = await AcquireAsync<GameObject>(
                        spec.ViewPrefabLocation, "武器 prefab 缺失/加载失败，该武器无模型降级", null, ct);
                    ThrowIfCancellationRequested(ct);
                    if (prefabLease != null && prefabLease.Asset != null)
                        _weaponPrefabs[spec.WeaponDefId] = prefabLease.Asset;
                }

                string overridePath = NativeAnimatorContract.OverrideControllerPathOf(spec.Archetype);
                if (!string.IsNullOrEmpty(overridePath) && !_archetypeControllers.ContainsKey(spec.Archetype))
                {
                    AssetLease<RuntimeAnimatorController> ctrlLease = await AcquireAsync<RuntimeAnimatorController>(
                        overridePath, "武器原型覆写控制器缺失，回落主控制器", null, ct);
                    ThrowIfCancellationRequested(ct);
                    if (ctrlLease != null && ctrlLease.Asset != null)
                        _archetypeControllers[spec.Archetype] = ctrlLease.Asset;
                }
            }
        }

        /// <summary>取对局音效 clip 租约（通用命中/死亡 + 武器表开火/切枪音，去重后逐条独立降级）。</summary>
        private async UniTask AcquireAudioClipsAsync(CancellationToken ct)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var locations = new List<string>(8);
            void Add(string loc)
            {
                if (!string.IsNullOrEmpty(loc) && seen.Add(loc)) locations.Add(loc);
            }

            Add(BattleAudioDriver.FireClipLocation);
            Add(BattleAudioDriver.HitClipLocation);
            Add(BattleAudioDriver.CritClipLocation);
            Add(BattleAudioDriver.DeathClipLocation);
            IReadOnlyList<WeaponVisualSpec> specs = _weaponPresentation.Specs;
            for (int i = 0; i < specs.Count; i++)
            {
                Add(specs[i].FireSfxLocation);
                Add(specs[i].EquipSfxLocation);
            }

            foreach (string location in locations)
            {
                AssetLease<AudioClip> lease = await AcquireAsync<AudioClip>(location,
                    "音效缺失/加载失败，该音降级", null, ct);
                ThrowIfCancellationRequested(ct);
                if (lease != null) _audioLeases.Add(lease);
            }

            AssetLease<WeaponReloadAudioPreset> reloadLease = await AcquireAsync<WeaponReloadAudioPreset>(
                WeaponReloadAudioPreset.DefaultAssetLocation,
                "武器换弹音效预设缺失/加载失败，换弹音效降级", null, ct);
            ThrowIfCancellationRequested(ct);
            ReloadAudioPreset = reloadLease?.Asset;

            AssetLease<CharacterMovementAudioPreset> movementLease = await AcquireAsync<CharacterMovementAudioPreset>(
                CharacterMovementAudioPreset.DefaultAssetLocation,
                "角色移动音效预设缺失/加载失败，脚步/浮空音效降级", null, ct);
            ThrowIfCancellationRequested(ct);
            MovementAudioPreset = movementLease?.Asset;
        }
    }
}
