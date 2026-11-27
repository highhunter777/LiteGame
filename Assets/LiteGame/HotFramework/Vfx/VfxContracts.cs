using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine;
using LiteFramework.Core.Diagnostics;
using System.Collections.Generic;

namespace LiteGame.HotFramework.Vfx
{
    /// <summary>
    /// 特效资源加载口（可注入）。
    /// </summary>
    public delegate UniTask<GameObject> VfxAssetLoader(string location, CancellationToken ct);

    /// <summary>
    /// VFX 服务（《动作与特效设计》§2 /《VFX服务实施指导》§2）：**表现层服务**—— 无玩法状态、不参与判定、不改 Sim；**服务不调用其他服务**（音效由编排方分别调）。
    /// </summary>
    public interface IVfxService : IModuleStats
    {
        /// <summary>播放：名 → 资源（"命名即引用"）。返回无效句柄 = 被降级跳过/超预算拒绝/名为空。
        /// <paramref name="owner"/> 非空 = 登记归属人（<see cref="StopAll(object)"/> 按归属人一次清空）。</summary>
        VfxHandle Play(string name, Transform attach, bool follow, float scale = 1f, object owner = null);

        /// <summary>世界位播放（不跟随）：落点固定在世界坐标 <paramref name="position"/>——
        /// 弹着/爆炸这类"打在哪就留在哪"的一次性特效走本口（<see cref="Play"/> 的非跟随形态不带位）。
        /// 返回无效句柄的语义同 <see cref="Play"/>；<paramref name="owner"/> 语义同 <see cref="Play"/>。</summary>
        VfxHandle PlayAt(string name, Vector3 position, float scale = 1f, object owner = null);

        /// <summary>带朝向的世界位播放（方向性命中特效沿入射反方向喷射）。</summary>
        VfxHandle PlayAt(string name, Vector3 position, Quaternion rotation, float scale = 1f, object owner = null)
            => PlayAt(name, position, scale, owner);

        /// <summary>停止并回收（**幂等**：无效句柄、已回收、从未存在都静默 no-op）。</summary>
        void Stop(VfxHandle handle);

        /// <summary>清掉挂在某宿主上的全部特效（**宿主回收点调用**，如实体视图销毁）。</summary>
        void StopAll(Transform attach);

        /// <summary>清掉某归属人播放的全部特效（**所有者离场点调用**：对局反馈件拆除时一次性收回自己的弹着/火光，
        /// 不必等它们各自自然到期）。空归属人 = no-op——无归属的特效只归时间管。</summary>
        void StopAll(object owner);
    }

    /// <summary>特效名→定义读口（产品目录实现；框架服务只认本接口）。</summary>
    public interface IVfxCatalog
    {
        VfxDef Resolve(string name);
    }

    /// <summary>空目录（未注入产品目录时的合法退化：所有名字解析为无效定义）。</summary>
    internal sealed class EmptyVfxCatalog : IVfxCatalog
    {
        public static readonly EmptyVfxCatalog Instance = new EmptyVfxCatalog();
        public VfxDef Resolve(string name) => default;
    }

    /// <summary>
    /// 特效句柄（《VFX服务实施指导》§1 决策 2）：**单调递增、永不复用**——旧句柄绝不会命中新实例（防 ABA）。
    /// `default(VfxHandle)`（Id=0）= 无效句柄：<see cref="IVfxService.Play"/> 失败/被拒时返回它，<c>Stop</c> 静默 no-op。
    /// </summary>
    public readonly struct VfxHandle
    {
        public readonly int Id;

        public VfxHandle(int id)
        {
            Id = id;
        }

        /// <summary>有效 = Id != 0。</summary>
        public bool IsValid => Id != 0;
    }

    /// <summary>超预算策略（《VFX服务实施指导》§1 决策 7）。</summary>
    public enum VfxOverflowPolicy
    {
        /// <summary>回收最旧的活跃特效（默认——观感优先，不丢新表现）。</summary>
        RecycleOldest,
        /// <summary>拒绝新特效并计数（预算优先）。</summary>
        Reject,
    }

    /// <summary>
    /// 特效预算（《VFX服务实施指导》§1 决策 7/8）：同屏上限 + 低端类别跳过。
    /// 跨特效优先级/抢占/互斥**留位不建**（出现真实需求再加，见 §2.5）。
    /// </summary>
    public sealed class VfxBudget
    {
        public readonly int MaxActive;
        public readonly VfxOverflowPolicy Overflow;

        private readonly HashSet<string> _skipped;

        public VfxBudget(int maxActive, VfxOverflowPolicy overflow = VfxOverflowPolicy.RecycleOldest,
                         IEnumerable<string> skippedCategories = null)
        {
            MaxActive = maxActive < 1 ? 1 : maxActive;
            Overflow = overflow;
            _skipped = skippedCategories != null ? new HashSet<string>(skippedCategories) : new HashSet<string>();
        }

        /// <summary>该类别的特效是否被降级跳过（低端机）。</summary>
        public bool IsCategorySkipped(string category)
            => !string.IsNullOrEmpty(category) && _skipped.Contains(category);

        /// <summary>默认（桌面向）：64 同屏，超限回收最旧。</summary>
        public static VfxBudget Default() => new VfxBudget(64);

        /// <summary>无上限（测试/调试）。</summary>
        public static VfxBudget Unlimited() => new VfxBudget(int.MaxValue, VfxOverflowPolicy.Reject);
    }

    /// <summary>
    /// 一条特效定义（"命名即引用"：**不做 Luban 表**，名字直接映射资源地址，见 <see cref="VfxCatalog"/>）。
    /// </summary>
    public readonly struct VfxDef
    {
        public readonly string Name;
        /// <summary>类别（低端降级白/黑名单用；默认 <see cref="VfxCategories.Default"/>）。</summary>
        public readonly string Category;
        /// <summary>资源地址（YooAsset location）。</summary>
        public readonly string Location;
        /// <summary>&gt;0 时覆盖自动推算的生命周期（秒）。</summary>
        public readonly float LifetimeOverride;

        public VfxDef(string name, string category, string location, float lifetimeOverride = 0f)
        {
            Name = name;
            Category = category;
            Location = location;
            LifetimeOverride = lifetimeOverride;
        }

        public bool IsValid => !string.IsNullOrEmpty(Location);
    }

    /// <summary>特效类别常量（低端降级按类别跳过）。</summary>
    public static class VfxCategories
    {
        public const string Default = "default";
        /// <summary>重特效（大范围/高粒子数）——低端机跳过。</summary>
        public const string Heavy = "heavy";
    }
}
