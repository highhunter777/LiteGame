using System;
using System.IO;
using LiteFramework.Adapters.Newtonsoft;
using LiteFramework.Core.Clock;
using LiteFramework.Services.Command;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Services.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Serialization;
using LiteFramework.Core.Threading;
using UnityEngine;

namespace LiteFramework.Adapters.Unity
{
    /// <summary>构建形态运行时事实（编辑器或 Development Player = 开发形态）。</summary>
    public static class DevBuildFacts
    {
        public static bool IsDevelopment => Application.isEditor || Debug.isDebugBuild;
    }

    /// <summary>框架基础设施构造选项。</summary>
    public readonly struct FrameworkInfrastructureOptions
    {
        public readonly bool IsDevelopment;
        public readonly LogLevel? MinimumLevel;
        public readonly bool InstallStructuredLog;

        public FrameworkInfrastructureOptions(bool isDevelopment, LogLevel? minimumLevel, bool installStructuredLog)
        {
            IsDevelopment = isDevelopment;
            MinimumLevel = minimumLevel;
            InstallStructuredLog = installStructuredLog;
        }

        public static FrameworkInfrastructureOptions FromDevBuild()
            => new FrameworkInfrastructureOptions(DevBuildFacts.IsDevelopment, null, DevBuildFacts.IsDevelopment);
    }

    /// <summary>双轨时钟 + 墙钟组合。</summary>
    public readonly struct FrameworkClocks
    {
        public readonly WorldClock World;
        public readonly UIClock UI;
        public readonly IWallClock Wall;

        private FrameworkClocks(WorldClock world, UIClock ui, IWallClock wall)
        {
            World = world;
            UI = ui;
            Wall = wall;
        }

        public static FrameworkClocks Create(IWallClock wall = null)
            => new FrameworkClocks(new WorldClock(), new UIClock(), wall ?? new SystemWallClock());
    }

    /// <summary>事件总线工厂。</summary>
    public static class FrameworkEvents
    {
        public static EventBus Create(bool strictMode = false) => new EventBus();
    }

    /// <summary>结构化日志安装器（开发形态落盘至 persistentDataPath/logs）。</summary>
    public static class StructuredLogInstaller
    {
        private static StructuredLogSink _sink;

        public static StructuredLogSink Current => _sink;

        public static StructuredLogSink Install(IWallClock clock = null)
        {
            if (_sink != null) return _sink;
            string directory = Path.Combine(Application.persistentDataPath, "logs");
            var sink = new StructuredLogSink(directory, clock: clock);
            sink.Start();
            _sink = sink;
            Log.SetSink(sink);
            Application.quitting += OnQuitting;
            return sink;
        }

        private static void OnQuitting()
        {
            Application.quitting -= OnQuitting;
            Log.SetSink(null);
            StructuredLogSink sink = _sink;
            _sink = null;
            sink?.Dispose();
        }
    }

    /// <summary>Unity 平台基础设施装配入口：按固定顺序构建文件、JSON、日志、调度器与命令总线。</summary>
    public sealed class FrameworkInfrastructure : IDisposable
    {
        public IFileStore Files { get; }
        public IJsonCodec Json { get; }
        public ILog Logger { get; }
        public IMainThreadDispatcher Dispatcher { get; }
        public CommandBus Commands { get; }
        public IWallClock WallClock { get; }

        private bool _disposed;

        private FrameworkInfrastructure(IFileStore files, IJsonCodec json,
            ILog logger, IMainThreadDispatcher dispatcher, CommandBus commands, IWallClock wallClock)
        {
            Files = files;
            Json = json;
            Logger = logger;
            Dispatcher = dispatcher;
            Commands = commands;
            WallClock = wallClock;
        }

        public static FrameworkInfrastructure Create(FrameworkInfrastructureOptions options)
        {
            var files = new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer());
            var json = new NewtonsoftJsonCodec();

            LogLevel level = options.MinimumLevel ?? (options.IsDevelopment ? LogLevel.Info : LogLevel.Warning);
            var wallClock = new SystemWallClock();
            var logger = new LogService(level);
            Log.Install(logger);
            Log.SetHelper(new UnityLogHelper());
            if (options.InstallStructuredLog) StructuredLogInstaller.Install(wallClock);

            var dispatcher = new MainThreadDispatcher();
            var commands = new CommandBus(gmEnabled: options.IsDevelopment);
            return new FrameworkInfrastructure(files, json, logger, dispatcher, commands, wallClock);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
        }
    }
}
