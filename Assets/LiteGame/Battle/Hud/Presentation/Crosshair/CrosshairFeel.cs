using System;
using System.Collections.Generic;
using LiteFramework;
using LiteSim.Config;

namespace LiteGame.Battle.Hud.Presentation.Crosshair
{
    /// <summary>
    /// 准心手感参数（tbcrosshair 表行的运行时投影——纯 View 表现域：不进判定面摘要、不进 BuildHash 闭包，单端热更不换联机身份）：静态满张倍率 + 连发临时张开（每发增量/总上限）+ 每发后坐冲量。
    /// </summary>
    public readonly struct CrosshairFeel
    {
        /// <summary>静态满张开倍率：有效散布角达满张角（<see cref="BattleCrosshairDriver.SpreadFullDegrees"/>）
        /// 时的准心缩放（基线 1 = 不张开；角度→倍率线性钳制）。</summary>
        public readonly float StaticMaxScale;

        /// <summary>连发每发张开增量（倍率/发）——本地 Fire 帧事件逐发累加，停火按回正速率指数衰减。</summary>
        public readonly float BurstGrowth;

        /// <summary>连发张开总上限倍率（静态 + 连发增量之和的钳制——连发只张开不收紧）。</summary>
        public readonly float BurstCap;

        /// <summary>每发后坐冲量（画布像素——准心上跳后按回弹速率指数回正）。</summary>
        public readonly float Kick;

        public CrosshairFeel(float staticMaxScale, float burstGrowth, float burstCap, float kick)
        {
            StaticMaxScale = staticMaxScale;
            BurstGrowth = burstGrowth;
            BurstCap = burstCap;
            Kick = kick;
        }

        /// <summary>防御回落（表缺行/无表装配）：与 tbcrosshair id=0 行同值——表守卫用例卡漂移。</summary>
        public static CrosshairFeel Default { get; } = new CrosshairFeel(1.6f, 0.05f, 2f, 4f);
    }

    /// <summary>
    /// 准心手感的**实时调参面**（GripTuning 同族——GM 面板「准心调参」滑杆实时覆写，不落盘、 不进任何判定/快照面）：覆写优先于表值/机制常量，复位（&lt）。
    /// </summary>
    public static class CrosshairTuning
    {
        /// <summary>静态满张倍率覆写（&lt; 0 = 不覆写，用表值；发布形态无写入者）。</summary>
        public static float StaticMaxDevOverride = -1f;

        /// <summary>连发每发张开增量覆写（&lt; 0 = 不覆写）。</summary>
        public static float BurstGrowthDevOverride = -1f;

        /// <summary>连发张开总上限覆写（&lt; 0 = 不覆写）。</summary>
        public static float BurstCapDevOverride = -1f;

        /// <summary>每发后坐冲量覆写（&lt; 0 = 不覆写）。</summary>
        public static float KickDevOverride = -1f;

        /// <summary>连发张开回正速率覆写（&lt; 0 = 不覆写，用机制常量）。</summary>
        public static float BurstRecoverDevOverride = -1f;

        /// <summary>后坐回弹速率覆写（&lt; 0 = 不覆写）。</summary>
        public static float KickRecoverDevOverride = -1f;

        /// <summary>解析静态满张倍率（覆写优先，否则表值）。</summary>
        public static float StaticMaxOf(float tableValue)
            => StaticMaxDevOverride >= 0f ? StaticMaxDevOverride : tableValue;

        /// <summary>解析连发每发增量（覆写优先，否则表值）。</summary>
        public static float BurstGrowthOf(float tableValue)
            => BurstGrowthDevOverride >= 0f ? BurstGrowthDevOverride : tableValue;

        /// <summary>解析连发总上限（覆写优先，否则表值）。</summary>
        public static float BurstCapOf(float tableValue)
            => BurstCapDevOverride >= 0f ? BurstCapDevOverride : tableValue;

        /// <summary>解析后坐冲量（覆写优先，否则表值）。</summary>
        public static float GetShotKick(float tableValue)
            => KickDevOverride >= 0f ? KickDevOverride : tableValue;

        /// <summary>解析连发回正速率（覆写优先，否则机制常量）。</summary>
        public static float BurstRecoverOf(float constValue)
            => BurstRecoverDevOverride >= 0f ? BurstRecoverDevOverride : constValue;

        /// <summary>解析后坐回弹速率（覆写优先，否则机制常量）。</summary>
        public static float GetKickRecoveryRate(float constValue)
            => KickRecoverDevOverride >= 0f ? KickRecoverDevOverride : constValue;
    }
}
