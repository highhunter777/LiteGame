using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using System;
using System.IO;
using LiteFramework.Core.Diagnostics;
using Xunit;
using Server.Features.Room.Hosting;
namespace LiteNet.Tests
{
    /// <summary>
    /// 工具链 v2 第一刀：客户端 mismatch 现场包（纯逻辑，不依赖 Unity 运行时）。
    /// 锁的是“写出可用现场、同局限频、失败不反噬对局”。
    /// </summary>
    public sealed class ClientBundleTests
    {
        private static BattleDiagnosticsBundleRequest Request() => new BattleDiagnosticsBundleRequest
        {
            Reason = "checksum-mismatch",
            MatchId = "room:match",
            RoomId = "room",
            Frame = 42,
            LocalEntityId = 7,
            ReconcileCount = 3,
            BuildHash = "build-A",
            ConfigDigest = 0x1234u,
            Platform = "Windows",
            AppVersion = "test",
            RecentLogs = new[] { "log-a", "log-b" },
            PlayerLogTail = "player-tail",
            ExtraJson = "{\"note\":\"x\"}",
        };

        [Fact]
        public void 写出_mismatch现场包_含manifest与日志()
        {
            string dir = Path.Combine(Path.GetTempPath(), "client-diag-" + Guid.NewGuid().ToString("N"));
            try
            {
                var writer = new BattleDiagnosticsBundleWriter(dir, maxBundlesPerMatch: 3,
                    minInterval: TimeSpan.Zero, maxBytes: 1024 * 1024);

                string path = writer.Write(Request());

                Assert.NotNull(path);
                Assert.True(File.Exists(Path.Combine(path, "manifest.json")));
                Assert.Contains("log-a", File.ReadAllText(Path.Combine(path, "log-recent.txt")));
                Assert.Contains("player-tail", File.ReadAllText(Path.Combine(path, "player-log-tail.txt")));
                Assert.Contains("checksum-mismatch", File.ReadAllText(Path.Combine(path, "manifest.json")));
                using var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(path, "manifest.json")));
                using var mismatch = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(path, "mismatch.json")));
                Assert.Equal(42, mismatch.RootElement.GetProperty("frame").GetInt32());
                Assert.Equal("room:match", mismatch.RootElement.GetProperty("matchId").GetString());
                Assert.Equal("checksum-mismatch", manifest.RootElement.GetProperty("reason").GetString());
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData("../escape.txt")]
        [InlineData("folder/file.txt")]
        [InlineData("folder\\file.txt")]
        [InlineData("a:b.txt")]
        [InlineData("trailing.")]
        [InlineData("trailing ")]
        [InlineData("")]
        [InlineData(null)]
        public void 通用材料_不安全文件名在触盘前拒绝(string name)
        {
            string dir = Path.Combine(Path.GetTempPath(), "generic-diag-" + Guid.NewGuid().ToString("N"));
            var writer = new DiagnosticsBundleWriter(dir);
            Assert.Throws<ArgumentException>(() => writer.Write("label", DateTime.UtcNow,
                new[] { new DiagnosticsTextFile(name, "payload") }));
            Assert.False(Directory.Exists(dir));
        }

        [Fact]
        public void 通用材料_重复名字忽略大小写拒绝且不输出产品文件()
        {
            string dir = Path.Combine(Path.GetTempPath(), "generic-diag-" + Guid.NewGuid().ToString("N"));
            try
            {
                var writer = new DiagnosticsBundleWriter(dir);
                Assert.Throws<ArgumentException>(() => writer.Write("label", DateTime.UtcNow,
                    new[] { new DiagnosticsTextFile("A.txt", "a"), new DiagnosticsTextFile("a.txt", "b") }));
                Assert.False(Directory.Exists(dir));
                string path = writer.Write("label", new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                    new[] { new DiagnosticsTextFile("own.txt", "caller-owned") });
                Assert.Equal(new[] { "own.txt" }, Array.ConvertAll(Directory.GetFiles(path), Path.GetFileName));
                Assert.Equal("caller-owned", File.ReadAllText(Path.Combine(path, "own.txt")));
                Assert.Contains("20200102-030405", Path.GetFileName(path));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Fact]
        public void 同局时间窗_阻止再次写出且不阻塞其他局()
        {
            string dir = Path.Combine(Path.GetTempPath(), "client-diag-" + Guid.NewGuid().ToString("N"));
            try
            {
                var writer = new BattleDiagnosticsBundleWriter(dir, minInterval: TimeSpan.FromHours(1));
                var request = Request();
                Assert.True(writer.CanAccept(request.MatchId));
                Assert.NotNull(writer.Write(request));
                Assert.False(writer.CanAccept(request.MatchId));
                Assert.Null(writer.Write(request));
                var other = Request();
                other.MatchId = "other-match";
                Assert.True(writer.CanAccept(other.MatchId));
                Assert.NotNull(writer.Write(other));
                Assert.Equal(2, Directory.GetDirectories(dir).Length);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Fact]
        public void 同局限频与保留上限_生效()
        {
            string dir = Path.Combine(Path.GetTempPath(), "client-diag-" + Guid.NewGuid().ToString("N"));
            try
            {
                var writer = new BattleDiagnosticsBundleWriter(dir, maxBundlesPerMatch: 2,
                    minInterval: TimeSpan.Zero, maxBytes: 1024 * 1024);

                Assert.NotNull(writer.Write(Request()));
                Assert.NotNull(writer.Write(Request()));
                Assert.Null(writer.Write(Request()));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
