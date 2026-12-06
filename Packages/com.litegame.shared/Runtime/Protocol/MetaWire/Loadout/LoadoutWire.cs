using System.Collections.Generic;

namespace LiteProtocol.MetaWire.Loadout
{
    /// <summary>单套配枪方案线缆形态（主/副武器 id；近战固定匕首、投掷物未开放不落盘）。</summary>
    public sealed class LoadoutPresetWire
    {
        public int SlotIndex { get; set; }
        public int PrimaryWeaponId { get; set; }
        public int SecondaryWeaponId { get; set; }
    }

    /// <summary>GET/PUT /v1/loadouts 响应。</summary>
    public sealed class LoadoutProfileResponse
    {
        public long Revision { get; set; }
        public int ActivePresetIndex { get; set; }
        public List<LoadoutPresetWire> Presets { get; set; }
    }

    /// <summary>PUT /v1/loadouts 请求（携带 expectedRevision 做 CAS 并发控制）。</summary>
    public sealed class SaveLoadoutRequest
    {
        public string RequestId { get; set; }
        public long ExpectedRevision { get; set; }
        public int ActivePresetIndex { get; set; }
        public List<LoadoutPresetWire> Presets { get; set; }
    }
}
