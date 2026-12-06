using UnityEngine;

namespace LiteGame.Battle.World.Camera.Presentation
{
    /// <summary>
    /// 战斗相机服务端口：接收跟随、视角与瞄准意图，并管理相机服务生命周期。
    /// </summary>
    public interface ICameraService
    {
        /// <summary>是否已收到过焦点（首帧落位后为 true；诊断/测试用）。</summary>
        bool HasFocus { get; }

        /// <summary>当前焦点（表现空间；未跟随过 = <c>Vector3.zero</c>）。</summary>
        Vector3 Focus { get; }

        /// <summary>
        /// 跟随目标表现位姿（每渲染帧调用）。
        /// </summary>
        void Follow(in Vector3 target, in Quaternion facing, float deltaSeconds);

        /// <summary>瞄准态通知：本地玩家处于 ADS（右键瞄准）时传 true——期望**瞄准视角 接管**。</summary>
        void SetAiming(bool aiming);

        /// <summary>设置开镜/收镜相机混合时长（秒；按当前武器开镜速度定制）。</summary>
        void SetAimBlendSeconds(float seconds) { }

        /// <summary>狙击镜倍率 FOV 覆写（verticalFov &gt; 0 时进入开镜低 FOV；&lt;= 0 还原默认瞄准机 FOV）。</summary>
        void SetScopeFov(float verticalFov) { }

        /// <summary>左/右肩切换（本地视角构图语义口）：实现按场景肩偏的镜像表达，不改
        /// 距离/俯仰/FOV；无肩偏配置时如实 no-op。左/右的具体宽度归场景配置单源。</summary>
        void ToggleShoulder();

        /// <summary>设置越肩侧（false=右肩，true=左肩；幂等，同值不重复写相机）。</summary>
        void SetShoulderSide(bool leftShoulder) { }

        /// <summary>绝对视角角（弧度；yaw 环绕、pitch 按实现限位钳制）——自由观察回正/强制退出落位用；
        /// 避免用 AddLookDelta 反复逼近留下残差。</summary>
        void SetLookAngles(float yawRad, float pitchRad);

        /// <summary>
        /// 本地视角增量（第三人称自由视角）：把本帧输入源的视角增量（弧度）累进服务自持的相机 yaw/pitch 状态（yaw 环绕、pitch 按实现限位钳制）。
        /// </summary>
        void AddLookDelta(float yawDelta, float pitchDelta);

        /// <summary>当前视角 yaw（弧度，服务自持状态；诊断/测试读口）。未收到过增量 = 0。</summary>
        float LookYaw { get; }

        /// <summary>当前视角 pitch（弧度，正 = 上仰、服务自持状态、已按实现限位钳制；诊断/测试读口）。未收到过增量 = 0。</summary>
        float LookPitch { get; }

        /// <summary>重置跟随状态（解除控制/重开局/复活传送硬切时调：下一次 <see cref="Follow"/> 直接落位，
        /// 不从上一次位置阻尼飞过去——否则镜头追赶期间角色可能在画面外。</summary>
        void Reset();

        /// <summary>按需解析并确认相机就绪（场景可能刚切换；非 Cinemachine 实现可恒 true）。</summary>
        bool EnsureReady();

        /// <summary>释放本服务持有的对象（幂等；宿主/流程关闭时调）。</summary>
        void Shutdown();
    }

    /// <summary>
    /// **渲染相机来源**（可选能力，相机实现按需实现）：表现层要拿"真正在渲染的那台相机"。
    /// </summary>
    public interface IRenderCameraSource
    {
        /// <summary>解析虚拟相机（vcam 是场景对象——视图未建前可能尚未解析）。返回是否解析到。</summary>
        bool EnsureCamera();

        /// <summary>渲染相机（Cinemachine brain 的 OutputCamera）；解析不到返回 null。</summary>
        UnityEngine.Camera TryGetRenderCamera();

        /// <summary>是否已解析到虚拟相机（装配期诊断读口；未解析不是错误——切到配了 vcam 的场景会自动接上）。</summary>
        bool HasCamera { get; }

        /// <summary>最近一次解析结论（装配缺口日志用）。</summary>
        string LastResolveReason { get; }
    }
}
