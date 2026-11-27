using System.Globalization;
using System.Text;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Editor.Baking.Map;
using LiteGame.Editor.Baking.Targets;
using LiteGame.Editor.Toolchain.Contracts;
using UnityEditor;
using UnityEngine;

namespace LiteGame.Editor.Baking.Weapon
{
    /// <summary>
    /// 逻辑枪口偏移烘焙工具（烘焙工具箱「枪口偏移」页，或 run_script 调用，由 prefab 锚点烘焙逻辑枪口偏移）。
    /// </summary>
    public static class MuzzleOffsetBaker
    {
        public static string All()
        {
            return All(null);
        }

        public static string All(ToolWriteScope writeScope)
        {
            var sb = new StringBuilder();
            using (var scope = PrefabEditScope.Open())
            {
                if (scope == null) return "ABORT prefab 载入失败：" + BakeTargets.PrefabPath;
                Transform rootT = scope.Contents.transform;
                Transform muzzle = BakeTargets.FindDeep(rootT, "Muzzle");
                GameObject tempWeapon = null;
                if (muzzle == null)
                {
                    Transform socket = BakeTargets.FindDeep(rootT, WeaponMounts.WeaponSocketName);
                    Transform pivot = WeaponMounts.FindWeaponPivot(rootT);
                    var weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponAssetBuilder.M4PrefabPath);
                    if (pivot != null && weaponPrefab != null)
                    {
                        tempWeapon = Object.Instantiate(weaponPrefab, pivot, false);
                        tempWeapon.transform.localPosition = WeaponMounts.ShoulderedLocalPosition(pivot, tempWeapon.transform);
                        muzzle = BakeTargets.FindDeep(tempWeapon.transform, "Muzzle");
                    }
                    else if (socket != null && weaponPrefab != null)
                    {
                        tempWeapon = Object.Instantiate(weaponPrefab, socket, false);
                        muzzle = BakeTargets.FindDeep(tempWeapon.transform, "Muzzle");
                    }
                }
                if (muzzle == null) return "ABORT prefab 中未找到 Muzzle 锚点（需内嵌枪或 Socket_Weapon + Weapon_M4.prefab）";

                AnimationClip clip = BakeTargets.LoadReferenceClip();
                if (clip == null) return "ABORT 控制器载入失败或缺片段 '" + BakeTargets.ReferenceClip + "'（" + BakeTargets.ControllerPath + "）";

                clip.SampleAnimation(scope.Contents, 0f);      // t=0 净姿态（避开呼吸/后坐段）
                Physics.SyncTransforms();
                Vector3 off = rootT.InverseTransformPoint(muzzle.position);
                if (tempWeapon != null) Object.DestroyImmediate(tempWeapon);

                var inv = CultureInfo.InvariantCulture;
                var sets = new[]
                {
                    new[] { "muzzle_fwd", off.z.ToString("R", inv) },
                    new[] { "muzzle_right", off.x.ToString("R", inv) },
                    new[] { "muzzle_height", off.y.ToString("R", inv) },
                };
                bool dryRun = writeScope != null && writeScope.DryRun;
                if (!CombatGeomTableWriter.TryWrite(sets, !dryRun, writeScope, out string tableReport, out string error))
                    return "ABORT 写 #combatgeom 表失败：" + error;

                sb.AppendLine($"已烘焙：F={off.z:R} R={off.x:R} H={off.y:R}");
                sb.AppendLine($"来源：{BakeTargets.PrefabPath} 的 Muzzle @ {BakeTargets.ReferenceClip} t=0");
                sb.Append(tableReport);
            }
            return sb.ToString();
        }
    }
}
