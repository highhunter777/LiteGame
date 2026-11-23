using System.Collections.Generic;
using LiteFramework;
using LiteGame;
using UnityEngine;

namespace LiteGame.Battle.Combat.Weapons.Presentation
{
    /// <summary>
    /// 武器瞄准激光的支持策略（客户端表现开关——纯 View，不上双端表/不进 digest）。
    /// </summary>
    public static class LaserSightPolicy
    {
        /// <summary>支持瞄准激光的武器定义 Id 集合。
        /// 当前生产 WeaponDefId 恒 0（P1 WeaponSystem 未落地——演示步枪走默认选中槽，0 即"演示步枪"），
        /// 故先入集合；真实 def id 随 tb_weapon 落表后在此替换。</summary>
        private static readonly HashSet<int> SupportedDefIds = new HashSet<int> { 0 };

        /// <summary>该武器是否支持瞄准激光（开发形态由端口开关决定——见类注释）。</summary>
        public static bool Supports(int weaponDefId, global::LiteGame.Battle.Session.Local.Logic.Contracts.IDevSession dev = null)
        {
            if (dev != null && dev.Active) return dev.LaserSight;
            return SupportedDefIds.Contains(weaponDefId);
        }
    }

    /// <summary>
    /// 武器挂载点解析（激光/枪口火光等"装在武器上"的表现件共用——`Weapon_Rifle/Muzzle`： 美术锚点单源）。
    /// </summary>
    internal static class WeaponMounts
    {
        /// <summary>在视图层级里按名深找 Muzzle 挂点（Transform.Find 只认全路径——按名遍历）。</summary>
        public static Transform FindMuzzle(Transform viewRoot)
            => viewRoot == null ? null : FindDescendant(viewRoot, "Muzzle");

        private static Transform FindDescendant(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name) return child;
                Transform found = FindDescendant(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
