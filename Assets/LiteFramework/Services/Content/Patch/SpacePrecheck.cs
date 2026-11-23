using System;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;

namespace LiteFramework.Services.Content.Patch
{
    /// <summary>
    /// 磁盘余量端口（空间预检：计入候选、临时/解压峰值、保留版本及余量）。
    /// </summary>
    public interface IDiskSpaceProbe
    {
        /// <summary>候选落盘位置的可用字节数；不可知返回 -1
        /// （<see cref="SpacePrecheck.Evaluate"/> 据此按"不足"拒绝——不可预检不能被当作"空间充足"）。</summary>
        long GetAvailableBytes();
    }

    /// <summary>
    /// 空间预检请求。调用方给出各分项，本类型只做**可测的算术与判定**。
    /// </summary>
    public sealed class SpaceCheckRequest
    {
        /// <summary>候选文件总字节（= 清单 <see cref="ReleaseFileEntry.Length"/> 之和）。</summary>
        public long CandidateBytes;

        /// <summary>解压峰值（未压缩包为 0）。</summary>
        public long DecompressPeakBytes;

        /// <summary>保留版本的既有占用（不得为其腾挪而破坏可用/恢复版本）。</summary>
        public long RetainedVersionBytes;

        /// <summary>安全余量（平台策略给值；不虚构固定值）。</summary>
        public long SafetyMarginBytes;
    }

    /// <summary>空间预检结果（稳定结果码 + 占比明细，便于定位"是谁撑爆了"。）</summary>
    public readonly struct SpaceCheckResult
    {
        public readonly bool Passed;
        public readonly long RequiredBytes;
        public readonly long AvailableBytes;
        public readonly string Detail;

        private SpaceCheckResult(bool passed, long required, long available, string detail)
        {
            Passed = passed;
            RequiredBytes = required;
            AvailableBytes = available;
            Detail = detail;
        }

        internal static SpaceCheckResult Pass(long required, long available)
            => new SpaceCheckResult(true, required, available, null);

        internal static SpaceCheckResult Fail(long required, long available, string detail)
            => new SpaceCheckResult(false, required, available, detail);

        public override string ToString()
            => Passed ? $"预检通过（需 {RequiredBytes} / 可用 {AvailableBytes}）"
                      : $"预检不足（需 {RequiredBytes} / 可用 {AvailableBytes}）: {Detail}";
    }

    /// <summary>
    /// 磁盘余量探测（**桌面平台的诚实实现**；移动端回退不可知）。
    /// </summary>
    public sealed class DriveInfoSpaceProbe : IDiskSpaceProbe
    {
        private readonly string _relDir;
        private readonly IFileStore _files;

        /// <param name="relDir">目标目录（<b>IFileStore 相对路径</b>，如 <c>.</c> 表示 RootPath 所在卷）。</param>
        public DriveInfoSpaceProbe(string relDir, IFileStore files = null)
        {
            if (string.IsNullOrEmpty(relDir)) throw new ArgumentNullException(nameof(relDir));
            _relDir = relDir;
            _files = files ?? throw new System.ArgumentNullException(nameof(files), "IFileStore 未注入");
        }

        public long GetAvailableBytes()
        {
            long available = _files.GetAvailableBytes(_relDir);
            if (available < 0)
            {
                // 静默 -1 会让"桌面拿不到余量"成为不可见事故（SpacePrecheck 按不足拒绝所有候选，
                // 热更链在 Player 上整体不可用）——留一次可诊断痕迹（每次预检至多一条，非热路径）。
                Log.Warning($"磁盘余量不可知（path='{_relDir}'）——空间预检将按不足处理", LogTag.Content);
            }
            return available;
        }
    }

    /// <summary>
    /// 写探针（**通用实现**；<see cref="DriveInfoSpaceProbe"/> 探不到时的回退）。
    /// </summary>
    public sealed class WriteProbeDiskSpaceProbe : IDiskSpaceProbe
    {
        private readonly string _relDir;
        private readonly long _probeCapBytes;
        private readonly DriveInfoSpaceProbe _desktop;
        private readonly IFileStore _files;

        /// <param name="relDir">目标目录（IFileStore 相对路径）。</param>
        /// <param name="probeCapBytes">写探针上限（默认 512MB；避免在低存储设备上制造压力）。</param>
        public WriteProbeDiskSpaceProbe(string relDir, long probeCapBytes = 512L * 1024 * 1024,
            IFileStore files = null)
        {
            if (string.IsNullOrEmpty(relDir)) throw new ArgumentNullException(nameof(relDir));
            _relDir = relDir;
            _probeCapBytes = probeCapBytes < 1024 * 1024 ? 1024 * 1024 : probeCapBytes;
            _files = files ?? throw new System.ArgumentNullException(nameof(files), "IFileStore 未注入");
            _desktop = new DriveInfoSpaceProbe(relDir, _files);
        }

        public long GetAvailableBytes()
        {
            // ① 精确路径（桌面）。
            long desktop = _desktop.GetAvailableBytes();
            if (desktop >= 0) return desktop;

            // ② 通用写探针（下界）。
            return _files.WriteProbe(_relDir, capBytes: _probeCapBytes);
        }
    }

    /// <summary>
    /// 空间预检。**溢出安全**：各分项均为 long，累加用 checked 语义的显式判定，
    /// 溢出即判"不足"而不是回绕成小数——回绕会让"空间不够"变成"空间充足"，是安全缺陷。
    /// </summary>
    public static class SpacePrecheck
    {
        /// <summary>按请求计算所需空间并判定。</summary>
        public static SpaceCheckResult Evaluate(SpaceCheckRequest request, long availableBytes)
        {
            if (request == null) return SpaceCheckResult.Fail(0, availableBytes, "请求为空");

            long parts;
            try
            {
                parts = checked(request.CandidateBytes + request.DecompressPeakBytes
                                + request.RetainedVersionBytes + request.SafetyMarginBytes);
            }
            catch (OverflowException)
            {
                return SpaceCheckResult.Fail(long.MaxValue, availableBytes, "分项累加溢出——按不足处理");
            }

            if (parts < 0)
                return SpaceCheckResult.Fail(parts, availableBytes, "分项含负值——按不足处理");

            if (availableBytes < 0)
                return SpaceCheckResult.Fail(parts, availableBytes, "可用空间不可知（需平台提供预检）");

            if (availableBytes < parts)
                return SpaceCheckResult.Fail(parts, availableBytes,
                    $"缺口 {parts - availableBytes} 字节（候选 {request.CandidateBytes} + 解压峰值 {request.DecompressPeakBytes}" +
                    $" + 保留版本 {request.RetainedVersionBytes} + 余量 {request.SafetyMarginBytes}）");

            return SpaceCheckResult.Pass(parts, availableBytes);
        }
    }
}
