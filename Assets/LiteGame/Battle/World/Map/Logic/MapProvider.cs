using LiteGame.App.Contracts;
using LiteGame.Battle.World.Map.Logic.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using LiteFramework;
using LiteSim;
using LiteSim.Map;
using LiteSim.Config;

namespace LiteGame.Battle.World.Map.Logic
{
    /// <summary>
    /// 读已发布的地图表，经共享投影构造判定地图。
    /// </summary>
    public sealed class MapProvider : IMapProvider
    {
        private readonly Func<cfg.TbMap> _table;

        public MapProvider(Func<cfg.TbMap> table)
        {
            _table = table ?? throw new ArgumentNullException(nameof(table));
        }

        public MapData GetMap(int mapId = MapTableProjection.DefaultMapId)
            => MapTableProjection.Project(_table(), mapId);

        public string ScenePath(int mapId)
        {
            cfg.Map row = RowOrThrow(mapId);
            if (string.IsNullOrEmpty(row.Scene))
                throw new InvalidDataException(
                    $"tbmap map_id={mapId} 缺 scene 列（地图场景路径——多图批新增；重烘+Luban 生成 后表行才有值）");
            return row.Scene;
        }

        public IReadOnlyList<string> ScenePaths()
        {
            cfg.TbMap table = _table();
            if (table == null)
                throw new InvalidDataException("tbmap 未装载——表链缺 Map 域（TableLayout.Files 应含 "
                    + MapTableProjection.TableFile + "）");
            var paths = new List<string>(table.DataList.Count);
            for (int i = 0; i < table.DataList.Count; i++)
            {
                string scene = table.DataList[i].Scene;
                if (string.IsNullOrEmpty(scene))
                    throw new InvalidDataException(
                        $"tbmap map_id={table.DataList[i].MapId} 缺 scene 列（场景路径）——重烘+Luban 生成 后表行才有值");
                if (!paths.Contains(scene)) paths.Add(scene);   // 多行共用场景=去重（幂等卸载面）
            }
            return paths;
        }

        public IReadOnlyList<MapOption> Options
        {
            get
            {
                cfg.TbMap table = _table();
                if (table == null)
                    throw new InvalidDataException("tbmap 未装载——表链缺 Map 域（TableLayout.Files 应含 "
                        + MapTableProjection.TableFile + "）");
                var options = new List<MapOption>(table.DataList.Count);
                for (int i = 0; i < table.DataList.Count; i++)
                {
                    cfg.Map row = table.DataList[i];
                    options.Add(new MapOption(row.MapId, row.Name));
                }
                return options;
            }
        }

        private cfg.Map RowOrThrow(int mapId)
        {
            cfg.TbMap table = _table();
            if (table == null)
                throw new InvalidDataException("tbmap 未装载——表链缺 Map 域（TableLayout.Files 应含 "
                    + MapTableProjection.TableFile + "）");
            cfg.Map row = table.GetOrDefault(mapId);
            if (row == null)
                throw new InvalidDataException($"tbmap 缺 map_id={mapId} 行——地图数据未生成/行键漂移（跑 python scripts/codegen/toolbox.py luban）");
            return row;
        }
    }

    /// <summary>
    /// 对局场景**装载语义单源**（多图批收敛）：Rig＝装配件（vcam×2）。
    /// </summary>
    public static class BattleScenes
    {
        /// <summary>对局装配场景（Rig：`Player Camera`/`Aim Camera` 两台 vcam）。</summary>
        public const string Rig = AssetKeys.Scenes.BattleRig;

        /// <summary>本局地图行键裁决（**唯一处**）：JoinAck 声明 &gt;0 用之；0/负 = 服务器未标注
        /// （嵌入式/测试直构）→ 首图（<see cref="MapTableProjection.DefaultMapId"/>）。
        /// 场景路径与判定图行都必须经本裁决后取值（两处同键 = 同图）。</summary>
        public static int ResolveMapId(int joinedMapId)
            => joinedMapId > 0 ? joinedMapId : MapTableProjection.DefaultMapId;

        /// <summary>本地服（dev）形态的宿主地图行键：本地测试模式 = 训练图，其余 = 首图。
        /// **只在装配根建本地传输时用**（真服务器形态的图由服务器定——本裁决不进产品路径）。</summary>
        public static int LocalServerMapId(bool testRoom)
            => testRoom ? MapTableProjection.TrainingMapId : MapTableProjection.DefaultMapId;
    }
}
