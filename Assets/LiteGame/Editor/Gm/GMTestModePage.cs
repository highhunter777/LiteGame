using LiteGame.App.Contracts.BattleLifecycle;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteFramework;

using UnityEditor;
using UnityEngine;
using LiteGame.Modules.Config;
using LiteGame.Lobby;
using LiteGame.Lobby.Http;
using LiteGame.Account;
using LiteGame.Account.Http;
using LiteGame.App.Deployment;
using LiteGame.Dev.Kernel;
using LiteGame.Battle.Dev.Session;
using LiteGame.Battle.Session.Entry;
using LiteGame.Dev.Tunables;
using LiteGame.App.Content.Config;
using LiteFramework.Adapters.Unity.Async;



namespace LiteGame.Editor.Gm
{
    /// <summary>
    /// GM 工具箱的外部测试房入口、客户端调试和服务端 GM 规则。
    /// </summary>
    internal sealed class GMTestModePage : IGMPage
    {
        public GUIContent Title => new GUIContent("本地测试模式");

        public void OnShow() => RefreshTestRoomMaps();
        public void OnHide() { }
        public void Poll()
        {
            if (_testRoomMaps.Count == 0) RefreshTestRoomMaps();
        }

        public void Draw()
        {
            DrawTestModeSection();
            DrawCloudGmBlock();
            DrawHeadExportBlock();
            DrawLookFovBlock();
        }

        // ---- 云端测试房与服务端 GM ----

        private string _gmUrl;
        private string _gmKey;
        private string _gmRoom;
        private int _gmFlags;
        private string _gmStatus = "未下发";
        private bool _gmInit;

        private readonly List<(int Id, string Name)> _testRoomMaps = new List<(int Id, string Name)>();
        private int _testRoomMapIndex;
        private bool _testRoomBusy;
        private string _testRoomStatus = "(未创建)";

        /// <summary>
        /// 云端测试房与 GM 下发：普通房 = standard（大厅建房，正常结算）；云端测试房 = sandbox （隐藏、不进大厅、不结算，地图随建房票据盖章）。
        /// </summary>
        private void DrawCloudGmBlock()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("云端测试房（sandbox）", EditorStyles.boldLabel);

            MetaEntryConfig deploy = MetaDeployConfig.LoadWithBaked();
            if (!_gmInit)
            {
                _gmUrl = deploy.ResolvedGmUrl;
                _gmKey = deploy.GmKey;
                _gmInit = true;
            }

            IAccountDomain domain = GMEditorResolve.Runtime?.Accounts;
            MetaLoginService login = GMEditorResolve.Runtime?.MetaLogin;
            bool configured = login != null && login.IsConfigured;
            bool loggedIn = configured && domain != null && domain.IsOpen;
            bool roomKeyReady = !string.IsNullOrEmpty(deploy.RoomGmKey);

            EditorGUILayout.HelpBox(
                "普通房 = standard（大厅选图/人数，正常结算）；云端测试房 = sandbox（隐藏、不进大厅、不结算）。"
                + "测试房由本页显式创建，地图随建房票据盖章。",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (_testRoomMaps.Count > 0)
                {
                    var names = new string[_testRoomMaps.Count];
                    for (int i = 0; i < _testRoomMaps.Count; i++) names[i] = _testRoomMaps[i].Name;
                    _testRoomMapIndex = EditorGUILayout.Popup("测试房地图", _testRoomMapIndex, names, GUILayout.Width(260));
                }
                else
                {
                    EditorGUILayout.LabelField("测试房地图", "地图表未装载", GUILayout.Width(260));
                    if (GUILayout.Button("↻", GUILayout.Width(24))) RefreshTestRoomMaps();
                }
            }

            if (!configured) EditorGUILayout.HelpBox("Meta 未装配/未配置——先进入 Play 并完成登录。", MessageType.Warning);
            else if (!loggedIn) EditorGUILayout.HelpBox("当前未登录——先在大厅完成游客登录。", MessageType.Warning);
            if (!roomKeyReady) EditorGUILayout.HelpBox("缺测试房口令：deploy.args/命令行加 -room.gmkey=<口令>。", MessageType.Warning);

            using (new EditorGUI.DisabledScope(!loggedIn || !roomKeyReady || _testRoomMaps.Count == 0 || _testRoomBusy))
            {
                if (GUILayout.Button(_testRoomBusy ? "创建中……" : "创建并进入云端测试房"))
                    CreateTestRoomAsync().ForgetLogged("GMTestModePage");
            }
            EditorGUILayout.LabelField("测试房状态：" + _testRoomStatus, EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("GM 规则下发（仅云端测试房）", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(
                "免死/无限弹药由服务端权威生效，客户端预测按快照 gm_flags 同值；只对云端测试房生效，普通房返回 409。",
                MessageType.Info);

            _gmUrl = EditorGUILayout.TextField("GM 地址", _gmUrl ?? "");
            _gmKey = EditorGUILayout.PasswordField("GM 密钥", _gmKey ?? "");
            _gmRoom = EditorGUILayout.TextField("房号（留空 = 唯一测试房）", _gmRoom ?? "");

            using (new EditorGUILayout.HorizontalScope())
            {
                bool noDeath = (_gmFlags & global::LiteSim.Match.MatchTestRules.FlagNoDeath) != 0;
                if (GUILayout.Button((noDeath ? "✓ " : "") + "免死"))
                {
                    _gmFlags ^= global::LiteSim.Match.MatchTestRules.FlagNoDeath;
                    SendGmRules();
                }
                bool infinite = (_gmFlags & global::LiteSim.Match.MatchTestRules.FlagInfiniteAmmo) != 0;
                if (GUILayout.Button((infinite ? "✓ " : "") + "无限弹药"))
                {
                    _gmFlags ^= global::LiteSim.Match.MatchTestRules.FlagInfiniteAmmo;
                    SendGmRules();
                }
                if (GUILayout.Button("关闭全部 GM"))
                {
                    _gmFlags = 0;
                    SendGmRules();
                }
            }
            EditorGUILayout.LabelField("状态：" + _gmStatus, EditorStyles.wordWrappedLabel);
        }

        /// <summary>地图候选 = 当前配置表 tbmap 全行（与大厅开房选图同源）；表未装载时留空，进入 Play 后由 Poll 刷新。</summary>
        private void RefreshTestRoomMaps()
        {
            _testRoomMaps.Clear();
            IConfigService config = GMEditorResolve.Runtime?.Config;
            if (config == null || !config.Loaded || config.Tables?.Tbmap == null)
            {
                _testRoomMapIndex = 0;
                return;
            }

            var rows = config.Tables.Tbmap.DataList;
            for (int i = 0; i < rows.Count; i++)
                _testRoomMaps.Add((rows[i].MapId, rows[i].Name));
            _testRoomMapIndex = Mathf.Clamp(_testRoomMapIndex, 0, Mathf.Max(0, _testRoomMaps.Count - 1));
        }

        /// <summary>显式 sandbox 建房：模板固定 <see cref="RoomTemplates.TestRoomTemplate"/>，口令取部署注入；
        /// 成功后服务端票据即达、流程机进房，房号回填到 GM 规则区。</summary>
        private async UniTask CreateTestRoomAsync()
        {
            IAccountDomain domain = GMEditorResolve.Runtime?.Accounts;
            MetaLoginService login = GMEditorResolve.Runtime?.MetaLogin;
            if (login == null || !login.IsConfigured) { _testRoomStatus = "Meta 未装配/未配置"; return; }
            if (domain == null || !domain.IsOpen) { _testRoomStatus = "未登录"; return; }
            if (_testRoomMaps.Count == 0) { _testRoomStatus = "地图表未装载"; return; }

            IBattleLauncher launcher = GMEditorResolve.Runtime?.BattleLauncher;
            if (launcher == null) { _testRoomStatus = "IBattleLauncher 未装配"; return; }

            MetaEntryConfig deploy = MetaDeployConfig.LoadWithBaked();
            if (string.IsNullOrEmpty(deploy.RoomGmKey)) { _testRoomStatus = "缺 room.gmkey"; return; }

            int mapId = _testRoomMaps[_testRoomMapIndex].Id;
            _testRoomBusy = true;
            _testRoomStatus = $"创建中（{RoomTemplates.TestRoomTemplate}，地图 #{mapId}）……";
            try
            {
                BattleLaunchResult result = await launcher.CreateTestRoomAsync(mapId, deploy.RoomGmKey);
                if (result.Ok)
                {
                    _gmRoom = result.RoomId;
                    _testRoomStatus = $"已创建并请求进入：{result.RoomId}（地图 #{mapId}）";
                }
                else
                {
                    _testRoomStatus = "失败：" + result.Reason + " " + result.Detail;
                }
            }
            catch (Exception ex)
            {
                _testRoomStatus = "异常：" + ex.Message;
            }
            finally
            {
                _testRoomBusy = false;
            }
        }

        /// <summary>同步下发（编辑器低频操作；超时 5 s，不阻塞到无响应）。口令与响应正文只进状态行、不落日志。</summary>
        private void SendGmRules()
        {
            if (string.IsNullOrEmpty(_gmUrl) || string.IsNullOrEmpty(_gmKey))
            {
                _gmStatus = "缺 GM 地址/密钥——deploy.args 或命令行加 -gm.url / -gm.key";
                return;
            }

            try
            {
                string body = string.IsNullOrEmpty(_gmRoom)
                    ? "{\"flags\":" + _gmFlags + "}"
                    : "{\"room\":\"" + _gmRoom + "\",\"flags\":" + _gmFlags + "}";

                using var client = new System.Net.Http.HttpClient { Timeout = System.TimeSpan.FromSeconds(5) };
                using var content = new System.Net.Http.StringContent(
                    body, System.Text.Encoding.UTF8, "application/json");
                using var request = new System.Net.Http.HttpRequestMessage(
                    System.Net.Http.HttpMethod.Post, _gmUrl + "/gm/rules");
                request.Headers.Add("X-GM-Key", _gmKey);
                request.Content = content;
                using var response = client.SendAsync(request).GetAwaiter().GetResult();
                using var reader = new System.IO.StreamReader(
                    response.Content.ReadAsStreamAsync().GetAwaiter().GetResult());
                _gmStatus = ((int)response.StatusCode) + " " + reader.ReadToEnd();
            }
            catch (System.Exception ex)
            {
                _gmStatus = "失败：" + ex.Message;
            }
        }

        private void DrawTestModeSection()
        {
            EditorGUILayout.LabelField($"本地测试房（{ProcedureMatch.TestRoomId}）", EditorStyles.boldLabel);
            DebugKernel kernel = GMEditorResolve.Kernel;
            if (kernel == null)
            {
                EditorGUILayout.HelpBox("DebugKernel 未装配——先进入 Play。", MessageType.Warning);
            }
            else
            {
                EditorGUILayout.LabelField(kernel.IsTestModeActive ? "测试模式已启用" : "测试模式未启用");

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("进入本地测试房")) kernel.RequestEnterTestMode();
                    if (GUILayout.Button("退出本地测试房")) kernel.RequestExitTestMode();
                }

                EditorGUILayout.LabelField("客户端调试开关", EditorStyles.miniBoldLabel);
                foreach (TestModeOptions.Info option in kernel.Options)
                {
                    bool current = kernel.GetOption(option.Id);
                    bool value = GUILayout.Toggle(current, "  " + option.Label);
                    if (value != current)
                        kernel.TrySetOption(option.Id.ToString(), value, out _, clientOnly: true);
                }
            }
            EditorGUILayout.HelpBox(
                $"先启动独立 RoomServer，Unity 通过 UDP/KCP 连接 {ProcedureMatch.TestHost}:{ProcedureMatch.TestPort}。"
                + "入口不携带票据，需使用允许免票的本地测试配置。", MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("选中场景 DevStartupConfig", GUILayout.Width(150)))
                {
                    var config = UnityEngine.Object.FindAnyObjectByType<DevStartupConfig>(FindObjectsInactive.Include);
                    if (config != null) Selection.activeObject = config;
                }
                EditorGUILayout.LabelField("客户端开关的进房初值在 Inspector 设置。", EditorStyles.miniLabel);
            }
            if (Application.isPlaying
                && UnityEngine.Object.FindObjectsByType<DevStartupConfig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length == 0)
                EditorGUILayout.HelpBox("场景未挂 DevStartupConfig：启动配置不可用（进房套默认口径）。", MessageType.Warning);
            if (Application.isPlaying
                && UnityEngine.Object.FindObjectsByType<DebugRuntimeTuner>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length == 0)
                EditorGUILayout.HelpBox("场景未挂 DebugRuntimeTuner：时钟旋钮不生效。", MessageType.Warning);
        }

        // ---- 爆头区实时调（运行态覆写；判定与身位可视化同读注入实例）----

        /// <summary>爆头区导出（调参滑杆在「调试参数」页；本块只保留编辑器独占的导出动作）。当前值读数经内核调参发现面。</summary>
        private static void DrawHeadExportBlock()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("爆头区导出（滑杆在「调试参数」页）", EditorStyles.boldLabel);
            DebugKernel kernel = GMEditorResolve.Kernel;
            if (kernel == null)
            {
                EditorGUILayout.HelpBox("DebugKernel 未装配——先进入 Play（当前值读数经内核调参发现面）。", MessageType.Warning);
                return;
            }
            float height = LiteSim.Combat.Config.CombatConfig.Geometry.HitscanHeight;
            float shown = TunableValue(kernel, "head.line");
            float radiusShown = TunableValue(kernel, "head.radius");
            EditorGUILayout.LabelField($"比例 {shown / height:F3}    带高 {height - shown:F3} m    当前导出值：下沿 {LiteSim.Combat.Config.CombatConfig.Geometry.HeadHitLine:F3} m / 半径 {LiteSim.Combat.Config.CombatConfig.Geometry.HeadshotRadius:F3} m");
            if (GUILayout.Button("导出当前爆头区到 #combatgeom 表"))
            {
                string report = global::LiteGame.Editor.Baking.Body.HeadHitLineTuner.Export(shown / height, radiusShown);
                EditorUtility.DisplayDialog("爆头区导出", report, "OK");
            }
            EditorGUILayout.HelpBox(
                "导出只写 `#combatgeom` 表源（不触发重编译）；需在出对局后跑 python scripts/codegen/toolbox.py luban → "
                + "python scripts/codegen/toolbox.py build-hash，再进房才生效。",
                MessageType.Info);
        }

        /// <summary>按 Id 读调参当前值（经内核发现面——投影不自拼读数；未登记返回 0 并不再深究）。</summary>
        private static float TunableValue(DebugKernel kernel, string id)
        {
            IReadOnlyList<DebugTunable> tunables = kernel.Tunables;
            for (int i = 0; i < tunables.Count; i++)
                if (string.Equals(tunables[i].Id, id, StringComparison.Ordinal)) return tunables[i].Get();
            return 0f;
        }

        // ---- 视角 FOV（编辑器独占场景值；灵敏度/ADS 收敛在「调试参数」页）----

        /// <summary>FOV 直写运行时 vcam lens（场景值单源在 BattleRig.unity——Play 退出即回场景值，定档后写回场景）。</summary>
        private static void DrawLookFovBlock()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("视角 FOV 试调（场景值，定档写回场景）", EditorStyles.boldLabel);
            const float refFov = 75f;         // Player 机场景 FOV（BattleRig.unity）
            const float refAdsFov = 55f;      // Aim 机场景 FOV
            EditorGUI.BeginChangeCheck();
            float fov = EditorGUILayout.Slider("腰射 FOV（写 Player 机）", FindVcamFov("Player Camera", refFov), 60f, 100f);
            float adsFov = EditorGUILayout.Slider("ADS FOV（写 Aim 机）", FindVcamFov("Aim Camera", refAdsFov), 45f, 70f);
            if (EditorGUI.EndChangeCheck())
            {
                SetVcamFov("Player Camera", fov);
                SetVcamFov("Aim Camera", adsFov);
            }
            if (GUILayout.Button("复位（回场景值）"))
            {
                SetVcamFov("Player Camera", refFov);
                SetVcamFov("Aim Camera", refAdsFov);
            }
            EditorGUILayout.HelpBox(
                "FOV 直写运行时 vcam（Play 退出回场景值）；灵敏度/ADS 收敛在「调试参数」页。",
                MessageType.Info);
        }

        /// <summary>按名找运行时 vcam（CinemachineVirtualCamera 组件——按串取，Editor 程序集不引
        /// Cinemachine 装配，lens 经 SerializedObject 读写，避免为调参面扩装配依赖）。
        /// 找不到（BattleRig 未加载/非 Play）= null。</summary>
        private static UnityEngine.Component FindVcam(string vcamName)
        {
            var go = UnityEngine.GameObject.Find(vcamName);
            return go != null ? go.GetComponent("CinemachineVirtualCamera") : null;
        }

        /// <summary>读 vcam FOV（找不到 = 参照值兜底显示）。</summary>
        private static float FindVcamFov(string vcamName, float fallback)
        {
            var vcam = FindVcam(vcamName);
            if (vcam == null) return fallback;
            var lens = new UnityEditor.SerializedObject(vcam).FindProperty("m_Lens");
            var fov = lens?.FindPropertyRelative("FieldOfView");
            return fov != null ? fov.floatValue : fallback;
        }

        private static void SetVcamFov(string vcamName, float fov)
        {
            var vcam = FindVcam(vcamName);
            if (vcam == null) return;
            var so = new UnityEditor.SerializedObject(vcam);
            var fovProp = so.FindProperty("m_Lens")?.FindPropertyRelative("FieldOfView");
            if (fovProp == null) return;
            fovProp.floatValue = fov;
            so.ApplyModifiedPropertiesWithoutUndo();   // 运行时内存值——Play 退出即回场景值
        }

    }
}
