using LiteGame.App.Contracts.Diagnostics;
using LiteGame.Battle.World.Map.Logic;
using LiteGame.Battle.World.Map.Logic.Contracts;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Errors;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Scene;
using LiteGame.HotFramework.UI.Feedback;
using UnityEngine.SceneManagement;

namespace LiteGame.App.GameFlow.Battle
{
    internal sealed class BattleSceneGroup
    {
        private readonly ISceneService _scenes;
        private readonly IMapProvider _maps;
        private readonly FeedbackService _feedback;
        private readonly List<string> _ownedScenes = new List<string>(2);
        private Scene _sceneBeforeBattle;

        public BattleSceneGroup(ISceneService scenes, IMapProvider maps, FeedbackService feedback)
        {
            _scenes = scenes;
            _maps = maps;
            _feedback = feedback;
        }

        public bool HasOwnedScenes => _ownedScenes.Count != 0;

        public string DescribeOwnedScenes() => string.Join(", ", _ownedScenes);

        public async UniTask LoadAsync(int joinedMapId, CancellationToken ct)
        {
            if (_scenes == null) return;
            if (_maps == null)
                throw new InvalidOperationException(
                    "战斗场景组缺少地图表提供者");
            // 等遮罩真正开面再压加载：开面是异步入队（转场/加载 prefab），开面在途时若走到收场，
            // 排队中的开面随后落地即成孤儿面（落地即收，但会闪一下）——等就绪再载，过渡更稳。
            for (int i = 0; i < 120 && _feedback != null && !_feedback.LoadingVisible; i++)
                await UniTask.Yield(ct);
            _sceneBeforeBattle = SceneManager.GetActiveScene();      // 离场还原端点（进场前活动场景）
            int mapId = BattleScenes.ResolveMapId(joinedMapId);      // 0 = 服务器未标注 → 首图口径（单源裁决）
            string map = _maps.ScenePath(mapId);
            _feedback?.ReportLoading("正在加载对局场景…", 0.05f);
            await LoadOwnedSceneAsync(BattleScenes.Rig, ct);
            _feedback?.ReportLoading("正在加载地图…", 0.5f);
            await LoadOwnedSceneAsync(map, ct);
            // 对局活动场景 = 地图（显式裁决，不依赖"Rig 先、地图后"的加载顺序隐含态）：清屏天空盒与
            // 环境光/雾按**活动场景**的 RenderSettings 取——视觉决策归地图场景资产（启动底色批）。
            Scene mapScene = SceneManager.GetSceneByPath(map);
            if (mapScene.IsValid())
            {
                if (SceneManager.GetActiveScene() != mapScene) SceneManager.SetActiveScene(mapScene);
            }
            else
            {
                Log.Warning($"[Battle] 对局场景已加载但按路径找不到场景对象，活动场景保持现状:{map}", LogTag.Scene);
            }
            _feedback?.ReportLoading("场景就绪", 0.95f);
            Log.Info($"[Battle] 对局场景组已加载:Rig={BattleScenes.Rig} Map={map}（map_id={mapId} 叠加数 {_scenes.AdditiveCount}）", GameLogTags.Battle);
        }

        /// <summary>加载本局场景并登记持有责任；await 抛取消但场景已落地时也按 IsLoaded 登记，避免漏卸。</summary>
        private async UniTask LoadOwnedSceneAsync(string location, CancellationToken ct)
        {
            if (_scenes == null || string.IsNullOrEmpty(location) || _scenes.IsLoaded(location)) return;
            try
            {
                try
                {
                    await _scenes.LoadAdditiveAsync(location, ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (ClientErrorException)
                {
                    throw;                             // 抛出点已分类（含 Fatal），不在这里降级
                }
                catch (Exception ex)
                {
                    // 实际场景加载失败属于房间可恢复：清理本局后再走 RecoveryStep 确认回大厅。
                    throw new ClientErrorException(ErrorKind.Recoverable,
                        "对局场景加载失败:" + location, ex);
                }
            }
            finally
            {
                if (_scenes.IsLoaded(location) && !_ownedScenes.Contains(location))
                    _ownedScenes.Add(location);
            }
        }

        /// <summary>离场只逆序卸载本局登记持有的场景；未实际加载的条目不调用服务。</summary>
        public async UniTask UnloadAsync(CancellationToken ct)
        {
            if (_scenes == null)
            {
                _ownedScenes.Clear();
                return;
            }
            RestoreActiveSceneBeforeUnload();

            for (int i = _ownedScenes.Count - 1; i >= 0; i--)
            {
                string location = _ownedScenes[i];
                if (!_scenes.IsLoaded(location))
                {
                    _ownedScenes.RemoveAt(i);
                    continue;
                }
                await _scenes.UnloadAdditiveAsync(location, ct);
                _ownedScenes.RemoveAt(i);
            }
        }

        /// <summary>卸载前显式还原活动场景到进场前值：不依赖 Unity 对"卸载活动场景"的自动回落
        /// （回落目标的选择顺序未文档化——地图先卸会短暂落回 Rig 的环境设置）。</summary>
        private void RestoreActiveSceneBeforeUnload()
        {
            if (!_sceneBeforeBattle.IsValid()) return;
            if (SceneManager.GetActiveScene() != _sceneBeforeBattle)
                SceneManager.SetActiveScene(_sceneBeforeBattle);
            _sceneBeforeBattle = default;                // 一次性消费，不跨场次持留
        }
    }
}
