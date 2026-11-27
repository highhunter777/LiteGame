# GM与调试工具分层专项设计

> 现行专项 v3.1（2026-11-24）。裁决客户端作弊与运行时调试工具白名单、单责模块边界、产品零侵入接缝与发布隔离；**术语约定**：运维侧管理通道统称 **GM**（见[云端 GM 专项](云端GM通道专项设计.md)），游戏运行时的开发通道统称**作弊**（见[术语与用词](../../规范/03-术语与用词.md)）。产品运行职责见[客户端目标架构](客户端目标架构总设计.md)，平台与执行平面边界见[工具链平台](开发工具链平台专项设计.md)。

## 1. 模块划分与平面归属

| 模块 | 对应平面与落点 | 内部职责与边界 |
|---|---|---|
| **作弊与运行时调试工具**（含 `DevHUD`） | `runtime` · `Assets/LiteGame/Dev/Runtime/`（`LiteGame.Dev.Runtime`） | 运行内唯一交互三投影（`DevHUD` F1 纯只读、`DevPanel` F2 快捷开关、`DevConsole` F3 命令行/调参）与自治能力模块（`LocalTest`、`Cheats`、`Tuning`、`Replay`、`Diagnostics`、`Probes`）；UI 只管渲染、热键与焦点，不持真值 |
| **网络调试工具** | `runtime` · `Dev/Runtime/WeakNet/`（独立程序集 `LiteGame.Dev.WeakNet`）+ `NetDiag/` | 独立弱网装饰器、`ProtoSniffer` 只读观测与凭据脱敏、强制断线/重连故障动作及 RTT/丢包采样；代码与状态独立自治，运行内 UI 复用 F1/F2/F3，发布包随 Dev 一并剔除 |
| **离线编辑工具** | `editor` · `Assets/LiteGame/Editor/{Toolchain,Baking,UI,Build}` + `Dev/Editor/` | 平台壳（Hub/`ToolWriteScope`）、资产烘焙（含爆头带导出，见[烘焙工具箱](../游戏玩法/烘焙工具箱专项设计.md)）、UI 绑定生成与规范校验、Bundle/HybridCLR 构建钩子、本地测试与作弊 SO 编辑面板，及本地联测外部薄触发壳；不承载运行态页件 |
| **外部工程工具** | `external` · `scripts/{codegen,gate,local,diagnostics}/` + `Tools/` + `Server/{ReplayTool,Apps/LocalDev}` | 代码与表生成（`toolbox.py`）、质量门禁与静态扫描（含独立 `DisciplineScanner`）、本地联测进程编排、离线日志检索与房间权威回放 |
| **外部运维与交付工具** | `external` · `scripts/{build,content,deploy}/` | Player/Bundle 构建与签名发布、云端部署与隧道、运维侧 **GM** 通道（`deploy/gm.py`）；运维 **GM** 密钥与 `/gm/*` 仅留在此层 |

- 白名单之外不引入新的客户端工具。游戏运行期的作弊与调试交互统一收敛到运行内 F1/F2/F3，不再在编辑器 Hub 维护平行的运行态页件。

## 2. 产品零侵入接缝与开发装配

- **退役产品域胖开发会话接口**：产品代码（`App`、`Battle`、`Business`）零感知本地测试请求轮询、自动爆头、爆头带/武器数值覆写或调试绘制等开发概念，不在产品域保留贯穿多层的多字段 `IDevSession`。
- **只经产品公开端口与装饰器接入**：
  - **本地会话进退**：`Dev/Runtime/LocalTest` 将 SO 配置转为标准 `LocalBattleRequest`，直接调用产品公开的 `IBattleLifecycle`（`BattleLauncher` / `BattleTerminator`）启动与退出，流程层不轮询 `TakeEnterRequest` / `TakeExitRequest`。
  - **输入与传输装饰**：自动爆头作为 `Cheats` 内的输入/瞄准装饰器接入公开输入端口；弱网作为 `IClientTransport` 装饰器在传输装配边界接入。
  - **表现开关与叠加层**：瞄准激光、伤害数字等显隐调节走表现层公开配置口；身位圆柱与爆头带可视化经视图公开的叠加层挂载点接入。
- **单一开发组合根与零静态可变状态**：`Dev/Runtime/Composition` 是唯一开发装配根，在引导期经单一生命周期钩子绑定，随客户端根 `Scope` 与对局 `Scope` 构造、注入并释放各自治模块；禁止 `TestModeRuntime.Current`、`DevRuntime.Kernel` 或运行期 `FindAnyObjectByType` 等静态可变单例与场景搜寻。

## 3. 参数配置、本地测试与测试房边界

- **配置职责三分**：
  - `DevLocalTestConfig`（SO）：只存本地测试的地图 ID、适配玩法规则及随机种子。
  - `DevLocalCheatConfig`（SO）：只存开发作弊初值（免死、无限弹药、假人冻结/无限血、自动爆头等）。
  - `DevHudPrefs`（本地偏好）：只存 DevHUD 默认展开段、位置、缩放与过滤词，不混入启动业务组件。
- **单向快照注入**：SO 仅作编辑态初始模板，在进入会话时求值一次转为明确的实例参数；运行中的确定性模拟与业务规则不读 SO 或静态开关。
- **本地测试与产品靶场分离**：靶场是正式产品地图和玩法规则，玩家靶场入口不依赖任何 Dev 配置或程序集；本地测试是开发启动/运行入口，可选靶场或正式玩法地图，用 `LoopbackSimulation` 内存队列模拟权威与预测双状态和解。
- **云端隐藏测试房（`sandbox`）分工**：需要在线验证时，由运行内开发命令经公开房间/登录端口请求创建 `sandbox` 隐藏房；服务端规则位变更（`/gm/rules`）与房间运维统一走外部 `scripts/deploy/gm.py`（经隧道访问，密钥只留环境变量），客户端与编辑器不持有云端 GM 密钥或 HTTP 管理面板。

## 4. 运行时自治模块契约

| 模块 | 职责与硬边界 |
|---|---|
| `LocalTest` | 读取本地测试/作弊配置并发起标准 `LocalBattleRequest`；维护进程内 `LoopbackSimulation`，退局释放双端状态与队列 |
| `Cheats` | 本地测试规则播种、沙箱客户端辅助及 `AutoHeadshot` 输入装饰；不在正常武器、命中或伤害代码内埋开发分支，联机服从服务端权威校验 |
| `WeakNet` | 独立 `LiteGame.Dev.WeakNet` 程序集；在 `IClientTransport` 边界按固定种子注入延迟/抖动/丢包/重复/乱序，关闭或释放即恢复原链路，本地无真实传输时显式提示不适用 |
| `NetDiag` | `ProtoSniffer` 从公开收发观测口只读采样并脱敏凭据；断线、重连、抑制自动重连动作经命令入口触发并留审计 |
| `Tuning` | `TunableRegistry` 按 `IDebugTunableProvider` 聚合可调项，严格区分「表现即时写口」与「本地开局判定快照」；联机禁止单改客户端预测判定，定档值须回写原表并走 `toolbox.py` 生成链 |
| `Replay` | 校验 `RoomRunRecord` 的构建、配置与地图身份后调用权威重放能力，不复制房间步进 |
| `Diagnostics` | 聚合公开 `IModuleStats`、帧耗时采样、最近日志、UI 只读诊断（见[UI运行时调试专项](../客户端/UI系统/UI运行时调试工具链专项设计.md)）及对局碰撞/爆头叠加绘制 |
| `Probes` | 仅在带 `-memloop` / `-inputmodal` 等命令行参数时挂载自动化探针，常规开发运行零开销 |

## 5. 动作、信任与生命周期隔离

- **按需命令化**：连续滑杆与即时表现试调直接调用模块公开写口，不逐帧刷审计；需要发现、权限校验、历史审计或 Undo/Redo 的离散操作注册到 `CommandBus`，F2 面板与 F3 控制台共享同一校验入口。产品页面开关仍只经 `UINavigationController`。
- **源码与发布隔离**：开发运行时源码统一收敛在 `Assets/LiteGame/Dev/Runtime/`（含 `WeakNet/`），不在 `Battle/` 或 `Business/` 下散放 `.asmref` 开发子目录。编译宏、程序集引用、热更候选白名单与 YooAsset 收集规则四道门禁同时隔离，确保正式包零 Dev 类型、零 SO 资产、零命令残留。
- **故障不反噬产品**：任一开发模块或 UI 投影异常须局部捕获并释放输入拦截租约与传输装饰，不阻塞产品主循环，也不把接线程序员错误静默吞成成功。

## 6. 三投影协作模型

<a id="7-统一内核与三投影"></a>

- **去中心化注入替代全能 DebugKernel**：`DevHUD`、`DevPanel`、`DevConsole` 由 `Dev/Runtime/Composition` 按各自职责注入所需的只读查询口、`TunableRegistry`、`LocalTest` 控制器或 `CommandBus`，不再设一个持有全部子系统引用的中转 `DebugKernel`。
- **拉取初值 + 事件驱动刷新**：投影首次打开通过公开只读接口直接读取不可变快照，可见期间按需低频采样或订阅 `EventBus` 已提交事实事件刷新，隐藏或释放后立即停止采样；不发事件请求数据，不泄露可变业务状态句柄。
- **控制台三件拆分**：`DevConsole` 拆分为 `ConsoleHost`（UI Toolkit 面板、滚动与焦点拦截租约）、`ConsoleParser`（纯 C# 词法解析，可独立单测）与 `ConsoleDispatcher`（命令、调参与只读诊断段路由），单类只负一责。

## 7. 验收与否决路线

- 验证编辑态修改 `DevLocalTestConfig` / `DevLocalCheatConfig`、启动直入与运行内 F2/F3 进退本地测试（覆盖靶场及正式玩法地图），并确认剔除 Dev 后产品靶场独立可用。
- 验证 F1 只读采样与导出、F2 快捷开关、F3 命令/调参派发、弱网固定种子复现与恢复、抓包脱敏、回放身份拒绝，以及正式构建零 Dev 残留。

| 否决路线 | 否决理由 | 重新考虑的条件 |
|---|---|---|
| 编辑器 Hub 维护 7 个运行态 `GM*Page`（与运行内 F1/F2/F3 并存，且单页混装本地测试、云端 GM、爆头烘焙导出与 FOV） | 双端重复维护同一套运行态 UI，迫使编辑器跨平面抓取运行态对象，并将离线烘焙与云端密钥混入客户端工程 | 出现运行内 UI Toolkit 面板无法承载的重型编辑器专属可视化分析器（届时仅作独立只读分析窗口，不复制常规开关与命令） |
| 产品域保留多字段 `IDevSession` 轮询开发开关 + 单一 `DebugKernel`/静态 `TestModeRuntime` 汇总全部开发状态 | 让产品业务与表现层反向耦合开发作弊细节，全能枢纽与静态可变单例破坏单一职责与作用域隔离 | 不再重新考虑；跨层扩展一律走产品公开端口、装饰器与 `Scope` 实例注入 |
