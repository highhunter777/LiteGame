using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LiteSim;
using LiteSim.Map;
using Server.Features.Room.Kernel;
using Server.Features.Room.Kernel.Diagnostics;
using Server.Features.Logging;

namespace Server.Features.Diagnostics
{
    /// <summary>GM 下载读面的文件摘要（诊断目录直下）。</summary>
    public sealed class DiagFileSummary
    {
        public string Name { get; set; }
        public long Bytes { get; set; }
        public DateTime LastWriteUtc { get; set; }
    }

    /// <summary>
    /// 房间所有者交接独立记录，单一后台线程生成现场包并落盘。
    /// </summary>
    public sealed class RoomDiagnosticsService : IDisposable
    {
        /// <summary>同房间两次即时 flush 的最小间隔（突发多报只落一份现场，终态记录兜底）。</summary>
        private static readonly TimeSpan FlushCooldown = TimeSpan.FromSeconds(10);

        private sealed class MismatchState
        {
            public int Frame = -1;
            public long Reports;
            public DateTime LastAtUtc;
            public DateTime LastFlushUtc;
        }

        /// <summary>只持独立记录、身份数据和诊断摘要，不持有房间运行态。</summary>
        private sealed class FlushWorkItem
        {
            public RoomRunRecord Record;
            public RoomRunConfigDto Config;
            public uint FixedConfigDigest;
            public uint GameplayDigestBase;
            public int MapId;
            public string MapDigest;
            public RoomRunMapDto Map;
            public DateTime StartedAtUtc;
            public DateTime EndedAtUtc;
            public string EndReason;
            public string LogTail;
            public RoomRunMismatchDto Mismatch;
            public TaskCompletionSource<string> Completion;
        }

        private readonly RoomRunStore _store;
        private readonly string _buildHash;
        private readonly object _gate = new object();
        private readonly Dictionary<string, MismatchState> _mismatches =
            new Dictionary<string, MismatchState>(StringComparer.Ordinal);
        private readonly Queue<FlushWorkItem> _flushQueue = new Queue<FlushWorkItem>();
        private readonly Thread _flushThread;
        private volatile bool _disposed;

        public RoomDiagnosticsOptions Options { get; }

        public RoomDiagnosticsService(RoomDiagnosticsOptions options, string buildHash)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
            if (options.Enabled && string.IsNullOrWhiteSpace(buildHash))
                throw new ArgumentException("启用诊断时 buildHash 必填", nameof(buildHash));
            _buildHash = buildHash ?? string.Empty;
            _store = options.Enabled
                ? new RoomRunStore(options.Directory, options.MaxFiles, options.MaxTotalBytes)
                : null;
            if (options.Enabled)
            {
                _flushThread = new Thread(FlushLoop)
                {
                    IsBackground = true,
                    Name = "RoomServer.DiagFlush",
                };
                _flushThread.Start();
            }
        }

        public void NoteMismatch(string roomId, int frame)
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                if (!Options.Enabled || string.IsNullOrEmpty(roomId)) return;
                if (!_mismatches.TryGetValue(roomId, out MismatchState state))
                {
                    state = new MismatchState();
                    _mismatches[roomId] = state;
                }
                state.Reports++;
                if (frame > state.Frame) state.Frame = frame;
                state.LastAtUtc = DateTime.UtcNow;
            }
        }

        /// <summary>
        /// 是否应请求该房间的即时快照（冷却判定——同房间突发多报只落一份）。
        /// 返回 true 时已占用本次冷却窗口，调用方应立即在房间上置位快照请求。
        /// </summary>
        public bool ShouldRequestFlush(string roomId)
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                if (!Options.Enabled || string.IsNullOrEmpty(roomId)) return false;
                if (!_mismatches.TryGetValue(roomId, out MismatchState state)) return false;
                DateTime now = DateTime.UtcNow;
                if (now - state.LastFlushUtc < FlushCooldown) return false;
                state.LastFlushUtc = now;
                return true;
            }
        }

        /// <summary>
        /// mismatch 快照入队（房间线程回调里调用——只做入队，信封组装与写盘归后台线程）。
        /// 身份面（配置/地图/摘要）在此刻从只读字段捕获；房间线程上零 IO。
        /// </summary>
        public void EnqueueMismatchFlush(RoomRunRecord record, RoomRuntime runtime, RoomConfig config,
            uint gameplayDigestBase, DateTime startedAtUtc)
            => Enqueue(record, runtime, config, gameplayDigestBase, startedAtUtc,
                "mismatch-flush", terminal: false);

        /// <summary>
        /// 房间所有者封存后调用一次；同一房间的即时快照必须先于终态交接。
        /// 调用不等待写盘；交接后不得改动 record 的数据。
        /// </summary>
        public void EnqueueTerminal(RoomRunRecord record, RoomRuntime runtime, RoomConfig config,
            uint gameplayDigestBase, DateTime startedAtUtc, string endReason)
            => Enqueue(record, runtime, config, gameplayDigestBase, startedAtUtc,
                endReason, terminal: true);

        /// <summary>旧调用者同步等待文件路径；迁移到 EnqueueTerminal 后移除。</summary>
        public string TryWrite(string roomId, RoomRuntime runtime, RoomConfig config,
            uint gameplayDigestBase, DateTime startedAtUtc, string endReason)
        {
            ThrowIfDisposed();
            if (!Options.Enabled || runtime == null || config == null) return null;
            ThrowIfWriterThread();

            RoomRunRecord record = runtime.TakeRunRecord();
            if (record == null)
            {
                HostLog.Warn("Diag", $"房间 {roomId} 未启用录制，跳过现场包");
                return null;
            }

            var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Enqueue(record, runtime, config, gameplayDigestBase, startedAtUtc,
                endReason, terminal: true, completion: completion);
            return completion.Task.GetAwaiter().GetResult();
        }

        private void Enqueue(RoomRunRecord record, RoomRuntime runtime, RoomConfig config,
            uint gameplayDigestBase, DateTime startedAtUtc, string endReason, bool terminal,
            TaskCompletionSource<string> completion = null)
        {
            ThrowIfDisposed();
            if (!Options.Enabled) return;
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (runtime == null) throw new ArgumentNullException(nameof(runtime));
            if (config == null) throw new ArgumentNullException(nameof(config));

            var item = new FlushWorkItem
            {
                Record = record,
                Config = RoomRunConfigDto.From(config),
                FixedConfigDigest = runtime.FixedConfig.Digest,
                GameplayDigestBase = gameplayDigestBase,
                MapId = runtime.MapId,
                MapDigest = SimMapDigest.Compute(runtime.Map),
                Map = RoomRunMapDto.From(runtime.Map),
                StartedAtUtc = startedAtUtc,
                EndedAtUtc = DateTime.UtcNow,
                EndReason = endReason,
                LogTail = HostLog.RecentTail(Options.LogTailLines),
                Completion = completion,
            };
            lock (_gate)
            {
                ThrowIfDisposed();
                string roomId = record.RoomId;
                if (_mismatches.TryGetValue(roomId, out MismatchState state))
                {
                    item.Mismatch = new RoomRunMismatchDto
                    {
                        Frame = state.Frame,
                        Reports = state.Reports,
                        AtUtc = state.LastAtUtc,
                    };
                }
                _flushQueue.Enqueue(item);
                if (terminal) _mismatches.Remove(roomId);
                Monitor.Pulse(_gate);
            }
        }

        /// <summary>诊断目录内可下载的记录文件（GM 读面；不存在 = 空表）。</summary>
        public IReadOnlyList<string> ListFiles()
        {
            ThrowIfDisposed();
            return _store?.List() ?? Array.Empty<string>();
        }

        /// <summary>GM 下载读面：文件清单（名/大小/修改时刻；仅诊断目录直下）。</summary>
        public IReadOnlyList<DiagFileSummary> ListFileSummaries()
        {
            IReadOnlyList<string> files = ListFiles();
            if (files.Count == 0) return Array.Empty<DiagFileSummary>();
            var summaries = new List<DiagFileSummary>(files.Count);
            for (int i = 0; i < files.Count; i++)
            {
                try
                {
                    var info = new FileInfo(files[i]);
                    summaries.Add(new DiagFileSummary
                    {
                        Name = info.Name,
                        Bytes = info.Length,
                        LastWriteUtc = info.LastWriteTimeUtc,
                    });
                }
                catch
                {
                    // 单文件消失（保留淘汰竞态）不阻断清单
                }
            }
            return summaries;
        }

        /// <summary>
        /// GM 下载读面：文件名 → 绝对路径（仅诊断目录直下、无分隔符/穿越；不存在或非法 = null）。
        /// 名字即能力边界——不接受任何相对路径形态。
        /// </summary>
        public string ResolveFile(string fileName)
        {
            ThrowIfDisposed();
            if (_store == null || string.IsNullOrEmpty(fileName)) return null;
            if (fileName.IndexOf('/') >= 0 || fileName.IndexOf('\\') >= 0
                || fileName.Contains("..") || !string.Equals(fileName, System.IO.Path.GetFileName(fileName), StringComparison.Ordinal))
                return null;
            try
            {
                string path = System.IO.Path.Combine(_store.DirectoryPath, fileName);
                return File.Exists(path) ? path : null;
            }
            catch
            {
                return null;
            }
        }

        public void Dispose()
        {
            ThrowIfWriterThread();
            lock (_gate)
            {
                _disposed = true;
                Monitor.Pulse(_gate);
            }
            // Join 不持锁；重复 Dispose 也等待已接受的记录处理完毕。
            _flushThread?.Join();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RoomDiagnosticsService));
        }

        private void ThrowIfWriterThread()
        {
            if (Thread.CurrentThread == _flushThread)
                throw new InvalidOperationException("不能在诊断写线程等待写入完成");
        }

        private void FlushLoop()
        {
            while (true)
            {
                FlushWorkItem item;
                lock (_gate)
                {
                    while (_flushQueue.Count == 0 && !_disposed) Monitor.Wait(_gate);
                    if (_flushQueue.Count == 0) return;
                    item = _flushQueue.Dequeue();
                }
                string path = null;
                try
                {
                    path = WriteFlush(item);
                }
                catch (Exception ex)
                {
                    HostLog.Warn("Diag", $"现场包生成异常 room={item.Record.RoomId} reason={item.EndReason}: {ex.Message}");
                }
                finally
                {
                    item.Completion?.SetResult(path);
                }
            }
        }

        private string WriteFlush(FlushWorkItem item)
        {
            RoomRunEnvelope envelope = RoomRunEnvelope.Create(
                item.Record,
                _buildHash,
                item.FixedConfigDigest,
                item.GameplayDigestBase,
                item.MapId,
                item.MapDigest,
                item.Config,
                item.StartedAtUtc,
                item.EndedAtUtc,
                item.EndReason,
                item.LogTail,
                item.Mismatch,
                item.Map);

            string path = _store.Save(envelope);
            if (path == null)
            {
                HostLog.Warn("Diag", $"现场包写入失败 room={item.Record.RoomId} reason={item.EndReason}: {_store.LastError}");
                return null;
            }
            HostLog.Info("Diag", $"现场包已落盘 room={item.Record.RoomId} reason={item.EndReason} steps={item.Record.StepCount} file={path}");
            return path;
        }
    }
}
