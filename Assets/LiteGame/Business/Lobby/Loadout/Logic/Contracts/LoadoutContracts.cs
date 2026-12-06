using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteProtocol.MetaWire.Loadout;

namespace LiteGame.Business.Lobby.Loadout.Logic.Contracts
{
    /// <summary>单套配枪方案（固定名「方案1…方案5」；近战固定匕首，投掷物未开放）。</summary>
    public readonly struct LoadoutPreset
    {
        public readonly int SlotIndex;
        public readonly int PrimaryWeaponId;
        public readonly int SecondaryWeaponId;

        public LoadoutPreset(int slotIndex, int primaryWeaponId, int secondaryWeaponId)
        {
            SlotIndex = slotIndex;
            PrimaryWeaponId = primaryWeaponId;
            SecondaryWeaponId = secondaryWeaponId;
        }
    }

    /// <summary>客户端配枪 HTTP 端口（由 LoadoutMetaClient 实现）。</summary>
    public interface ILoadoutClient
    {
        UniTask<MetaCall<LoadoutProfileResponse>> GetLoadoutsAsync(string accessToken, CancellationToken ct = default);
        UniTask<MetaCall<LoadoutProfileResponse>> SaveLoadoutsAsync(string accessToken, SaveLoadoutRequest request,
            CancellationToken ct = default);
    }

    /// <summary>局外配枪方案变更领域事件（经作用域 EventBus 广播，替代裸 C# event）。</summary>
    public sealed class LoadoutChangedEvent
    {
        public LoadoutChangedEvent(int activePresetIndex, long revision)
        {
            ActivePresetIndex = activePresetIndex;
            Revision = revision;
        }

        public int ActivePresetIndex { get; }
        public long Revision { get; }
    }

    /// <summary>
    /// 局外配枪方案服务端口（5 套方案、出战索引、CAS 保存与领域事件通知）；
    /// 大厅页、背包页与单人靶场共用同一实例，通过构造函数注入，零静态可变状态。
    /// 局内选枪变更永不写回本服务。
    /// </summary>
    public interface ILoadoutService
    {
        bool IsConfigured { get; }
        bool IsLoaded { get; }
        long Revision { get; }
        int ActivePresetIndex { get; }
        IReadOnlyList<LoadoutPreset> Presets { get; }
        LoadoutPreset ActivePreset { get; }

        UniTask<MetaCall<bool>> RefreshAsync(CancellationToken ct = default);
        UniTask<MetaCall<bool>> EquipWeaponAsync(int presetIndex, int weaponSlot, int weaponDefId, CancellationToken ct = default);
        UniTask<MetaCall<bool>> SetActivePresetAsync(int presetIndex, CancellationToken ct = default);
    }
}
