using LiteGame.App.Contracts.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using LiteFramework.Core.Diagnostics;
using Xunit;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Logging;


namespace LiteFramework.Tests
{
    /// <summary>
    /// 结构化日志出口（T1）：JSONL 字段/转义/关联上下文、满队列丢最旧计数。
    /// 与 LogTests 共享静态面（Collection=CoreStatic），每例前后 ResetForTesting。
    /// </summary>
    [Collection("CoreStatic")]
    public sealed class StructuredLogSinkTests
    {
        [Fact]
        public void Sink_写出JSONL_带关联字段与转义()
        {
            string dir = TempDir();
            var sink = new StructuredLogSink(dir, capacity: 16, maxBytesPerFile: 1 << 20, maxFiles: 4);
            try
            {
                Log.ResetForTesting();
                sink.Start();
                Log.SetSink(sink);
                var context = new BattleLogContext();
                context.SetMatchContext("m1", 3);
                context.SetFrame("m1", 42);
                using var binding = Log.BindContextProvider(context.CaptureFields);
                Log.Info("hello \"x\"\nline", GameLogTags.Battle);
                Assert.True(sink.Flush(TimeSpan.FromSeconds(5)), "flush 超时");

                string file = Directory.GetFiles(dir, "*.jsonl").Single();
                string line;
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    line = reader.ReadToEnd().TrimEnd('\n');
                Assert.Contains("\"lvl\":\"Info\"", line);
                Assert.Contains("\"tag\":\"Battle\"", line);
                Assert.Contains("\"sid\":\"" + Log.CurrentSessionId + "\"", line);
                Assert.Contains("\"mid\":\"m1\"", line);
                Assert.Contains("\"f\":42", line);
                Assert.Contains("\"p\":3", line);
                Assert.Contains("hello \\\"x\\\"\\nline", line);
                Assert.DoesNotContain("\n", line);   // 消息内换行已转义，一行一条
            }
            finally
            {
                Log.SetSink(null);
                sink.Dispose();
                Log.ResetForTesting();
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Sink_队列满_丢最旧并计数()
        {
            string dir = TempDir();
            var sink = new StructuredLogSink(dir, capacity: 4, maxBytesPerFile: 1 << 20, maxFiles: 2);
            try
            {
                Log.ResetForTesting();
                Log.SetSink(sink);
                for (int i = 0; i < 10; i++) Log.Info($"msg-{i}");
                Assert.Equal(6, sink.Dropped);
            }
            finally
            {
                Log.SetSink(null);
                sink.Dispose();
                Log.ResetForTesting();
                Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Sink_单文件达到上限_轮转并只保留上限文件数(bool relativeDirectory)
        {
            string dir = relativeDirectory ? "relative-log-" + Guid.NewGuid().ToString("N") : TempDir();
            Directory.CreateDirectory(dir);
            var sink = new StructuredLogSink(dir, capacity: 4096, maxBytesPerFile: 4096, maxFiles: 2);
            try
            {
                Log.ResetForTesting();
                sink.Start();
                Log.SetSink(sink);
                string payload = new string('x', 100);
                for (int i = 0; i < 200; i++) Log.Info(payload + i);
                Assert.True(sink.Flush(TimeSpan.FromSeconds(5)), "flush 超时");

                string[] files = Directory.GetFiles(dir, "*.jsonl");
                Assert.True(files.Length >= 2, "应至少轮转一次，实际=" + files.Length);
                Assert.True(files.Length <= 2, "只保留 maxFiles 件，实际=" + files.Length);
                Assert.Equal(0, sink.Dropped);
                Assert.Equal(200, sink.Written);
                Assert.Equal(string.Empty, sink.LastError);
                Assert.True(File.Exists(sink.CurrentPath));
            }
            finally
            {
                Log.SetSink(null);
                sink.Dispose();
                Log.ResetForTesting();
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Sink_时间源可注入_文件名与ts取注入时钟()
        {
            string dir = TempDir();
            var fixedTime = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var sink = new StructuredLogSink(dir, capacity: 8, clock: new FixedWallClock(fixedTime));
            try
            {
                Log.ResetForTesting();
                sink.Start();
                Log.SetSink(sink);
                Log.Info("tick");
                Assert.True(sink.Flush(TimeSpan.FromSeconds(5)), "flush 超时");

                string file = Directory.GetFiles(dir, "*.jsonl").Single();
                string line;
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    line = reader.ReadToEnd().TrimEnd('\n');

                Assert.Contains("\"ts\":\"" + fixedTime.ToString("O", CultureInfo.InvariantCulture), line);
                Assert.Contains("20200102-030405", Path.GetFileName(file));
            }
            finally
            {
                Log.SetSink(null);
                sink.Dispose();
                Log.ResetForTesting();
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Sink_通用字段转义与整数类型_不可覆盖保留字段()
        {
            string dir = TempDir();
            using var sink = new StructuredLogSink(dir);
            try
            {
                sink.Start();
                var fields = new LogFields(new LogField("quote\"\n", "value\"\n"),
                    new LogField("integer", long.MinValue), new LogField("msg", "forged"),
                    new LogField("sid", "forged"), new LogField("tag", "forged"),
                    new LogField("lvl", "forged"), new LogField("ts", "forged"));
                sink.Write(new LogEntry(LogLevel.Warning, 0, new LogTag("Custom\"\n"), "actual", "session", fields));
                Assert.True(sink.Flush(TimeSpan.FromSeconds(5)));
                using var stream = new FileStream(sink.CurrentPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var json = System.Text.Json.JsonDocument.Parse(stream);
                var root = json.RootElement;
                Assert.Equal(7, root.EnumerateObject().Count());
                Assert.Equal("actual", root.GetProperty("msg").GetString());
                Assert.Equal("session", root.GetProperty("sid").GetString());
                Assert.Equal("Warning", root.GetProperty("lvl").GetString());
                Assert.Equal("Custom\"\n", root.GetProperty("tag").GetString());
                Assert.Equal("value\"\n", root.GetProperty("quote\"\n").GetString());
                Assert.Equal(long.MinValue, root.GetProperty("integer").GetInt64());
                Assert.NotEqual("forged", root.GetProperty("ts").GetString());
            }
            finally { sink.Dispose(); Directory.Delete(dir, true); }
        }

        private sealed class FixedWallClock : IWallClock
        {
            private readonly DateTime _utc;
            public FixedWallClock(DateTime utc) => _utc = utc;
            public DateTime UtcNow => _utc;
            public long NowMs => new DateTimeOffset(_utc).ToUnixTimeMilliseconds();
        }

        private static string TempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "lf-log-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}
