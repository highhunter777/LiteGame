using UnityEngine;

namespace LiteGame.Battle.Combat.Input.Presentation
{
    /// <summary>
    /// **瞄准相机注入口**（可选能力，设备源按需实现）：把对局渲染相机交给需要相机做瞄准解算的设备源。
    /// </summary>
    public interface IAimCameraSink
    {
        /// <summary>注入渲染相机；null = 不做相机相关换算。</summary>
        void SetAimCamera(UnityEngine.Camera camera);
    }

    /// <summary>
    /// **自由视角设备读数**（可选能力）：像素级视角增量与肩位切换沿。
    /// </summary>
    public interface ILookDevice
    {
        /// <summary>本帧视角增量（像素；纯视图侧读数，不进意图三件、不上行）。</summary>
        Vector2 LookDelta { get; }

        /// <summary>自由观察按住（Alt；新 Input System 的 FreeLook action）。</summary>
        bool FreeLookHeld { get; }

        /// <summary>冻结/解冻瞄准点（自由观察期间由视角控制器控制；冻结期设备源写缓存点）。</summary>
        void SetAimFrozen(bool frozen);

        /// <summary>狙击开镜滚轮切倍增量（正=放大至 8x，负=缩回 4x，0=无滚动）。</summary>
        float ScopeZoomScrollDelta => 0f;

        /// <summary>重置点按开镜锁存态（模态界面/阵亡/复活时自动退出开镜）。</summary>
        void ResetAimToggle() { }
    }

    /// <summary>单人靶场训练面板热键读数（可选能力，隔离表现层对 InputSystem 的直接依赖）。</summary>
    public interface ITrainingPanelHotkeyDevice
    {
        /// <summary>CapsLock 本帧按下沿。</summary>
        bool TrainingPanelTogglePressed { get; }
    }

    /// <summary>死斗局内武器选择面板热键读数（可选能力，隔离表现层对 InputSystem 的直接依赖）。</summary>
    public interface ILoadoutPanelHotkeyDevice
    {
        /// <summary>B 键本帧按下沿。</summary>
        bool LoadoutPanelTogglePressed { get; }
    }
}
