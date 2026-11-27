using System;
using System.Collections.Generic;
using LiteFramework.Adapters.Unity;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik;
using LiteGame.Battle.Combat.Weapons.Presentation;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip
{
    /// <summary>
    /// 单角色槽位的独立武器实例托管器：在角色 <c>Socket_Weapon</c> 下按武器定义 Id 懒建并切换激活武器，
    /// 同步手部 IK 握持锚点、按握持原型切换 <see cref="RuntimeAnimatorController"/> 与驱动开火程序化微动。
    /// </summary>
    internal sealed class SlotWeaponPresenter : IDisposable
    {
        private readonly Animator _animator;
        private readonly RuntimeAnimatorController _baseController;
        private readonly Transform _socket;
        private readonly WeaponPresentationCatalog _catalog;
        private readonly IReadOnlyDictionary<int, GameObject> _prefabs;
        private readonly IReadOnlyDictionary<string, RuntimeAnimatorController> _archetypeControllers;
        private readonly WeaponHandIkDriver _handIk;
        private readonly Dictionary<int, GameObject> _instances = new Dictionary<int, GameObject>(2);
        private readonly WeaponProceduralMotion _motion = new WeaponProceduralMotion();

        private int _activeDefId = -1;
        private WeaponVisualSpec _activeSpec;
        private bool _disposed;

        public Transform ActiveWeaponRoot { get; private set; }
        public Transform ActiveMuzzle { get; private set; }
        public Transform ActiveLeftGrip { get; private set; }
        public Transform ActiveLeftIdleGrip { get; private set; }
        public Transform ActiveLeftRunGrip { get; private set; }
        public Transform ActiveLeftElbowHint { get; private set; }
        public Transform ActiveRightGrip { get; private set; }
        public Transform ActiveRightElbowHint { get; private set; }
        public Transform ActiveReloadActionGrip { get; private set; }

        /// <summary>肩托模式下当前武器根在 <see cref="Pivot"/> 局部空间的位置（Stock_Butt 对齐 Shoulder_Pocket）。</summary>
        public Vector3 ShoulderedLocalPosition { get; private set; }

        /// <summary>右手挂点（随动画模式：武器握把对齐右手）。</summary>
        public Transform Socket => _socket;

        /// <summary>胸腔持枪枢轴（肩托模式：枪托贴肩，双手 IK 到武器锚点）；缺失时退化为纯右手挂点。</summary>
        public Transform Pivot { get; }

        public Vector3 BaseLocalPosition => _motion.BaseLocalPosition;
        public Quaternion BaseLocalRotation => _motion.BaseLocalRotation;
        public WeaponVisualSpec ActiveSpec => _activeSpec;
        public bool HasSocket => _socket != null;

        public SlotWeaponPresenter(Animator animator, Transform socket, WeaponPresentationCatalog catalog,
            IReadOnlyDictionary<int, GameObject> prefabs,
            IReadOnlyDictionary<string, RuntimeAnimatorController> archetypeControllers,
            WeaponHandIkDriver handIk)
        {
            _animator = animator;
            _baseController = animator != null ? animator.runtimeAnimatorController : null;
            _socket = socket;
            _catalog = catalog ?? WeaponPresentationCatalog.Default;
            _prefabs = prefabs;
            _archetypeControllers = archetypeControllers;
            _handIk = handIk;
            Pivot = animator != null ? WeaponMounts.FindWeaponPivot(animator.transform) : null;
        }

        public void Sync(int weaponDefId, float dt)
        {
            if (_disposed) return;

            if (weaponDefId != _activeDefId)
                SwitchTo(weaponDefId);

            _motion.Tick(dt);
        }

        public void OnFire()
        {
            if (_disposed) return;
            _motion.OnFire();
        }

        /// <summary>换弹拉栓阶段同步驱动枪栓（Bolt）往复，使右手拉栓 IK 与枪栓实体联动。</summary>
        public void SetReloadPartCycle(float normalized01)
        {
            if (_disposed) return;
            _motion.SetReloadPartCycle(normalized01);
        }

        private void SwitchTo(int weaponDefId)
        {
            _motion.Reset();
            if (_activeDefId >= 0 && _instances.TryGetValue(_activeDefId, out GameObject prev) && prev != null)
                prev.SetActive(false);

            _activeDefId = weaponDefId;
            ActiveWeaponRoot = null;
            ActiveMuzzle = null;
            ActiveLeftGrip = null;
            ActiveLeftIdleGrip = null;
            ActiveLeftRunGrip = null;
            ActiveLeftElbowHint = null;
            ActiveRightGrip = null;
            ActiveRightElbowHint = null;
            ActiveReloadActionGrip = null;
            ShoulderedLocalPosition = Vector3.zero;
            _activeSpec = default;

            if (weaponDefId < 0 || !_catalog.TryGet(weaponDefId, out WeaponVisualSpec spec))
            {
                _handIk?.BindWeaponRoot(null, ReloadFreeHand.Right);
                ApplyArchetypeController(null);
                return;
            }

            _activeSpec = spec;
            ApplyArchetypeController(spec.Archetype);

            if (_socket != null)
            {
                GameObject instance = GetOrCreateInstance(weaponDefId);
                if (instance != null)
                {
                    instance.SetActive(true);
                    ActiveWeaponRoot = instance.transform;
                    ActiveWeaponRoot.localRotation = Quaternion.identity;
                    ActiveWeaponRoot.localScale = Vector3.one;
                    ActiveMuzzle = FindDeep(ActiveWeaponRoot, "Muzzle");
                    ActiveLeftGrip = FindDeep(ActiveWeaponRoot, WeaponHandIkDriver.LeftHandAnchorName);
                    ActiveLeftIdleGrip = FindDeep(ActiveWeaponRoot, WeaponHandIkDriver.LeftHandIdleAnchorName);
                    ActiveLeftRunGrip = FindDeep(ActiveWeaponRoot, WeaponHandIkDriver.LeftHandRunAnchorName);
                    ActiveLeftElbowHint = FindDeep(ActiveWeaponRoot, WeaponHandIkDriver.LeftElbowHintName);
                    ActiveRightGrip = FindDeep(ActiveWeaponRoot, WeaponHandIkDriver.RightHandAnchorName);
                    ActiveRightElbowHint = FindDeep(ActiveWeaponRoot, WeaponHandIkDriver.RightElbowHintName);
                    ActiveReloadActionGrip = FindDeep(ActiveWeaponRoot, WeaponHandIkDriver.ReloadActionAnchorName);
                    ShoulderedLocalPosition = WeaponMounts.ShoulderedLocalPosition(Pivot, ActiveWeaponRoot);
                    ActiveWeaponRoot.localPosition = Pivot != null ? ShoulderedLocalPosition : Vector3.zero;
                }
            }

            _handIk?.BindWeaponRoot(ActiveWeaponRoot, spec.ReloadFreeHand);
            _motion.Bind(ActiveWeaponRoot, in spec);
        }

        private GameObject GetOrCreateInstance(int weaponDefId)
        {
            if (_instances.TryGetValue(weaponDefId, out GameObject cached) && cached != null)
                return cached;

            if (_prefabs == null || !_prefabs.TryGetValue(weaponDefId, out GameObject prefab) || prefab == null)
                return null;

            // 有胸腔枢轴时武器挂在枢轴下（右臂 IK 不会带动武器），否则挂右手挂点。
            Transform parent = Pivot != null ? Pivot : _socket;
            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = prefab.name;
            _instances[weaponDefId] = go;
            return go;
        }

        private void ApplyArchetypeController(string archetype)
        {
            if (_animator == null) return;
            RuntimeAnimatorController target = _baseController;
            if (!string.IsNullOrEmpty(archetype) && _archetypeControllers != null
                && _archetypeControllers.TryGetValue(archetype, out RuntimeAnimatorController overrideCtrl)
                && overrideCtrl != null)
            {
                target = overrideCtrl;
            }

            if (target != null && _animator.runtimeAnimatorController != target)
                _animator.runtimeAnimatorController = target;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _motion.Reset();
            foreach (var pair in _instances)
            {
                if (pair.Value != null) UnityObjects.Destroy(pair.Value);
            }
            _instances.Clear();
            ActiveWeaponRoot = null;
            ActiveMuzzle = null;
            ActiveLeftGrip = null;
            ActiveLeftIdleGrip = null;
            ActiveLeftRunGrip = null;
            ActiveLeftElbowHint = null;
            ActiveRightGrip = null;
            ActiveRightElbowHint = null;
            ActiveReloadActionGrip = null;
            _activeDefId = -1;
            if (_animator != null && _baseController != null && _animator.runtimeAnimatorController != _baseController)
                _animator.runtimeAnimatorController = _baseController;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name) return child;
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
