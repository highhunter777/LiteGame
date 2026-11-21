#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using System.Collections.Generic;

namespace LiteGame.Battle.Dev.Session
{
    /// <summary>
    /// 本地测试模式开关的**统一描述表**（开发/编辑器/开发包专用）。
    /// </summary>
    public static class TestModeOptions
    {
        /// <summary>开关标识（类型安全——面板/快照不写字符串）。</summary>
        public enum Id
        {
            NoDeath,
            InfiniteAmmo,
            LaserSight,
            DamageNumbers,
            AutoHeadshot,
            DrawHeadshotDebug,
            BotFrozen,
            BotInfiniteHp,
        }

        /// <summary>生效方式分组。</summary>
        public enum Group
        {
            /// <summary>进房时应用。</summary>
            Startup,
            /// <summary>局内可调。</summary>
            Live,
        }

        /// <summary>选项描述与客户端可用性。</summary>
        public readonly struct Info
        {
            public readonly Id Id;
            public readonly string Label;
            public readonly Group Group;
            public readonly bool Default;
            public readonly bool IsClientOption;

            public Info(Id id, string label, Group group, bool @default, bool isClientOption)
            {
                Id = id;
                Label = label;
                Group = group;
                Default = @default;
                IsClientOption = isClientOption;
            }
        }

        /// <summary>完整选项表，含内服退役后由存量测试覆盖的选项。</summary>
        public static readonly Info[] All =
        {
            new Info(Id.NoDeath, "全房免死", Group.Startup, true, isClientOption: false),
            new Info(Id.InfiniteAmmo, "无限子弹", Group.Live, false, isClientOption: false),
            new Info(Id.LaserSight, "瞄准激光（本地测试模式内显示；非本地测试模式按武器支持位）", Group.Live, true, isClientOption: true),
            new Info(Id.DamageNumbers, "伤害数字（本地测试模式内飘字；非本地测试模式恒显）", Group.Live, true, isClientOption: true),
            new Info(Id.AutoHeadshot, "自动爆头（替换输入源：锁最近敌人头部带 + 持续开火，端到端验爆头链）", Group.Live, false, isClientOption: true),
            new Info(Id.DrawHeadshotDebug, "爆头区域可视化（服务端判定圆柱 + 爆头带）", Group.Live, false, isClientOption: true),
            new Info(Id.BotFrozen, "bot 冻结", Group.Startup, false, isClientOption: false),
            new Info(Id.BotInfiniteHp, "bot 无限生命", Group.Live, false, isClientOption: false),
        };

        public static IReadOnlyList<Info> Client { get; } =
            Array.AsReadOnly(Array.FindAll(All, option => option.IsClientOption));

        public static bool IsClientOption(Id id)
        {
            foreach (Info option in Client)
                if (option.Id == id) return true;
            return false;
        }

        /// <summary>读当前值（运行时快照）。</summary>
        public static bool Get(Id id)
        {
            switch (id)
            {
                case Id.NoDeath: return TestModeRuntime.Current.NoDeath;
                case Id.InfiniteAmmo: return TestModeRuntime.Current.InfiniteAmmo;
                case Id.LaserSight: return TestModeRuntime.Current.LaserSight;
                case Id.DamageNumbers: return TestModeRuntime.Current.DamageNumbers;
                case Id.AutoHeadshot: return TestModeRuntime.Current.AutoHeadshot;
                case Id.DrawHeadshotDebug: return TestModeRuntime.Current.DrawHeadshotDebug;
                case Id.BotFrozen: return TestModeRuntime.Current.BotFrozen;
                case Id.BotInfiniteHp: return TestModeRuntime.Current.BotInfiniteHp;
                default: return false;
            }
        }

        /// <summary>写运行时选项。显式提供 <paramref name="match"/> 的调用保留内服规则写入契约。</summary>
        public static void Set(Id id, bool value, global::LiteSim.Match.MatchTestRules match = null)
        {
            switch (id)
            {
                case Id.NoDeath: TestModeRuntime.Current.NoDeath = value; break;
                case Id.InfiniteAmmo: TestModeRuntime.Current.InfiniteAmmo = value; break;
                case Id.LaserSight: TestModeRuntime.Current.LaserSight = value; break;
                case Id.DamageNumbers: TestModeRuntime.Current.DamageNumbers = value; break;
                case Id.AutoHeadshot: TestModeRuntime.Current.AutoHeadshot = value; break;
                case Id.DrawHeadshotDebug: TestModeRuntime.Current.DrawHeadshotDebug = value; break;
                case Id.BotFrozen: TestModeRuntime.Current.BotFrozen = value; break;
                case Id.BotInfiniteHp: TestModeRuntime.Current.BotInfiniteHp = value; break;
            }

            if (id == Id.InfiniteAmmo && TestModeRuntime.Current.Active && match != null)
                match.InfiniteAmmo = value;

            if (id == Id.BotInfiniteHp)
            {
                TestModeRuntime.Current.LocalTest.BotInfiniteHp = TestModeRuntime.Current.Active && value;
            }
        }

        /// <summary>套本表默认口径（<see cref="TestModeRuntime.Current.ApplyDefaults"/> 的数据源）。</summary>
        public static void ApplyDefaults()
        {
            for (int i = 0; i < All.Length; i++) Set(All[i].Id, All[i].Default);
        }
    }
}
#endif