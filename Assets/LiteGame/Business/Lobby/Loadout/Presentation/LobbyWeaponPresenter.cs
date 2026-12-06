using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.Loadout;
using UnityEngine;

namespace LiteGame.Business.Lobby.Loadout.Presentation
{
    /// <summary>
    /// 大厅 / 背包 3D 角色实时持枪表现器：
    /// 隐藏角色模型自带步枪节点 <c>root/add_weapon_r/Weapon_Rifle</c>，按当前主武器 id 异步加载对应 ViewPrefab 挂到右手挂点；
    /// 切枪或关闭页面时释放旧实例与资源租约，防并发乱序。
    /// </summary>
    public sealed class LobbyWeaponPresenter : IDisposable
    {
        private const string RightHandAnchorName = "Grip_RightHand";
        private const string LeftHandIdleAnchorName = "Grip_LeftHand_Idle";
        private const string LeftHandAnchorName = "Grip_LeftHand";
        private const string LeftElbowHintName = "Hint_LeftElbow";

        private readonly Transform _socket;
        private readonly GameObject _builtInRifle;
        private readonly int _stageLayer;
        private readonly LobbyStageIkBehaviour _ikBehaviour;

        private IWeaponPrefabLease _activeLease;
        private GameObject _activeInstance;
        private int _currentWeaponId = int.MinValue;
        private int _generation;
        private bool _disposed;

        public LobbyWeaponPresenter(Transform characterRoot, Animator animator = null)
        {
            if (characterRoot == null) return;
            _socket = characterRoot.Find("root/add_weapon_r");
            Transform builtIn = _socket != null ? _socket.Find("Weapon_Rifle") : null;
            _builtInRifle = builtIn != null ? builtIn.gameObject : null;
            _stageLayer = characterRoot.gameObject.layer;

            Animator resolvedAnimator = animator != null ? animator : characterRoot.GetComponent<Animator>();
            if (resolvedAnimator != null && resolvedAnimator.isHuman)
            {
                _ikBehaviour = resolvedAnimator.gameObject.GetComponent<LobbyStageIkBehaviour>();
                if (_ikBehaviour == null)
                    _ikBehaviour = resolvedAnimator.gameObject.AddComponent<LobbyStageIkBehaviour>();
                _ikBehaviour.Initialize(resolvedAnimator);
            }
        }

        public void SetLeftIkWeight(float weight) => _ikBehaviour?.SetLeftIkWeight(weight);

        public void ShowWeapon(int weaponDefId, IWeaponCatalogService catalog, CancellationToken ct)
        {
            if (_disposed || _socket == null) return;
            if (_currentWeaponId == weaponDefId && _activeInstance != null) return;
            _currentWeaponId = weaponDefId;
            int gen = ++_generation;

            if (catalog == null || weaponDefId < 0)
            {
                ClearSpawnedAndRestoreBuiltIn();
                return;
            }

            LoadAndAttachAsync(weaponDefId, catalog, gen, ct).ForgetLogged("LobbyWeaponPresenter.load");
        }

        public void Clear()
        {
            _generation++;
            _currentWeaponId = int.MinValue;
            ClearSpawnedAndRestoreBuiltIn();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Clear();
        }

        private async UniTask LoadAndAttachAsync(int weaponDefId, IWeaponCatalogService catalog, int gen, CancellationToken ct)
        {
            IWeaponPrefabLease lease = null;
            try
            {
                lease = await catalog.LoadWeaponPrefabAsync(weaponDefId, ct);
            }
            catch (OperationCanceledException)
            {
                lease?.Dispose();
                return;
            }
            catch (Exception ex)
            {
                lease?.Dispose();
                Log.Warning($"大厅角色加载武器视图失败（id={weaponDefId}）：{ex.Message}", GameLogTags.View);
                if (!_disposed && gen == _generation) ClearSpawnedAndRestoreBuiltIn();
                return;
            }

            GameObject prefab = lease?.PrefabObject as GameObject;
            if (_disposed || gen != _generation || _socket == null || prefab == null)
            {
                lease?.Dispose();
                if (!_disposed && gen == _generation) ClearSpawnedAndRestoreBuiltIn();
                return;
            }

            DestroySpawned();
            _activeLease = lease;
            if (_builtInRifle != null) _builtInRifle.SetActive(false);

            GameObject inst = UnityEngine.Object.Instantiate(prefab, _socket, false);
            inst.name = $"EquippedWeapon_{weaponDefId}";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            SetLayerRecursively(inst.transform, _stageLayer);
            _activeInstance = inst;

            if (_ikBehaviour != null)
            {
                Transform rightGrip = FindDeep(inst.transform, RightHandAnchorName);
                Transform leftGrip = FindDeep(inst.transform, LeftHandIdleAnchorName)
                    ?? FindDeep(inst.transform, LeftHandAnchorName);
                Transform leftHint = FindDeep(inst.transform, LeftElbowHintName);
                _ikBehaviour.BindWeapon(inst.transform, rightGrip, leftGrip, leftHint);
            }
        }

        private void ClearSpawnedAndRestoreBuiltIn()
        {
            DestroySpawned();
            if (_builtInRifle != null) _builtInRifle.SetActive(true);
        }

        private void DestroySpawned()
        {
            _ikBehaviour?.ClearWeapon();
            if (_activeInstance != null)
            {
                UnityEngine.Object.Destroy(_activeInstance);
                _activeInstance = null;
            }
            _activeLease?.Dispose();
            _activeLease = null;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name) return child;
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static void SetLayerRecursively(Transform node, int layer)
        {
            node.gameObject.layer = layer;
            for (int i = 0; i < node.childCount; i++)
                SetLayerRecursively(node.GetChild(i), layer);
        }
    }
}
