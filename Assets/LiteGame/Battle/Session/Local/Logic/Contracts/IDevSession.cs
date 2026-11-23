using LiteSim.Match;
using System;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Weapons;
using LiteSim.World;

namespace LiteGame.Battle.Session.Local.Logic.Contracts
{
    /// <summary>
    /// 开发会话端口（路线图 M0 接缝 6）：产品代码只经本端口读开发/测试面开关与请求， 不直接触碰 TestModeRuntime 静态（该静态只在开发装配里存在，release 整段剥离）。
    /// </summary>
    public interface IDevSession
    {
        /// <summary>是否处于本地测试模式。</summary>
        bool Active { get; }

        /// <summary>置位/清除本地测试模式（流程层：进入=置位、离场=清除；发布实现 = no-op）。</summary>
        void SetActive(bool active);

        /// <summary>本程序集是否为开发装配（开发 = true / 发布空实现 = false）。
        /// 供"整件开发能力是否存在"的判据（如每局测试规则持有件只在开发形态产出）。</summary>
        bool IsDevelopmentBuild { get; }

        /// <summary>启动配置：直入训练场开关（场景 DevStartupConfig 的只读镜像；发布恒 false）。</summary>
        bool DirectToTrainingEnabled { get; }

        /// <summary>进房前把开发启动配置快照进运行时（发布实现 = 空操作）。</summary>
        void ApplyEnterDefaults();

        bool LaserSight { get; }
        bool DamageNumbers { get; }
        bool AutoHeadshot { get; }

        // 内服规则与宿主钩子的播种初值。
        bool NoDeath { get; }
        bool InfiniteAmmo { get; }
        bool BotFrozen { get; }
        bool BotInfiniteHp { get; }

        /// <summary>爆头带跨局待用覆写（&lt; 0 = 不覆写）。</summary>
        float HeadHitLineOverride { get; }

        /// <summary>爆头半径跨局待用覆写（&lt; 0 = 不覆写）。</summary>
        float HeadshotRadiusOverride { get; }

        /// <summary>武器伤害跨局待用覆写（&lt; 0 = 不覆写）。</summary>
        int WeaponDamageOverride { get; }

        /// <summary>武器射速跨局待用覆写（&lt;= 0 = 不覆写）。</summary>
        int WeaponRpmOverride { get; }

        /// <summary>身位/爆头调试绘制开关。</summary>
        bool DrawHeadshotDebug { get; }

        /// <summary>当前对局规则持有件（dev 投影的读面：HUD/面板/GM/绘制；null = 无对局或常规房）。
        /// 由对局会话在进房时绑定、离场解绑——模拟侧不再有"当前局"静态。</summary>
        MatchTestRules MatchRules { get; }

        /// <summary>内服规则播种的宿主标记。</summary>
        ILocalTestHooks LocalTest { get; }

        /// <summary>绑定本局规则（对局会话唯一调用方）。</summary>
        void AttachMatchRules(MatchTestRules rules);

        /// <summary>解绑本局规则（只解绑自己绑定的同一实例）。</summary>
        void DetachMatchRules(MatchTestRules rules);

        void RequestEnter();
        void RequestExit();

        bool TakeEnterRequest(out global::LiteGame.App.Contracts.BattleLifecycle.LocalBattleRequest request);
        bool TakeExitRequest();
    }

    public delegate ILocalBattleSimulation LocalBattleSimulationFactory(SimWorldState initialState,
        SimMapData map, in CombatValues values, WeaponTable weapons, LocalBattleRequest request, long localEntityId);

    public interface ILocalBattleSimulation : IDisposable
    {
        /// <summary>The stable prediction state provided when the simulation was created.</summary>
        SimWorldState State { get; }

        /// <summary>Whether the client has received the authoritative end of the match.</summary>
        bool HasEnded { get; }

        void Tick(float deltaSeconds, in SimInputFrame intent, Action<SimWorldState> onFrame);
    }
}
