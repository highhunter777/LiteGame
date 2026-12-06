using System;
using System.Collections.Generic;

namespace LiteSim.Config
{
    /// <summary>
    /// 表数据目录布局单源（客户端与服务端**源链接共编**——RoomServer.csproj/测试工程 Compile Include 本文件）： 领域分类目录（《资源收集目录专项设计》§5.1）下的表清单。
    /// </summary>
    public static class TableLayout
    {
        /// <summary>表数据收集根目录（YooAsset location 前缀；跨平台恒为 Assets 路径）。</summary>
        public const string DataDir = "Assets/GameData/Config/";

        /// <summary>表数据文件清单（**领域相对路径**：领域子目录/表名，不带扩展名）——
        /// 领域即 <see cref="DataDir"/> 下的一级子目录，YooAsset PackDirectory 下每域自成一包（改一域只重发该域）。</summary>
        public static readonly string[] Files =
        {
            "Item/tbitem",             // 道具表（类型 + 刷新/拾取/携带/使用 + 各类型效果数值）
            "Movement/tbmovement",     // 移动数值（单行表；装载后产出 MovementConfig 实例并发布读口）
            "Entity/tbentity",         // 实体定义（默认角色出生 HP；装载后投影到固定对局配置）
            "UI/tbltext",              // LText 文案表（key→zh/en；BindLocale 数据源——表现层，进 BuildHash 表现层排除）。
            "UI/tbcrosshair",          // 准心调参表（按武器一行：静态满张/连发张开/后坐——纯 View 表现域，
                                       // 不进判定面摘要；消费＝App 装配层投影 CrosshairFeelCatalog）。
            "UI/tbweaponcategory",     // 武器展示分类表（槽位×archetype→文案键与排序——背包页与局内 B 面板共用单源）。
            "Strategy/tbbattlestrategy", // B3 战斗策略键值表（规则四值/排行/伤害数字参数；缺行回落 C# 默认）
            "Combat/tbcombat",         // 战斗数值（单行表；装载后产出 CombatConfig 实例并发布读口——两端同源）
            "Combat/tbcombatgeom",     // 判定几何（单行表；13 列——身位/命中/枪口/规则，进 CombatConfig.Geometry）
            "Combat/tbhitbox",         // 人形多胶囊受击盒（7 胶囊——头/胸/腹/双臂/双腿，进 CombatConfig.Geometry.Hitbox）
            "Combat/tbweapon",         // 武器表（多行；装载后回填 WeaponCatalogPort——Sim 武器系统消费）
            "Map/tbmap",               // 地图表（烘焙产物：障碍/出生/边界；判定面域——两端同源）
        };

        /// <summary>
        /// 判定面域（**玩法数据身份**——`CombatConfigDigest` 覆盖的表域单源）： 域内全部表进运行期摘要（见 JudgmentFiles），新增表**落域即入面**——不依赖第二份人工清单。
        /// </summary>
        public static readonly string[] JudgmentDomains = { "Combat", "Movement", "Entity", "Item", "Map" };

        /// <summary>
        /// 判定面表清单（Files 声明序派生——**顺序即摘要规范的一部分**，两端同一份）。
        /// </summary>
        public static readonly string[] JudgmentFiles = DeriveJudgmentFiles();

        private static string[] DeriveJudgmentFiles()
        {
            var files = new List<string>();
            // 以 Files 的声明序遍历（不是以 JudgmentDomains 的序）——摘要顺序随表清单走，新增表只改 Files。
            foreach (string file in Files)
            {
                string domain = file.Substring(0, file.IndexOf('/'));
                for (int d = 0; d < JudgmentDomains.Length; d++)
                    if (string.Equals(domain, JudgmentDomains[d], StringComparison.Ordinal))
                    {
                        files.Add(file);
                        break;
                    }
            }
            if (files.Count == 0)
                throw new InvalidOperationException(
                    "判定面表清单为空——JudgmentDomains 与 Files 的领域名对不上（玩法数据身份摘要会退化为空集）");
            return files.ToArray();
        }

        /// <summary>
        /// 判定面表字节 → 玩法数据身份**基摘要**（两端共用：算法/覆盖面单源 = CombatConfigDigest）。
        /// </summary>
        public static uint ComputeGameplayDigestBase(IReadOnlyDictionary<string, byte[]> bytesByTableName)
        {
            if (bytesByTableName == null) throw new ArgumentNullException(nameof(bytesByTableName));
            string[] files = JudgmentFiles;
            var tables = new LiteSim.Combat.Config.CombatConfigDigest.Entry[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                string name = TableName(files[i]);
                if (!bytesByTableName.TryGetValue(name, out byte[] bytes) || bytes == null)
                    throw new InvalidOperationException(
                        $"判定面表缺字节：{files[i]}——装载缓存的键/清单口径漂移（键应为 TableName 派生的裸表名）");
                tables[i] = new LiteSim.Combat.Config.CombatConfigDigest.Entry(files[i], bytes);
            }
            return LiteSim.Combat.Config.CombatConfigDigest.ComputeBase(tables);
        }

        /// <summary>表数据文件完整 location（<see cref="DataDir"/> + file + ".bytes" 拼接口径单源）——
        /// 装载（<see cref="ConfigService"/>）、服务端直读与编辑器产物核对共用，禁第二份拼接。</summary>
        public static string TableDataPath(string file) => DataDir + file + ".bytes";

        /// <summary>
        /// Luban 装载键（**裸表名**——生成物 <c>cfg.Tables</c> 构造按裸名逐表回调 loader，
        /// 见 Generated/Tables.cs）：从 <see cref="Files"/> 的领域相对路径取末段单源派生。
        /// 装载缓存的键一律用它（领域路径只作位置）；键/位置两侧对不上即 "key not present"。</summary>
        public static string TableName(string file)
        {
            int slash = file.LastIndexOf('/');
            return slash < 0 ? file : file.Substring(slash + 1);
        }
    }
}
