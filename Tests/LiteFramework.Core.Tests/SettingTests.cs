using System;
using System.IO;
using System.Text.Json;
using Xunit;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Settings;
namespace LiteFramework.Tests
{
    [Collection("CoreStatic")]   // 解析失败路径读 Log（全局静态）
    public sealed class SettingTests
    {
        private static readonly FileSystem TestFiles = new FileSystem(new TempPathProvider(), new SystemTextJsonSerializer());
        private readonly SettingService _svc = new SettingService(TestFiles);   // 纯内存（不 Load/Save，不触 IO）

        [Fact]
        public void Setting_Set越界_被clamp钳制()
        {
            var volume = new Setting<float>(_svc, "k_vol", 0.8f, v => Math.Clamp(v, 0f, 1f));
            volume.Set(2f);
            Assert.Equal(1f, volume.Get());
            volume.Set(-3f);
            Assert.Equal(0f, volume.Get());
        }

        [Fact]
        public void Setting_存储值越界_Get侧同样被clamp()
        {
            _svc.SetString("k_qual", "99");                            // 模拟外部改档/旧档脏值
            var quality = new Setting<int>(_svc, "k_qual", 2, v => Math.Clamp(v, 0, 3));
            Assert.Equal(3, quality.Get());
        }

        [Fact]
        public void Setting_坏值_按默认值并Warning可见()
        {
            _svc.SetString("k_bad", "abc");
            var s = new Setting<int>(_svc, "k_bad", 5);
            Assert.Equal(5, s.Get());

            var last = Log.Recent[Log.Recent.Count - 1];
            Assert.Equal(LogLevel.Warning, last.Level);
            Assert.Contains("k_bad", last.Message);
        }

        private sealed class TempPathProvider : IPathProvider
        {
            public string RootPath => Path.Combine(Path.GetTempPath(), "liteframework-setting-tests");
        }

        private sealed class SystemTextJsonSerializer : IJsonSerializer
        {
            public string Serialize<T>(T value) => JsonSerializer.Serialize(value);
            public T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json);
        }
    }
}
