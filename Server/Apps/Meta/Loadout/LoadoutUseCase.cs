using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LiteProtocol.MetaWire.Loadout;
using LiteSim.Weapon;

namespace Server.Apps.Meta.Loadout
{
    public enum LoadoutSaveStatus
    {
        Ok = 0,
        Invalid = 1,
        RevisionConflict = 2,
    }

    public readonly struct LoadoutSaveResult
    {
        public readonly LoadoutSaveStatus Status;
        public readonly LoadoutProfileResponse Profile;
        public readonly string ErrorField;

        private LoadoutSaveResult(LoadoutSaveStatus status, LoadoutProfileResponse profile, string errorField)
        {
            Status = status;
            Profile = profile;
            ErrorField = errorField;
        }

        public static LoadoutSaveResult Ok(LoadoutProfileResponse profile)
            => new LoadoutSaveResult(LoadoutSaveStatus.Ok, profile, null);

        public static LoadoutSaveResult Invalid(string field)
            => new LoadoutSaveResult(LoadoutSaveStatus.Invalid, null, field);

        public static LoadoutSaveResult Conflict(LoadoutProfileResponse latest)
            => new LoadoutSaveResult(LoadoutSaveStatus.RevisionConflict, latest, null);
    }

    /// <summary>
    /// 账号 5 套配枪方案用例：读取（缺省初始化为表默认）、校验（复用共享 <see cref="LoadoutRules"/>）与 CAS 持久化，
    /// 以及向签票链路提供当前出战方案主/副武器 id。
    /// </summary>
    public sealed class LoadoutUseCase
    {
        private readonly ILoadoutStore _store;
        private readonly WeaponCatalog _weapons;

        public LoadoutUseCase(ILoadoutStore store, WeaponCatalog weapons)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
        }

        public async ValueTask<LoadoutProfileResponse> GetAsync(string accountId, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(accountId)) throw new ArgumentException("accountId required", nameof(accountId));
            LoadoutRecord record = await _store.GetAsync(accountId, ct);
            return record != null ? NormalizeToResponse(record) : BuildDefaultResponse();
        }

        public async ValueTask<(int primaryWeaponId, int secondaryWeaponId)> GetActiveWeaponsAsync(string accountId, CancellationToken ct)
        {
            LoadoutProfileResponse profile = await GetAsync(accountId, ct);
            int idx = profile.ActivePresetIndex;
            if (idx < 0 || idx >= profile.Presets.Count) idx = 0;
            LoadoutPresetWire active = profile.Presets[idx];
            return (active.PrimaryWeaponId, active.SecondaryWeaponId);
        }

        public async ValueTask<LoadoutSaveResult> SaveAsync(string accountId, SaveLoadoutRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(accountId) || request == null)
                return LoadoutSaveResult.Invalid("payload");
            if (request.ExpectedRevision < 0)
                return LoadoutSaveResult.Invalid("expectedRevision");
            if (request.ActivePresetIndex < 0 || request.ActivePresetIndex >= LoadoutRules.PresetCount)
                return LoadoutSaveResult.Invalid("activePresetIndex");
            if (request.Presets == null || request.Presets.Count != LoadoutRules.PresetCount)
                return LoadoutSaveResult.Invalid("presets");

            var entries = new LoadoutPresetEntry[LoadoutRules.PresetCount];
            for (int i = 0; i < LoadoutRules.PresetCount; i++)
            {
                LoadoutPresetWire p = request.Presets[i];
                if (p == null) return LoadoutSaveResult.Invalid("presets");
                if (!LoadoutRules.IsValidForSlot(_weapons, LoadoutRules.PrimarySlot, p.PrimaryWeaponId))
                    return LoadoutSaveResult.Invalid("primaryWeaponId");
                if (!LoadoutRules.IsValidForSlot(_weapons, LoadoutRules.SecondarySlot, p.SecondaryWeaponId))
                    return LoadoutSaveResult.Invalid("secondaryWeaponId");
                entries[i] = new LoadoutPresetEntry(i, p.PrimaryWeaponId, p.SecondaryWeaponId);
            }

            LoadoutSaveOutcome outcome = await _store.SaveAsync(
                accountId, request.ExpectedRevision, request.ActivePresetIndex, entries, ct);
            if (outcome.Saved)
                return LoadoutSaveResult.Ok(NormalizeToResponse(outcome.Record));

            LoadoutProfileResponse latest = outcome.Record != null
                ? NormalizeToResponse(outcome.Record)
                : BuildDefaultResponse();
            return LoadoutSaveResult.Conflict(latest);
        }

        private LoadoutProfileResponse BuildDefaultResponse()
        {
            int defaultPrimary = LoadoutRules.ResolveOrDefault(_weapons, LoadoutRules.PrimarySlot, -1, out _);
            int defaultSecondary = LoadoutRules.ResolveOrDefault(_weapons, LoadoutRules.SecondarySlot, -1, out _);
            var presets = new List<LoadoutPresetWire>(LoadoutRules.PresetCount);
            for (int i = 0; i < LoadoutRules.PresetCount; i++)
            {
                presets.Add(new LoadoutPresetWire
                {
                    SlotIndex = i,
                    PrimaryWeaponId = defaultPrimary,
                    SecondaryWeaponId = defaultSecondary,
                });
            }
            return new LoadoutProfileResponse
            {
                Revision = 0,
                ActivePresetIndex = 0,
                Presets = presets,
            };
        }

        private LoadoutProfileResponse NormalizeToResponse(LoadoutRecord record)
        {
            var presets = new List<LoadoutPresetWire>(LoadoutRules.PresetCount);
            for (int i = 0; i < LoadoutRules.PresetCount; i++)
            {
                int rawPrimary = record.Presets != null && i < record.Presets.Length ? record.Presets[i].PrimaryWeaponId : -1;
                int rawSecondary = record.Presets != null && i < record.Presets.Length ? record.Presets[i].SecondaryWeaponId : -1;
                presets.Add(new LoadoutPresetWire
                {
                    SlotIndex = i,
                    PrimaryWeaponId = LoadoutRules.ResolveOrDefault(_weapons, LoadoutRules.PrimarySlot, rawPrimary, out _),
                    SecondaryWeaponId = LoadoutRules.ResolveOrDefault(_weapons, LoadoutRules.SecondarySlot, rawSecondary, out _),
                });
            }
            int active = record.ActivePresetIndex >= 0 && record.ActivePresetIndex < LoadoutRules.PresetCount
                ? record.ActivePresetIndex
                : 0;
            return new LoadoutProfileResponse
            {
                Revision = record.Revision,
                ActivePresetIndex = active,
                Presets = presets,
            };
        }
    }
}
