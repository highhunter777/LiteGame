using System;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine;
using LiteGame.Battle.Camera;
using LiteGame.Battle.Camera.Adapters.Cinemachine;
using LiteGame.Modules.Config;
using LiteGame.Battle.Input;
using LiteGame.App.Content.Config;
using LiteGame.App.Development;
using LiteGame.Battle.Config;
using LiteGame.Battle.Session;
using LiteGame.Battle.Session.Room;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Adapters.YooAsset.Scene;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Health;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteFramework.Services.Scene;


namespace LiteGame.App
{
    /// <summary>
    /// **应用组合根**：适配器的**唯一创建点**——new 只出现在本文件（相机/输入/配置服务的工厂委托，注入给线性组合根）。
    /// 跨域装订（帧序/判定参数/开发装饰）归 <c>CompositionRoot</c>（WireAsync/BuildAsync）与 <c>ClientHost</c>。
    /// </summary>
    internal sealed class AppComposition
    {

        /// <summary>判定参数覆写实例（判定几何 13 列的调参面）：装配期创建一次，调参面板与编辑器导出器
        /// 共用同一实例（构造注入；开发装配与编辑器调参共用同实例）。
        /// **这里只登记不判定**——"本局是否合并"由进房单点每局求值一次（<c>SimParamsActivation</c>：
        /// 装配期测试模式尚未开启，在这里求门恒假）。</summary>
        private readonly SimParamsOverrides _simParamsOverrides = new SimParamsOverrides();

        // ---- 适配器工厂（new 唯一出现处；ClientEntry 注入线性组合根）----。

        /// <summary>配置服务（表投影）：字节通道经内容租约（代次/引用统一，提取即释放源资产）。
        /// 装载期不接覆写合并口（传 null）：覆写合并已下移到进房时点，
        /// 客户端发布面与本地服房间数值必须由同一求值结果派生（见 <see cref="LiteGame.Battle.Config.SimParamsActivation"/>）。</summary>
        internal Func<IContentService, IFileStore, ActivationTransactionStore, IConfigService> ConfigServiceFactory()
            => (content, files, activation) => new ConfigService(
                (location, token) => LoadBytesViaContentLease(content, location, token),
                candidateConfig: new CandidateConfigSource(files, () => activation.ActiveGeneration));

        /// <summary>意图设备源（New Input System 适配器）：本局规则经读口注入（进房时才有值）。</summary>
        internal Func<IDevSession, IIntentSource> IntentSourceFactory()
            => dev => new NewInputIntentSource(matchRules: () => dev.MatchRules);

        /// <summary>相机服务（Cinemachine 适配器）：vcam 是场景对象，服务按需解析。</summary>
        internal Func<ICameraService> CameraServiceFactory()
            => () => new CinemachineCameraService();

        /// <summary>内容服务（YooAsset 适配器）：创建点只在本文件，线性组合根只认 IContentService。</summary>
        internal Func<IFileStore, IContentService> ContentServiceFactory()
            => files => new YooAssetContentService(files);

        /// <summary>场景服务（YooAsset 场景句柄适配器）：只经 ISceneService 被流程消费；包句柄由内容服务持有
        /// （组合根是唯一把端口还原为具体实现的地方）。</summary>
        internal Func<IContentService, ISceneService> SceneServiceFactory()
            => content => new SceneService(content as YooAssetContentService
                ?? throw new ArgumentException("SceneService 需要 YooAsset 内容服务", nameof(content)));

        /// <summary>热更程序集健康探针（code/ 段）：只经 IHealthProbe 注入内容编排。</summary>
        internal Func<string, IFileStore, IHealthProbe> CodeHealthProbeFactory()
            => (candidateRoot, files) => new CodeAssembliesHealthProbe(candidateRoot, ReleaseLayout.CodeAssemblies, files);

        /// <summary>候选配置语义探针（H4-2）：全量 config/ → cfg.Tables → ConfigTableValidator；
        /// 只经 IHealthProbe 注入内容编排，Luban 细节不穿透到 Composition。</summary>
        internal Func<string, IFileStore, IHealthProbe> ConfigHealthProbeFactory()
            => (candidateRoot, files) => new ConfigCandidateHealthProbe(files, candidateRoot);

        /// <summary>房间会话装订口工厂（流程段端口 <c>IRoomSessionBridge</c>）：适配器类型只出现在这里，
        /// 与页面端口 <c>IRoomView</c> 共用同一实例（同源同帧）。</summary>
        internal Func<IRoomSessionBridge> RoomBridgeFactory() => () => new RoomBridge();

        /// <summary>判定参数覆写面提供者（调参面板/编辑器导出器共用同一实例；
        /// 组合根只在构造传输时转交——装配期门恒假、求值点是进房单点）。</summary>
        internal Func<SimParamsOverrides> SimParams() => () => _simParamsOverrides;

        /// <summary>经内容租约读表字节（TextAsset 提取 bytes 后即释放——复制数据不留源引用）。</summary>
        private static async UniTask<byte[]> LoadBytesViaContentLease(IContentService content,
            string location, System.Threading.CancellationToken ct)
        {
            var lease = await content.AcquireAsync<TextAsset>(location, ct: ct);
            try { return lease.Asset.bytes; }
            finally { lease.Dispose(); }
        }
    }
}
