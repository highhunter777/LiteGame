using LiteGame.App.Contracts.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using LiteFramework.Core.Logging;
namespace LiteFramework.Tests
{
    /// <summary>日志实例（B0）契约：作用域上下文写入记录；静态门面安装实例后转发。</summary>
    [Collection("CoreStatic")]   // 安装/复位静态门面，与 LogTests 串行
    public sealed class LogServiceTests
    {
        [Fact]
        public void 作用域_覆盖会话对局帧与席位()
        {
            var log = new LogService(LogLevel.Info);   // 测试面 = 开发形态（默认发布级别 = Warning）
            using (log.BeginScope(new LogScope("session", BattleLogFields.Create(new BattleLogSnapshot("match", 42, 7)))))
                log.Write(LogLevel.Info, GameLogTags.Battle, "hello");

            LogEntry entry = log.Recent[log.Recent.Count - 1];
            Assert.Equal("session", entry.SessionId);
            Assert.Equal("match", BattleLogFields.Read(entry).MatchId);
            Assert.Equal(42, BattleLogFields.Read(entry).Frame);
            Assert.Equal(7, BattleLogFields.Read(entry).PlayerId);
            Assert.Equal("hello", entry.Message);
        }

        [Fact]
        public void 安装实例_静态门面转发到同一记录()
        {
            var log = new LogService(LogLevel.Info);
            try
            {
                Log.Install(log);
                Log.Warning("via-facade", LogTag.None);
                Assert.Contains("via-facade", log.Recent[log.Recent.Count - 1].Message);
            }
            finally
            {
                Log.ResetForTesting();
            }
        }
        [Fact]
        public void Provider租约_乱序释放不复活已释放提供者()
        {
            var log = new LogService(contextProvider: () => Fields("base"));
            IDisposable first = log.BindContextProvider(() => Fields("first"));
            IDisposable second = log.BindContextProvider(() => Fields("second"));
            first.Dispose();
            log.Write(LogLevel.Info, LogTag.None, "second");
            Assert.Equal("second", log.Recent.Last().Fields[0].Text);
            second.Dispose(); second.Dispose();
            log.Write(LogLevel.Info, LogTag.None, "base");
            Assert.Equal("base", log.Recent.Last().Fields[0].Text);
            Assert.Throws<ArgumentNullException>(() => log.BindContextProvider(null));
        }

        [Fact]
        public void Provider异常_仍记录消息与作用域字段()
        {
            var log = new LogService(contextProvider: () => throw new InvalidOperationException("provider"));
            using (log.BeginScope(new LogScope("scope", Fields("scope"))))
                log.Write(LogLevel.Error, new LogTag("Custom"), "still recorded");
            LogEntry entry = log.Recent.Single();
            Assert.Equal("still recorded", entry.Message);
            Assert.Equal("scope", entry.SessionId);
            Assert.Equal("scope", entry.Fields[0].Text);
            Assert.Equal(1, log.ErrorCount);
        }

        [Fact]
        public async Task 作用域_异步子任务覆盖不泄漏且退出恢复外层()
        {
            var log = new LogService(contextProvider: () => Fields("provider"));
            using (log.BeginScope(new LogScope("outer", Fields("outer"))))
            {
                await Task.Run(async () =>
                {
                    using (log.BeginScope(new LogScope(fields: Fields("child"))))
                    {
                        await Task.Yield();
                        log.Write(LogLevel.Info, LogTag.None, "child");
                    }
                    log.Write(LogLevel.Info, LogTag.None, "child-restored");
                });
                log.Write(LogLevel.Info, LogTag.None, "parent");
            }
            log.Write(LogLevel.Info, LogTag.None, "root");
            LogEntry[] entries = log.Recent.ToArray();
            Assert.Equal(new[] { "child", "outer", "outer", "provider" }, entries.Select(e => e.Fields[0].Text));
            Assert.All(entries.Take(3), e => Assert.Equal("outer", e.SessionId));
            Assert.Equal(log.CurrentSessionId, entries[3].SessionId);
        }

        [Fact]
        public void 字段快照_防御复制与重名校验()
        {
            var input = new[] { new LogField("text", "before"), new LogField("number", long.MinValue) };
            var fields = new LogFields(input);
            input[0] = new LogField("text", "after");
            Assert.True(fields.TryGetValue("text", out LogField text));
            Assert.Equal("before", text.Text);
            Assert.True(fields.TryGetValue("number", out LogField number));
            Assert.True(number.IsNumber);
            Assert.Equal(long.MinValue, number.Number);
            Assert.False(fields.TryGetValue("Text", out _));
            Assert.Throws<ArgumentException>(() => new LogFields(new LogField("x", "1"), new LogField("x", 2)));
            Assert.Throws<ArgumentException>(() => new LogFields(default(LogField)));
            Assert.Throws<ArgumentNullException>(() => new LogFields(null));
        }

        [Fact]
        public async Task 近期快照_后台写滚动后已取枚举仍保持原记录与字段()
        {
            var log = new LogService(contextProvider: () => Fields("before"));
            log.Write(LogLevel.Info, LogTag.None, "first");
            using var snapshot = log.Recent.GetEnumerator();
            using (log.BindContextProvider(() => Fields("after")))
                await Task.Run(() => { for (int i = 0; i < 100; i++) log.Write(LogLevel.Info, LogTag.None, "new"); });
            Assert.True(snapshot.MoveNext());
            Assert.Equal("first", snapshot.Current.Message);
            Assert.Equal("before", snapshot.Current.Fields[0].Text);
            Assert.False(snapshot.MoveNext());
            Assert.Equal(32, log.Recent.Count);
            Assert.All(log.Recent, e => Assert.Equal("after", e.Fields[0].Text));
        }

        private static LogFields Fields(string value) => new LogFields(new LogField("context", value));

    }
}
