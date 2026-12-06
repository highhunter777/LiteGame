namespace LiteSim.World
{
    /// <summary>
    /// 实体纯内部确定性运行态（粗粒度 SoA 冷/内部表：<c>WorldState.Internals[slot]</c>）。
    /// 不进公共快照，随 <see cref="WorldState"/> 整块深拷与全量校验，避免污染热表 <see cref="EntityState"/> 缓存行。
    /// </summary>
    public partial struct EntityInternalState
    {
        /// <summary>离场转向中（0 = 否；1 = 武装/进行中）。</summary>
        [StateLayer(StateLayer.Internal)]
        public byte FaceExitTurning;

        /// <summary>半自动扳机已武装（1 = 可击发；0 = 自上次击发后未松开）。</summary>
        [StateLayer(StateLayer.Internal)]
        public byte SemiFireArmed;

        /// <summary>跳跃键武装标记（1 = 松开后待触发；0 = 已消费，需松开重臂）。</summary>
        [StateLayer(StateLayer.Internal)]
        public byte JumpArmed;

        /// <summary>离地宽容帧数（Coyote Time，0..5 帧）。</summary>
        [StateLayer(StateLayer.Internal)]
        public byte CoyoteFrames;

        /// <summary>攀爬剩余逻辑帧数（0 = 非攀爬）。</summary>
        [StateLayer(StateLayer.Internal)]
        public byte ClimbFramesLeft;

        /// <summary>本次攀爬总逻辑帧数。</summary>
        [StateLayer(StateLayer.Internal)]
        public byte ClimbTotalFrames;

        /// <summary>开镜过渡剩余帧数（0 = 已完全开镜或未激活过渡；&gt;0 = 距完全收窄散布的剩余帧数）。</summary>
        [StateLayer(StateLayer.Internal)]
        public byte AdsTransitionRemaining;

        /// <summary>攀爬起点坐标。</summary>
        [StateLayer(StateLayer.Internal)]
        public float ClimbStartX;

        [StateLayer(StateLayer.Internal)]
        public float ClimbStartY;

        [StateLayer(StateLayer.Internal)]
        public float ClimbStartZ;

        /// <summary>攀爬落点坐标。</summary>
        [StateLayer(StateLayer.Internal)]
        public float ClimbTargetX;

        [StateLayer(StateLayer.Internal)]
        public float ClimbTargetY;

        [StateLayer(StateLayer.Internal)]
        public float ClimbTargetZ;
    }
}
