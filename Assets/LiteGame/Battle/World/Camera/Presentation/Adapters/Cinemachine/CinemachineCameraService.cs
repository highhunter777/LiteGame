using LiteGame.App.Contracts;
using LiteFramework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cinemachine;
using LiteFramework.Core.Logging;

namespace LiteGame.Battle.World.Camera.Presentation.Adapters.Cinemachine
{
    /// <summary>
    /// 战斗相机的 Cinemachine 实现：协调跟随、视角、瞄准接管与场景绑定的释放。
    /// </summary>
    public sealed class CinemachineCameraService : ICameraService, IRenderCameraSource
    {
        /// <summary>瞄准机接管优先级增量（主 vcam 场景优先级 + 本值）。</summary>
        private const int AimPriorityBoost = 1;

        private readonly CinemachineSceneBinding _binding;
        private readonly CinemachineRigProjection _rig = new CinemachineRigProjection();
        private bool _hasFocus;
        private bool _snapNextFollow;
        private bool _shutdown;

        // ---- 瞄准相机（ADS 接管，持续预放置形态：接线前置到绑定时刻，全程跟着玩家预先就位）----。
        private int _aimPriorityAtBind;            // 接管前优先级（场景配置值——抬升基准由主相机派生，释放时还原回场景值）
        private bool _aiming;                      // 当前语义态（变化沿生效）

        // ---- 本地视角状态（第三人称自由视角：AddLookDelta 累进；纯视图侧，不进意图三件/不上行）----。

        /// <summary>视角 pitch 限位（弧度，正 = 上仰）——机制初档常量单源：**下俯 −65°**、
        /// 上仰 +80°（不对称：下俯再深时越肩构图收益归零，收臂与渐隐也兜不住贴地/穿腿的极端位，
        /// 用户裁决：下俯从 −80° 收到 −65°；上仰保留 80° 覆盖抬头看天）。
        /// 上半身姿态区间另由 <c>AimPitchPosture</c> 钳制，不把相机限位直接当骨骼限位。</summary>
        public const float PitchClampMinRad = -65f * Mathf.Deg2Rad;
        public const float PitchClampMaxRad = 80f * Mathf.Deg2Rad;

        private float _lookYaw;     // 累计视角 yaw（弧度，环绕）
        private float _lookPitch;   // 累计视角 pitch（弧度，限位钳制后值）
        private bool _shoulderLeft; // 左肩构图（场景 FollowOffset.x 镜像；默认右肩）

        /// <summary>当前视角 yaw（弧度；未收增量 = 0）。诊断/测试读口。</summary>
        public float LookYaw => _lookYaw;

        /// <summary>当前视角 pitch（弧度，正 = 上仰，已按限位钳制）。诊断/测试读口。</summary>
        public float LookPitch => _lookPitch;

        public bool HasFocus => _hasFocus;

        public Vector3 Focus { get; private set; }

        /// <summary>当前是否已解析到可用的虚拟相机（未解析到 = <see cref="Follow"/> 为空操作）。</summary>
        public bool HasCamera => _binding.Main != null;

        /// <summary>
        /// 确保已接线一台虚拟相机并回报结果（**按需解析**）。
        /// </summary>
        public bool EnsureCamera()
        {
            if (_binding.Main == null || ReferenceEquals(_binding.Main, null)) Resolve();
            return _binding.Main != null;
        }

        /// <summary>最近一次解析的结果说明（解析成功 = null；失败 = 原因）。诊断/装配检查用。</summary>
        public string LastResolveReason => _binding.LastResolveReason;

        /// <summary>已解析的虚拟相机所在场景名（诊断用；未解析 = null）。</summary>
        public string CameraSceneName => _binding.Main != null ? _binding.Main.gameObject.scene.name : null;

        /// <summary>
        /// 当前接线 vcam 的**渲染相机**（Cinemachine brain 所在 Camera）。
        /// </summary>
        public UnityEngine.Camera TryGetRenderCamera() => _binding.TryGetRenderCamera();

        /// <param name="followTarget">跟随目标；null = 用 vcam 已设的 Follow，仍未设则自建空目标。
        /// **只在解析时生效**（重新解析后沿用同一个偏好）。</param>
        public CinemachineCameraService(Transform followTarget = null)
        {
            _binding = new CinemachineSceneBinding(followTarget);
            Resolve();

            // **场景加载完成即重新解析**：启动场景通常不带 vcam（引导场景只放引导件）， 玩法场景才带——没有这个订阅，服务会一直停在"启动场景没 vcam"的结论上， 即使玩法场景已经加载完。
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_shutdown) return;
            // 只在"当前没接线"时重解析：已经接上有效 vcam 就不动它（叠加场景加载不该打断正在用的相机）。
            if (!_binding.IsAlive()) Resolve();
        }

        /// <summary>
        /// 解析并接线一台虚拟相机（构造时调一次）。
        /// </summary>
        private void Resolve()
        {
            Unbind();
            if (!_binding.ResolveMain()) return;
            _rig.CaptureMain(_binding.Main);
            _binding.BindFollowTarget();
            BindAimCamera();
            ApplyRigDerived();
            Log.Info($"[Camera] 已接线 vcam「{_binding.Main.name}」(scene={_binding.Main.gameObject.scene.name}, priority={_binding.Main.Priority})", GameLogTags.Camera);
        }

        /// <summary>解除当前接线（销毁自建目标、还原 vcam 的 Follow 引用）。</summary>
        private void Unbind()
        {
            if (_binding.Aim != null && !ReferenceEquals(_binding.Aim, null))
            {
                _binding.Aim.Priority = _aimPriorityAtBind;
                _aiming = false;
            }
            _rig.Restore();
            _rig.Clear();
            RestoreBrainBlendTime();
            _binding.Unbind();
        }

        public void Follow(in Vector3 target, in Quaternion facing, float deltaSeconds)
        {
            if (_shutdown) return;

            // 场景切换后 vcam 会随旧场景销毁：这里做一次廉价检查并重解析（切场景不需要调用方记得重建）。
            if (!_binding.IsAlive())
            {
                Resolve();
                if (_binding.Main == null) return;       // 新场景也没有 vcam：如实不动（装配缺口由 HasCamera 暴露）
            }

            Focus = target;                      // 表现空间的目标位置（诊断/HUD 用）
            ApplyLetterbox();                    // 固定 16:9 视口（N1）：X/Y 可见范围不随屏幕画幅变化
            if (_binding.Target != null && !ReferenceEquals(_binding.Target, null))
            {
                Vector3 previous = _binding.Target.position;
                // 位置每帧写。
                _binding.Target.position = Focus;   // 阻尼/平滑在 Cinemachine 侧按 vcam 配置生效

                // 复活/传送是瞬移：仅 Reset 后这一帧要求相机**直接 warp**，否则 vcam 阻尼会从上一条命
                // 的位置慢慢飞过去，模型在镜头追上之前不在画面内（用户实测“复活后模型过一会才出现”）。
                if (_snapNextFollow)
                {
                    _snapNextFollow = false;
                    Vector3 delta = target - previous;
                    if (delta.sqrMagnitude > 0f) _binding.Warp(delta);
                }
            }
            _hasFocus = true;                     // 先置焦点再派生：首次 Follow 也要落到 vcam
            ApplyRigDerived();                    // 视角派生写入（POV 轴 + 轨道 yaw + 恒定臂长俯仰弧——每拍随焦点喂入）
        }

        public void Reset()
        {
            _hasFocus = false;
            Focus = Vector3.zero;
            _snapNextFollow = true;
            _lookYaw = 0f;
            _lookPitch = 0f;
            _shoulderLeft = false;             // 每局从右肩起步（肩位不跨局沿用）
        }

        /// <summary>左/右肩切换（<see cref="ICameraService.ToggleShoulder"/> 契约）：镜像场景
        /// FollowOffset.x；有焦点当拍写入，无焦点由下一次 Follow 落位。</summary>
        public void ToggleShoulder()
        {
            if (_shutdown) return;
            _shoulderLeft = !_shoulderLeft;
            ApplyRigDerived();
        }

        public void SetShoulderSide(bool leftShoulder)
        {
            if (_shutdown || _shoulderLeft == leftShoulder) return;
            _shoulderLeft = leftShoulder;
            ApplyRigDerived();
        }

        /// <summary>绝对视角角写入（<see cref="ICameraService.SetLookAngles"/> 契约）：自由观察回正落位用。</summary>
        public void SetLookAngles(float yawRad, float pitchRad)
        {
            if (_shutdown) return;
            _lookYaw = Mathf.Repeat(yawRad, Mathf.PI * 2f);
            _lookPitch = Mathf.Clamp(pitchRad, PitchClampMinRad, PitchClampMaxRad);
            ApplyRigDerived();
        }

        /// <summary>视角增量累进（<see cref="ICameraService.AddLookDelta"/> 契约）：累进自持 yaw/pitch 状态
        /// （yaw 按 2π 环绕、pitch 钳在限位，**pitch 正 = 上仰**）；零增量无操作。**纯视图侧**——不进意图三件、不上行。
        /// 状态到 vcam 的应用面（POV 轴 + 轨道 yaw + 恒定臂长俯仰弧）在接线与 <see cref="Follow"/> 拍内写入，
        /// 构图基准（距离/肩偏/FOV）仍归场景配置单源。**关闭后静默 no-op**（与"关闭后不写相机"同契约）。</summary>
        public void AddLookDelta(float yawDelta, float pitchDelta)
        {
            if (_shutdown) return;
            if (yawDelta == 0f && pitchDelta == 0f) return;
            _lookYaw = Mathf.Repeat(_lookYaw + yawDelta, Mathf.PI * 2f);
            _lookPitch = Mathf.Clamp(_lookPitch + pitchDelta, PitchClampMinRad, PitchClampMaxRad);
            ApplyRigDerived();   // 有焦点时输入当帧落到 POV 轴/轨道（不等下一次 Follow；无焦点由 Follow 首拍落）
        }

        /// <summary>
        /// 视角派生写入（双机同写）：轨道 yaw 与 POV 水平轴共用 _lookYaw，POV 垂直轴 按 TpsCameraMath.PovVerticalDegrees（pitch 正 = 上仰）。
        /// </summary>
        private void ApplyRigDerived()
            => _rig.Apply(_hasFocus, _lookYaw, _lookPitch, _shoulderLeft);

        /// <summary>固定 16:9 信箱式视口（N1）：3D 相机视口居中裁成 16:9，非 16:9 屏幕留黑边；
        /// X/Y 可见范围在任意屏幕上一致。只在视口变化时写 Camera.rect 并留痕。</summary>
        private void ApplyLetterbox()
        {
            UnityEngine.Camera camera = TryGetRenderCamera();
            if (camera == null) return;
            Rect viewport = CameraAspectLetterbox.Viewport(Screen.width, Screen.height);
            if (camera.rect == viewport) return;
            camera.rect = viewport;
            Log.Info($"[Camera] letterbox {Screen.width}x{Screen.height} viewport={viewport.width:F3}x{viewport.height:F3} offset=({viewport.x:F3},{viewport.y:F3})", GameLogTags.Camera);
        }

        /// <summary>
        /// 瞄准态接管（ICameraService.SetAiming 契约）。
        /// </summary>
        public void SetAiming(bool aiming)
        {
            if (_shutdown) return;

            if (aiming)
            {
                if (_aiming && _binding.Aim != null && !ReferenceEquals(_binding.Aim, null)
                    && _binding.Aim.gameObject.scene.IsValid())
                    return;
                if (_binding.Main == null || ReferenceEquals(_binding.Main, null)) return;   // 主机未接线：保持未接管重试
                BindAimCamera();                              // 幂等：未接线则接线（预放置语义见上）
                if (_binding.Aim == null || ReferenceEquals(_binding.Aim, null)) return;

                if (!_aiming)                                 // 上升沿：切换相机优先级
                {
                    _aiming = true;
                    _aimPriorityAtBind = _binding.Aim.Priority;
                    _binding.Aim.Priority = _binding.Main.Priority + AimPriorityBoost;   // 基准派生：主 vcam 场景优先级 + 本值
                    Log.Info($"[Camera] 瞄准机接管「{_binding.Aim.name}」prio={_binding.Aim.Priority}", GameLogTags.Camera);
                }
            }
            else
            {
                if (!_aiming) return;
                _aiming = false;
                SetScopeFov(0f);
                if (_binding.Aim != null && !ReferenceEquals(_binding.Aim, null))
                {
                    _binding.Aim.Priority = _aimPriorityAtBind;   // 还原优先级；Follow/LookAt 保持接线（持续预放置）
                    Log.Info($"[Camera] 瞄准机释放「{_binding.Aim.name}」prio={_binding.Aim.Priority}", GameLogTags.Camera);
                }
            }
        }

        private float _defaultAimFov;
        private bool _hasDefaultAimFov;
        private float _defaultBrainBlendTime;
        private bool _hasDefaultBrainBlendTime;

        /// <summary>按当前武器开镜速度同步 Cinemachine 默认混合时长（秒）。</summary>
        public void SetAimBlendSeconds(float seconds)
        {
            if (_shutdown) return;
            CinemachineBrain brain = _binding.TryGetBrain();
            if (brain == null) return;
            if (!_hasDefaultBrainBlendTime)
            {
                _defaultBrainBlendTime = brain.m_DefaultBlend.m_Time;
                _hasDefaultBrainBlendTime = true;
            }
            float clamped = Mathf.Clamp(seconds, 0.05f, 1f);
            if (Mathf.Abs(brain.m_DefaultBlend.m_Time - clamped) > 0.002f)
                brain.m_DefaultBlend.m_Time = clamped;
        }

        private void RestoreBrainBlendTime()
        {
            if (!_hasDefaultBrainBlendTime) return;
            CinemachineBrain brain = _binding.TryGetBrain();
            if (brain != null)
                brain.m_DefaultBlend.m_Time = _defaultBrainBlendTime;
            _hasDefaultBrainBlendTime = false;
        }

        /// <summary>狙击镜倍率 FOV 覆写（verticalFov &gt; 0 时直接缩焦瞄准机；&lt;= 0 还原默认 FOV）。</summary>
        public void SetScopeFov(float verticalFov)
        {
            if (_shutdown || _binding.Aim == null || ReferenceEquals(_binding.Aim, null)) return;
            if (!_hasDefaultAimFov)
            {
                _defaultAimFov = _binding.Aim.m_Lens.FieldOfView;
                _hasDefaultAimFov = true;
            }
            float target = verticalFov > 0f ? Mathf.Clamp(verticalFov, 4f, 90f) : _defaultAimFov;
            if (Mathf.Abs(_binding.Aim.m_Lens.FieldOfView - target) > 0.01f)
            {
                var lens = _binding.Aim.m_Lens;
                lens.FieldOfView = target;
                _binding.Aim.m_Lens = lens;
            }
        }

        /// <summary>
        /// 瞄准机**持续预放置**（幂等）：按约定名解析 + Follow/LookAt 接主相机同源焦点 + StandbyUpdate=Always。
        /// </summary>
        private void BindAimCamera()
        {
            if (!_binding.EnsureAimCameraResolved(out bool newlyResolved)) return;
            if (newlyResolved)
            {
                _aimPriorityAtBind = _binding.Aim.Priority;
                _rig.ResetAim(_binding.Aim);
            }
            if (_binding.Aim.Follow == _binding.Target
                && _binding.Aim.m_StandbyUpdate == CinemachineVirtualCameraBase.StandbyUpdateMode.Always) return;

            _binding.Aim.Follow = _binding.Target;
            if (_binding.Aim.LookAt == null) _binding.Aim.LookAt = _binding.Target;
            _binding.Aim.m_StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
            _rig.CaptureAim(_binding.Aim);
            ApplyRigDerived();
            ApplyLetterbox();
            Log.Info($"[Camera] 瞄准机预放置「{_binding.Aim.name}」(follow/lookAt=主焦点, standby=Always)", GameLogTags.Camera);
        }

        /// <summary>最近一次瞄准机解析失败的原因（解析成功/未尝试 = null）。诊断/装配检查用。</summary>
        public string LastAimResolveReason => _binding.LastAimResolveReason;

        public bool EnsureReady() => EnsureCamera();

        public void Shutdown()
        {
            if (_shutdown) return;
            _shutdown = true;
            SceneManager.sceneLoaded -= OnSceneLoaded;   // 退订：静态事件不平账 = 跨 Play 的悬挂回调
            Unbind();
        }
    }
}
