namespace LiteSim.Action
{
    /// <summary>
    /// 主动作摘要的动作 Id 取值域（《联机同步残差收敛专项设计》§3.2：主动作摘要即**公共动作面**）。
    /// </summary>
    public static class ActionIds
    {
        /// <summary>无动作（<see cref="ActionState.ActionId"/> 缺省值）。</summary>
        public const int None = 0;

        /// <summary>换弹（<see cref="WeaponSystem"/> 在换弹开始/结束时写入）。</summary>
        public const int Reload = 1;

        /// <summary>切枪（<see cref="WeaponSystem"/> 在切枪锁定窗开始/结束时写入）。</summary>
        public const int SwitchWeapon = 2;

        /// <summary>近战轻挥一段（ComboA）。</summary>
        public const int MeleeLightA = 3;

        /// <summary>近战轻挥二段（ComboB）。</summary>
        public const int MeleeLightB = 4;

        /// <summary>近战重击突刺（右键 Dash）。</summary>
        public const int MeleeHeavy = 5;

        public static bool IsMeleeAttack(int actionId)
            => actionId == MeleeLightA || actionId == MeleeLightB || actionId == MeleeHeavy; // lint-allow R3（整型判等）
    }
}
