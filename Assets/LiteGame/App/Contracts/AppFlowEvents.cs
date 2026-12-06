namespace LiteGame.App.Contracts
{
    /// <summary>主流程阶段切换领域事件（供全局表现组件如背景音乐导演订阅，避免直接耦合状态机）。</summary>
    public sealed class ProcedureStageChangedEvent
    {
        public ProcedureStageChangedEvent(int stageId, string stageName)
        {
            StageId = stageId;
            StageName = stageName ?? string.Empty;
        }

        public int StageId { get; }
        public string StageName { get; }
    }

    /// <summary>对局地图加载完成领域事件（供环境音、地图表现组件等订阅）。</summary>
    public sealed class BattleMapLoadedEvent
    {
        public BattleMapLoadedEvent(int mapId)
        {
            MapId = mapId;
        }

        public int MapId { get; }
    }
}
