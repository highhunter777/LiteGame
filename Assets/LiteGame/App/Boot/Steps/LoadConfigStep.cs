using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Boot;
using LiteGame.App.Config;
using LiteGame.Battle.World.Map.Logic;
using UnityEngine;

namespace LiteGame.App.Boot.Steps
{
    /// <summary>步骤 3：从统一 YooAsset 内容包装载 Luban 配置表并建立地图目录。</summary>
    internal sealed class LoadConfigStep : IBootStep
    {
        private readonly BootContext _ctx;

        public LoadConfigStep(BootContext ctx) => _ctx = ctx;

        public string Name => "Config";
        public float Weight => 0.15f;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _ctx.Config = new ConfigService(LoadConfigBytesAsync);
            await _ctx.Config.LoadAsync(ct);
            ct.ThrowIfCancellationRequested();
            _ctx.Map = new MapProvider(() => _ctx.Config.Tables?.TbMap);
        }

        private async UniTask<byte[]> LoadConfigBytesAsync(string location, CancellationToken ct)
        {
            using var lease = await _ctx.Content.AcquireAsync<TextAsset>(location, ct: ct);
            return lease.Asset.bytes;
        }
    }
}
