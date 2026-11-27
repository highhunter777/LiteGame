using LiteSim.Config;
using System;
using System.Collections.Generic;
using System.IO;
using Luban;
using LiteGame.App.Content.Projections;
using LiteSim;
using LiteSim.Weapon;
using cfg;
using LiteSim.Pipeline;

namespace LiteGame.App.Content.Config
{
    /// <summary>
    /// 配置表的文件直载源（编辑器工具与测试共用——不经 DI/内容服务全链）： 从 TableLayout.DataDir 风格目录读全部表字节 → Luban cfg.Tables。
    /// </summary>
    public static class ConfigTableFileSource
    {
        /// <summary>装载全部表（目录内须齐备 <see cref="ConfigService.TableDataFiles"/> 的 .bytes；缺失显式抛）。</summary>
        public static cfg.Tables Load(string dataDir)
        {
            IReadOnlyDictionary<string, byte[]> cache = LoadBytes(dataDir);
            return new cfg.Tables(name => new ByteBuf(cache[name]));
        }

        /// <summary>按裸表名读取全部表字节（键＝<see cref="TableLayout.TableName"/>，Luban loader 契约）。</summary>
        public static IReadOnlyDictionary<string, byte[]> LoadBytes(string dataDir)
        {
            if (string.IsNullOrEmpty(dataDir)) throw new ArgumentException("表数据目录不能为空", nameof(dataDir));

            var cache = new Dictionary<string, byte[]>(ConfigService.TableDataFiles.Length);
            foreach (string file in ConfigService.TableDataFiles)
            {
                string path = string.Equals(dataDir, TableLayout.DataDir, StringComparison.Ordinal)
                    ? TableLayout.TableDataPath(file)
                    : $"{dataDir}{file}.bytes";
                if (!File.Exists(path))
                    throw new FileNotFoundException($"表字节缺失：{path}（先跑 python scripts/codegen/toolbox.py luban 生成）", path);
                cache[TableLayout.TableName(file)] = File.ReadAllBytes(path);
            }
            return cache;
        }
    }

    /// <summary>
    /// 配置表校验（发布闸门）：与 ConfigService 的装载/探针共用同一套语义规则。
    /// </summary>
    public static class ConfigTableValidator
    {
        public static string Validate(Tables candidate)
        {
            if (candidate == null) return "候选表为 null";
            string valuesError = SimConfigMapper.Validate(candidate.TbCombat,
                candidate.TbMovement, candidate.TbEntity, candidate.TbCombatGeom, candidate.TbHitbox);
            if (valuesError != null) return valuesError;
            if (candidate.TbItem == null || candidate.TbItem.DataList.Count == 0)
                return "tbitem 空表——表源被改坏或生成物过期";
            if (candidate.TbWeapon == null || candidate.TbWeapon.GetOrDefault(WeaponCatalogPort.DefaultRifleId) == null)
                return "tbweapon 缺默认步枪行（id=0）——武器系统懒装备依赖它";
            foreach (cfg.Weapon row in candidate.TbWeapon.DataList)
            {
                if (row.FireMode != WeaponCatalogPort.FireModeAuto && row.FireMode != WeaponCatalogPort.FireModeSemi)
                    return $"tbweapon id={row.Id} 非法 fire_mode：'{row.FireMode}'（合法集 auto/semi——两端同链映射 bool）";
                if (row.Slot < 0 || row.Slot >= SimConstants.WeaponSlotsPerEntity)
                    return $"tbweapon id={row.Id} slot 越界：{row.Slot}（槽数 {SimConstants.WeaponSlotsPerEntity}——切枪装备依赖槽位映射）";
                if (row.Pellets < 1)
                    return $"tbweapon id={row.Id} pellets 非法：{row.Pellets}（≥1——零弹丸＝哑枪，错表必两端分叉）";
                if (row.ScopeMaxZoom != 0 && row.ScopeMaxZoom != 4 && row.ScopeMaxZoom != 8)
                    return $"tbweapon id={row.Id} scope_max_zoom 非法：{row.ScopeMaxZoom}（合法集 0/4/8）";
            }

            // 准心调参表（表现域——不进判定面摘要，行完整性仍是配置错误）：每把武器一行 + 值域 （缺行/错值炸 Preload，不在对局内静默丢手感）。
            if (candidate.TbCrosshair == null || candidate.TbCrosshair.DataList.Count == 0)
                return "tbcrosshair 空表——表源被改坏或生成物过期";
            foreach (cfg.Weapon weapon in candidate.TbWeapon.DataList)
            {
                if (candidate.TbCrosshair.GetOrDefault(weapon.Id) == null)
                    return $"tbcrosshair 缺武器 id={weapon.Id} 行——每把武器一行（准心手感完整性闸）";
            }
            foreach (cfg.Crosshair row in candidate.TbCrosshair.DataList)
            {
                if (row.StaticMaxScale < 1f)
                    return $"tbcrosshair id={row.Id} static_max_scale 非法：{row.StaticMaxScale}（≥1——1=基线倍率）";
                if (row.BurstCap < row.StaticMaxScale)
                    return $"tbcrosshair id={row.Id} burst_cap={row.BurstCap} 低于 static_max_scale={row.StaticMaxScale}（连发上限须不低于静态上限）";
                if (row.BurstGrowth < 0f || row.Kick < 0f)
                    return $"tbcrosshair id={row.Id} 负值非法：burst_growth={row.BurstGrowth} kick={row.Kick}";
            }

            // 战斗策略表（B3）：规则越界/颜色格式/分带次序/轨道参数——错表炸 Preload，不静默带进对局。
            try
            {
                BattleStrategyProfileFactory.Create(candidate.TbBattleStrategy);
            }
            catch (Exception ex)
            {
                return $"tbbattlestrategy: {ex.Message}";
            }
            return null;
        }
    }
}
