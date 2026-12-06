using System.Threading;
using System.Threading.Tasks;

namespace Server.Apps.Meta.Loadout
{
    /// <summary>单套配枪方案持久化条目。</summary>
    public readonly struct LoadoutPresetEntry
    {
        public readonly int SlotIndex;
        public readonly int PrimaryWeaponId;
        public readonly int SecondaryWeaponId;

        public LoadoutPresetEntry(int slotIndex, int primaryWeaponId, int secondaryWeaponId)
        {
            SlotIndex = slotIndex;
            PrimaryWeaponId = primaryWeaponId;
            SecondaryWeaponId = secondaryWeaponId;
        }
    }

    /// <summary>账号配枪方案持久化记录（revision CAS 目标）。</summary>
    public sealed class LoadoutRecord
    {
        public string AccountId { get; }
        public long Revision { get; }
        public int ActivePresetIndex { get; }
        public LoadoutPresetEntry[] Presets { get; }

        public LoadoutRecord(string accountId, long revision, int activePresetIndex, LoadoutPresetEntry[] presets)
        {
            AccountId = accountId;
            Revision = revision;
            ActivePresetIndex = activePresetIndex;
            Presets = presets;
        }
    }

    public readonly struct LoadoutSaveOutcome
    {
        public readonly bool Saved;
        public readonly bool Conflict;
        public readonly LoadoutRecord Record;

        private LoadoutSaveOutcome(bool saved, bool conflict, LoadoutRecord record)
        {
            Saved = saved;
            Conflict = conflict;
            Record = record;
        }

        public static LoadoutSaveOutcome Ok(LoadoutRecord record) => new LoadoutSaveOutcome(true, false, record);
        public static LoadoutSaveOutcome RevisionConflict(LoadoutRecord current) => new LoadoutSaveOutcome(false, true, current);
    }

    /// <summary>账号配枪方案存储端口。</summary>
    public interface ILoadoutStore
    {
        ValueTask<LoadoutRecord> GetAsync(string accountId, CancellationToken ct);
        ValueTask<LoadoutSaveOutcome> SaveAsync(string accountId, long expectedRevision, int activePresetIndex,
            LoadoutPresetEntry[] presets, CancellationToken ct);
    }
}
