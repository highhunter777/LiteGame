using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Loadout.Logic.Contracts;
using LiteProtocol.MetaWire.Loadout;
using LiteSim.Weapon;

namespace LiteGame.Business.Lobby.Loadout.Logic
{
    /// <summary>
    /// 局外 5 套配枪方案客户端服务：
    /// 持有当前账号方案缓存与 revision，支持乐观更新 + 失败回滚 + 409 冲突拉新；
    /// 状态变更统一经作用域 <see cref="IEventBus"/> 发布 <see cref="LoadoutChangedEvent"/>。
    /// </summary>
    public sealed class LoadoutService : ILoadoutService
    {
        private readonly ILoadoutClient _client;
        private readonly IAccountService _domain;
        private readonly Func<WeaponCatalog> _weaponsOf;
        private readonly IEventBus _events;
        private readonly Func<string> _requestIdFactory;

        private LoadoutPreset[] _presets;
        private int _activePresetIndex;
        private long _revision;
        private bool _loaded;
        private bool _saving;

        public LoadoutService(ILoadoutClient client, IAccountService domain, Func<WeaponCatalog> weaponsOf,
            IEventBus events = null, Func<string> requestIdFactory = null)
        {
            _client = client;
            _domain = domain;
            _weaponsOf = weaponsOf ?? throw new ArgumentNullException(nameof(weaponsOf));
            _events = events;
            _requestIdFactory = requestIdFactory ?? (() => Guid.NewGuid().ToString("N"));
            _presets = BuildDefaults();
        }

        public bool IsConfigured => _client != null && _domain != null && _domain.IsOpen;
        public bool IsLoaded => _loaded;
        public long Revision => _revision;
        public int ActivePresetIndex => _activePresetIndex;
        public IReadOnlyList<LoadoutPreset> Presets => _presets;
        public LoadoutPreset ActivePreset => _presets[_activePresetIndex];

        public async UniTask<MetaCall<bool>> RefreshAsync(CancellationToken ct = default)
        {
            if (!IsConfigured)
                return MetaCall<bool>.Fail("NotConfigured");

            MetaCall<LoadoutProfileResponse> call = await _domain.ExecuteAuthorizedAsync(
                (token, cancellation) => _client.GetLoadoutsAsync(token, cancellation), ct);
            if (!call.Ok || call.Value == null)
                return MetaCall<bool>.Fail(call.Failure?.Code ?? "LoadFailed");

            ApplyServerProfile(call.Value);
            _loaded = true;
            NotifyChanged();
            return MetaCall<bool>.OkResult(true);
        }

        public UniTask<MetaCall<bool>> EquipWeaponAsync(int presetIndex, int weaponSlot, int weaponDefId,
            CancellationToken ct = default)
        {
            if (presetIndex < 0 || presetIndex >= LoadoutRules.PresetCount)
                return UniTask.FromResult(MetaCall<bool>.Fail("InvalidPreset"));

            WeaponCatalog weapons = _weaponsOf() ?? WeaponCatalog.Default;
            if (!LoadoutRules.IsValidForSlot(weapons, weaponSlot, weaponDefId))
                return UniTask.FromResult(MetaCall<bool>.Fail("InvalidWeapon"));

            LoadoutPreset current = _presets[presetIndex];
            int nextPrimary = weaponSlot == LoadoutRules.PrimarySlot ? weaponDefId : current.PrimaryWeaponId;
            int nextSecondary = weaponSlot == LoadoutRules.SecondarySlot ? weaponDefId : current.SecondaryWeaponId;
            if (nextPrimary == current.PrimaryWeaponId && nextSecondary == current.SecondaryWeaponId)
                return UniTask.FromResult(MetaCall<bool>.OkResult(true));

            var nextPresets = (LoadoutPreset[])_presets.Clone();
            nextPresets[presetIndex] = new LoadoutPreset(presetIndex, nextPrimary, nextSecondary);
            return CommitChangeAsync(_activePresetIndex, nextPresets, ct);
        }

        public UniTask<MetaCall<bool>> SetActivePresetAsync(int presetIndex, CancellationToken ct = default)
        {
            if (presetIndex < 0 || presetIndex >= LoadoutRules.PresetCount)
                return UniTask.FromResult(MetaCall<bool>.Fail("InvalidPreset"));
            if (presetIndex == _activePresetIndex)
                return UniTask.FromResult(MetaCall<bool>.OkResult(true));

            var nextPresets = (LoadoutPreset[])_presets.Clone();
            return CommitChangeAsync(presetIndex, nextPresets, ct);
        }

        private async UniTask<MetaCall<bool>> CommitChangeAsync(int nextActiveIndex, LoadoutPreset[] nextPresets,
            CancellationToken ct)
        {
            if (!IsConfigured)
                return MetaCall<bool>.Fail("NotConfigured");
            if (_saving)
                return MetaCall<bool>.Fail("Busy");

            // Optimistic update with rollback snapshot
            LoadoutPreset[] prevPresets = _presets;
            int prevActive = _activePresetIndex;
            long expectedRev = _revision;

            _presets = nextPresets;
            _activePresetIndex = nextActiveIndex;
            _saving = true;
            NotifyChanged();

            try
            {
                var request = new SaveLoadoutRequest
                {
                    RequestId = _requestIdFactory(),
                    ExpectedRevision = expectedRev,
                    ActivePresetIndex = nextActiveIndex,
                    Presets = ToWire(nextPresets),
                };

                MetaCall<LoadoutProfileResponse> call = await _domain.ExecuteAuthorizedAsync(
                    (token, cancellation) => _client.SaveLoadoutsAsync(token, request, cancellation), ct);
                if (call.Ok && call.Value != null)
                {
                    ApplyServerProfile(call.Value);
                    _loaded = true;
                    NotifyChanged();
                    return MetaCall<bool>.OkResult(true);
                }

                // Rollback optimistic state
                _presets = prevPresets;
                _activePresetIndex = prevActive;
                NotifyChanged();

                // On 409 revision conflict, fetch latest from server
                if (string.Equals(call.Failure.Code, "LOADOUT_REVISION_CONFLICT", StringComparison.Ordinal))
                    await RefreshAsync(ct);

                return MetaCall<bool>.Fail(call.Failure?.Code ?? "SaveFailed");
            }
            catch
            {
                _presets = prevPresets;
                _activePresetIndex = prevActive;
                NotifyChanged();
                throw;
            }
            finally
            {
                _saving = false;
            }
        }

        private void ApplyServerProfile(LoadoutProfileResponse profile)
        {
            WeaponCatalog weapons = _weaponsOf() ?? WeaponCatalog.Default;
            var next = new LoadoutPreset[LoadoutRules.PresetCount];
            for (int i = 0; i < LoadoutRules.PresetCount; i++)
            {
                int rawP = profile.Presets != null && i < profile.Presets.Count ? profile.Presets[i].PrimaryWeaponId : -1;
                int rawS = profile.Presets != null && i < profile.Presets.Count ? profile.Presets[i].SecondaryWeaponId : -1;
                int p = LoadoutRules.ResolveOrDefault(weapons, LoadoutRules.PrimarySlot, rawP, out bool badP);
                int s = LoadoutRules.ResolveOrDefault(weapons, LoadoutRules.SecondarySlot, rawS, out bool badS);
                if (badP || badS)
                    Log.Warning($"配枪方案 {i} 含非法武器 id（primary={rawP}, secondary={rawS}），已降级回表默认。", GameLogTags.Meta);
                next[i] = new LoadoutPreset(i, p, s);
            }
            _presets = next;
            _activePresetIndex = profile.ActivePresetIndex >= 0 && profile.ActivePresetIndex < LoadoutRules.PresetCount
                ? profile.ActivePresetIndex
                : 0;
            _revision = profile.Revision;
        }

        private LoadoutPreset[] BuildDefaults()
        {
            WeaponCatalog weapons = _weaponsOf() ?? WeaponCatalog.Default;
            int p = LoadoutRules.ResolveOrDefault(weapons, LoadoutRules.PrimarySlot, -1, out _);
            int s = LoadoutRules.ResolveOrDefault(weapons, LoadoutRules.SecondarySlot, -1, out _);
            var arr = new LoadoutPreset[LoadoutRules.PresetCount];
            for (int i = 0; i < arr.Length; i++)
                arr[i] = new LoadoutPreset(i, p, s);
            return arr;
        }

        private static List<LoadoutPresetWire> ToWire(LoadoutPreset[] presets)
        {
            var list = new List<LoadoutPresetWire>(presets.Length);
            for (int i = 0; i < presets.Length; i++)
            {
                list.Add(new LoadoutPresetWire
                {
                    SlotIndex = i,
                    PrimaryWeaponId = presets[i].PrimaryWeaponId,
                    SecondaryWeaponId = presets[i].SecondaryWeaponId,
                });
            }
            return list;
        }

        private void NotifyChanged()
        {
            if (_events != null && !_events.IsDisposed)
                _events.Publish(new LoadoutChangedEvent(_activePresetIndex, _revision));
        }
    }
}
