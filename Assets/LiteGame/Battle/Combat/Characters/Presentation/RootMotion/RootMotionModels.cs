using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace LiteGame.Battle.Combat.Characters.Presentation.RootMotion
{
    /// <summary>
    /// 根位移样本摘要（烘焙侧确定性校验工具）——规范化文本与 CombatConfigDigest 同纪律： 字段序固定、InvariantCulture、'\n' 分隔、无空白填充。
    /// </summary>
    public static class RootMotionDigest
    {
        public static string Compute(IReadOnlyList<RootMotionEntry> entries, int tickRate)
        {
            return Compute(CanonicalText(entries, tickRate));
        }

        /// <summary>规范化文本：条目按产物序（ActionId 升序），逐条
        /// "actionId/motionVersion/sampleCount/policy 三元组/yPeak/全部增量（XZ 交错，后 yaw）"。</summary>
        public static string CanonicalText(IReadOnlyList<RootMotionEntry> entries, int tickRate)
        {
            var sb = new StringBuilder(1024);
            sb.Append("tickRate").Append('\n').Append(tickRate).Append('\n');
            sb.Append("entryCount").Append('\n').Append(entries.Count).Append('\n');
            for (int e = 0; e < entries.Count; e++)
            {
                RootMotionEntry entry = entries[e];
                sb.Append(entry.ActionId).Append('\n')
                  .Append(entry.MotionVersion).Append('\n')
                  .Append(entry.SampleCount).Append('\n')
                  .Append((byte)entry.DirectionPolicy).Append('\n')
                  .Append((byte)entry.MovementPolicy).Append('\n')
                  .Append((byte)entry.CancelPolicy).Append('\n')
                  .Append(entry.YPeakMm).Append('\n');
                for (int i = 0; i < entry.SampleCount; i++)
                    sb.Append(entry.DeltaLocalXzMm[2 * i]).Append('\n')
                      .Append(entry.DeltaLocalXzMm[2 * i + 1]).Append('\n');
                for (int i = 0; i < entry.SampleCount; i++)
                    sb.Append(entry.DeltaYawCentiDeg[i]).Append('\n');
            }
            return sb.ToString();
        }

        public static string Compute(string canonicalText)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(canonicalText);
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(bytes);
            var sb = new StringBuilder(64);
            for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    /// <summary>
    /// 根位移内容摘要的持有者：容器装配期注册，对局装载 RootMotionCatalog 成功后由视图装配件写入摘要。
    /// </summary>
    public sealed class RootMotionDigestHolder
    {
        private string _digest = string.Empty;

        /// <summary>当前摘要（64 位小写十六进制；未装载 = 空字符串）。</summary>
        public string Digest => Volatile.Read(ref _digest);

        /// <summary>登记已装载产物的摘要（null 归一为空字符串）。</summary>
        public void Set(string digest)
        {
            Volatile.Write(ref _digest, digest ?? string.Empty);
        }
    }

    /// <summary>根位移方向策略（《联机动画与根位移专项设计》§3 DeltaYaw / DirectionPolicy）。
    /// 起始锁定 = 动作全程按发起朝向旋转局部增量（逐帧 yaw 数组恒零）；
    /// 其余值预留（逐帧转体/有限输入修正——接入时两端同步定稿）。</summary>
    public enum RootMotionDirectionPolicy : byte
    {
        StartFacingLocked = 0,
        FrameByFrame = 1,
        InputCorrected = 2,
    }

    /// <summary>动作期间普通输入位移策略（§3 MovementPolicy：禁用/叠加/有限修正——执行层消费）。</summary>
    public enum RootMotionMovementPolicy : byte
    {
        Disable = 0,
        Stack = 1,
        Limited = 2,
    }

    /// <summary>动作取消策略（§3 CancelPolicy：取消帧窗与取消后速度归属由执行层按策略定稿）。</summary>
    public enum RootMotionCancelPolicy : byte
    {
        NotCancellable = 0,
        Windowed = 1,
    }

    /// <summary>
    /// 单个动作的烘焙根位移（§3 位移数据契约：**只读玩法数据**，服务端不加载 AnimationClip/Avatar/Animator——两端经同一份数据产物共享同一组数值）。
    /// </summary>
    public sealed class RootMotionEntry
    {
        public int ActionId;
        public int MotionVersion;

        /// <summary>每 tick 位移增量数（有效索引 i ∈ [0, SampleCount)，i = SimFrame − StartFrame）。</summary>
        public int SampleCount;

        public RootMotionDirectionPolicy DirectionPolicy;
        public RootMotionMovementPolicy MovementPolicy;
        public RootMotionCancelPolicy CancelPolicy;

        /// <summary>烘焙期检测到的 Y 位移峰值（毫米）——校验用（YPolicy=Sim 重力时非零应复查源资产）。</summary>
        public int YPeakMm;

        /// <summary>平面局部增量（毫米）：[2i]=X、[2i+1]=Z；长度恒 = 2×SampleCount。</summary>
        public short[] DeltaLocalXzMm;

        /// <summary>每 tick 偏航（厘度）：长度恒 = SampleCount（恒零）。</summary>
        public short[] DeltaYawCentiDeg;
    }
}
