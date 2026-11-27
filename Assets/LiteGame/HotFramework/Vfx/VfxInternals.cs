using System.Collections.Generic;
using UnityEngine;

namespace LiteGame.HotFramework.Vfx
{
    /// <summary>
    /// 句柄 → 实例表（《VFX服务实施指导》§2.2 第 3 件）：活跃登记 + 到期扫描。
    /// 加载在途的实例也**先登记**（`Go == null`）——竞态窗口从一开始就被表覆盖。
    /// </summary>
    public sealed class VfxHandleTable
    {
        private readonly Dictionary<int, VfxInstance> _byId = new Dictionary<int, VfxInstance>(64);

        /// <summary>活跃数（含加载在途）。</summary>
        public int ActiveCount => _byId.Count;

        public void Add(VfxInstance inst) => _byId[inst.Id] = inst;

        /// <summary>取走并移除（幂等：不存在返回 false）。</summary>
        public bool TryTake(int id, out VfxInstance inst)
        {
            if (!_byId.TryGetValue(id, out inst)) return false;
            _byId.Remove(id);
            return true;
        }

        /// <summary>最旧的一个活跃实例（句柄单调递增 → Id 最小 = 最旧）；无则 null。</summary>
        public VfxInstance Oldest()
        {
            VfxInstance oldest = null;
            foreach (var kv in _byId)
                if (oldest == null || kv.Value.Id < oldest.Id) oldest = kv.Value;
            return oldest;
        }

        /// <summary>
        /// 收集到期实例的 id（`ExpireAt &lt;= now`）。
        /// </summary>
        public void CollectExpired(float now, List<int> into)
        {
            foreach (var kv in _byId)
            {
                var inst = kv.Value;
                if (inst.ExpireAt <= now) into.Add(inst.Id);
            }
        }

        /// <summary>收集全部活跃 id（Shutdown 用——快照遍历，避免边 Stop 边枚举）。</summary>
        public void CollectAll(List<int> into)
        {
            foreach (var kv in _byId) into.Add(kv.Key);
        }
    }

    /// <summary>
    /// 归属人 → 活跃特效 id 的索引（《VFX服务实施指导》§2.2 簿记件）：对局反馈件拆除时按归属人一次收回 自己播过的弹着/火光，不必等各自自然到期；空集即摘键（不给归属人留强引用），键表 O(键数) 有界。
    /// </summary>
    public sealed class VfxOwnerIndex
    {
        private readonly Dictionary<object, HashSet<int>> _byOwner = new Dictionary<object, HashSet<int>>(8);

        public void Track(object owner, int id)
        {
            if (owner == null) return;
            if (!_byOwner.TryGetValue(owner, out HashSet<int> ids))
            {
                ids = new HashSet<int>();
                _byOwner[owner] = ids;
            }
            ids.Add(id);
        }

        public void Untrack(object owner, int id)
        {
            if (owner == null) return;
            if (!_byOwner.TryGetValue(owner, out HashSet<int> ids)) return;
            ids.Remove(id);
            if (ids.Count == 0) _byOwner.Remove(owner);
        }

        /// <summary>取走该归属人的全部 id（调用方逐个 Stop）。返回 false = 该归属人没有登记。</summary>
        public bool TakeAll(object owner, List<int> into)
        {
            if (owner == null || !_byOwner.TryGetValue(owner, out HashSet<int> ids)) return false;
            into.AddRange(ids);
            _byOwner.Remove(owner);
            return true;
        }

        public void Clear() => _byOwner.Clear();
    }

    /// <summary>
    /// 一个活跃特效实例（《VFX服务实施指导》§2.2 第 1 件）：句柄 + 定义 + 挂点 + 到期时刻。
    /// **到期时刻走世界时钟**——时停即冻结（表现层与判定的时钟分轨，见《动效设计方案》§0）。
    /// </summary>
    public sealed class VfxInstance
    {
        public int Id;
        public VfxDef Def;

        /// <summary>挂点（null = 世界原点容器）。</summary>
        public Transform Attach;

        /// <summary>true = 跟随挂点（SetParent 挂点）；false = 落世界容器（不随实体移动）。</summary>
        public bool Follow;

        /// <summary>显式世界落点（<c>PlayAt</c> 用；<see cref="HasPosition"/> = false 时忽略——
        /// 旧 <c>Play(follow:false)</c> 形态不带位，保持池内原位）。</summary>
        public UnityEngine.Vector3 Position;

        /// <summary>是否带显式世界落点（落位时写一次；非跟随特效的"打哪留哪"）。</summary>
        public bool HasPosition;

        /// <summary>显式世界朝向（方向性弹着特效沿入射反方向落位）。</summary>
        public UnityEngine.Quaternion Rotation;

        /// <summary>是否带显式世界朝向。</summary>
        public bool HasRotation;

        public float Scale;

        /// <summary>实例对象。**null 有两种语义**：加载在途（pending，`ExpireAt` = +∞）与
        /// 已实例化但对象被外部销毁（挂点随视图根拆除——到期回收仍必须发生，见 `VfxHandleTable.CollectExpired`）。</summary>
        public GameObject Go;

        /// <summary>到期时刻（世界时钟秒；pending 时 = +∞）。</summary>
        public float ExpireAt;

        /// <summary>归属人（null = 无归属，只按寿命到期；非空 → <see cref="VfxService.StopAll(object)"/> 可整体收回）。</summary>
        public object Owner;

        /// <summary>宿主已回收：异步加载的续体据此**丢弃而不实例化**（闭合"加载在途 × 宿主回收"竞态）。</summary>
        public bool Cancelled;
    }
}
