# GM 与调试线（GM 与调试工具分层 · 日志标签收敛）

> **定位**：GM/调试面的分层落地与日志标签收敛。

> **状态图例**（全目录统一）：`已完成（附验证证据）` / `进行中` / `未开始` / `阻塞（附原因）`。

## 章节索引

| 章 | 标题 |
|---:|---|
| 1 | DevHUD 的 UI Toolkit 渲染后端（文本桥） |
| 2 | DevHUD P0-A：段化/行色调/折叠/DevHotkey |
| 3 | DevHUD P0-A 剩余：过滤/JSON/Diag/Sink/拖动缩放/持久化 |
| 4 | DevHUD P0-B：性能/联机/Stats 读数 |
| 5 | 清 P0-B 遗留债：DevHUD 拆分 |
| 6 | 调试组件职责拆分（`DebugTuner` → `DevStartupConfig`） |
| 7 | 统一调试内核与运行期控制台（F12） |
| 8 | 开发页退役与开发控制台 UI Toolkit 化 |
| 9 | 测试房语义统一与普通房结算 |
| 10 | 测试路径收口：退役直连对局（Room-A / TestToken） |
| 11 | 常用调试面板（F11，UI Toolkit） |
| 12 | 通用调参注册表与编辑器「调试参数」页 |
| 13 | 运行期调参面（F12 tune + F11 白名单）与 scope 策略 |
| 14 | 产品参数定档（准心与视角 8 项） |
| 15 | 武器试验参数运行期调参（伤害/射速） |
| 16 | 弱网注入（传输层损伤 + HUD 可视化） |
| 17 | 调试内核收口（投影旁路修复 + R14 纪律守卫） |
| 18 | DevHUD 初始展开集（启动配置 + GM 重排） |
| 19 | 网络调试收口（会话断线/重连动作 + 模块 Stats 白名单） |
| 20 | 热键收口（F11/F12 → F2/F3，HUD 内部键顺延 F4–F9） |

---

## 第1章 DevHUD 的 UI Toolkit 渲染后端（文本桥）
<a id="ch1-devhud-的-ui-toolkit-渲染后端文本桥"></a>

<a id="ch1-devhud-的-ui-toolkit-渲染后端文本桥"></a>

> 2026-10-21。**状态：骨架完成（附冒烟证据）**——Unity 编译 0 错；Play 截图：中文可读、盖住 uGUI、`ui=ok`；IMGUI 回退保留。

范围：DevHUD 渲染从 IMGUI 切到 UI Toolkit（整段文本桥），先解决字体/层级/无资产三个前置问题；段化/折叠/过滤/JSON 导出仍归 P0-A 后续。

### 交付面

| 面 | 落点 |
| --- | --- |
| 宿主 | `Assets/LiteGame/DevTool/Hud/DevHudUiToolkitHost.cs`：运行时 `PanelSettings` + `UIDocument`，`sortingOrder=10000`，半透明底板 + Label + 滚轮滚动；三宏包裹 |
| 字体 | 系统 TTF → TextCore SDF（`FontAsset.CreateFontAsset(path, face, 90, 9, SDFAA, 1024, 1024)`）；Windows 候选 `msyh.ttc`/`simhei.ttf`/`simsun.ttc`，macOS PingFang，Linux Noto/文泉驿 |
| 接线 | `DevHUD.renderWithUiToolkit`（默认 true）、`hudTop`（默认 88）、`_ui` 创建/销毁/`Visible`/`Sync`；`OnGUI` 在后端存在时直接返回 |
| 回退 | 构造失败（无可用字体/初始化异常）→ `_ui=null` + `Log.Warning`，IMGUI 原路径继续；`renderWithUiToolkit=false` 可强制 IMGUI |

### 验证证据

| 项 | 结果 |
| --- | --- |
| Unity 编译 | 0 错 |
| Play 冒烟 | `ui=ok`；`[DevHUD-UI]` rootH=1080、panelH=980；截图：中英文读数清晰，面板盖在「开发」钮与结算页之上；合成 `WheelEvent`：下滚 `scrollY=72`、上滚回 `0`；`Visible=false→display None`、`true→Flex` |
| 字体 | `simhei.ttf` 创建的 TextCore face `family=SimHei`；`CreateFontAsset(family, style, 90)` 实测 face 不可用，已弃用 |
| 层级 | `PanelSettings.sortingOrder=10000` > 产品 canvas 最高 6000；结算页上可见（实测） |
| 回退 | 本轮字体存在，未触发构造失败路径；开关回退保留，无字体环境待补验 |

### 边界与未决

- **整段文本桥**（第9章已拆段）：一个 Label 渲染全部读数，尚无 per-line 色调、折叠、文本过滤、F6 JSON；归 P0-A 后续。
- **无主题资产**：内置控件无样式（滚动条不可见），当前只支持滚轮滚动；折叠/输入要自实现或引入 dev-only 主题资产。
- **字体依赖 OS**：Windows/macOS/Linux 候选链；无字体回退 IMGUI（中文由 IMGUI 动态字体保证）。
- **排序耦合**：`10000 > 6000` 是产品 UI 现状；新增更高排序 canvas 时需同步并回归。
- **启动开销**：创建 TextCore SDF（1024×1024）一次性开销未量化；P0-B 计入 HUD 自身开销。
- 无资产，release 由三宏剥离；未新增 UXML/USS/PanelSettings。

### 回滚

- `renderWithUiToolkit=false` 立即回 IMGUI；彻底回滚删 `Hud/DevHudUiToolkitHost.cs`、还原 `DevHUD.cs`（字段/`Start`/`OnGUI`/`Visible`/`LateUpdate`/`OnDestroy` 接线）、删 `hudTop`/`renderWithUiToolkit`；无资产/数据迁移。

---

## 第2章 DevHUD P0-A：段化/行色调/折叠/DevHotkey
<a id="ch2-devhud-p0-a段化行色调折叠devhotkey"></a>

<a id="ch2-devhud-p0-a段化行色调折叠devhotkey"></a>

> 2026-10-21。**状态：已完成（附验证证据）**——Unity 编译 0 错；Play：五段按 `IDevHudSection` 产出、行色调分级、段标题点击折叠、`DevHotkey` Input System 注入验证通过。

范围：按 [DevHUD 演进路线图 §5.5](../设计文档/测试与性能/DevHUD演进路线图.md) 的 P0-A 第一步，把“整段文本桥”拆成段件 + 行色调 + 折叠 + 热键后端；F6 JSON、过滤、`DiagTrace`/`LogSink` 段仍为 P0-A 剩余。

### 交付面

| 面 | 落点 |
| --- | --- |
| 模型 | `Hud/DevHudModel.cs`：`HudTone`、`HudLine`、`HudContext`、`IHudTextSink`、`IDevHudSection`、`DevHudSectionData`（宿主复用） |
| 段化 | `DevHUD`：`Awake` 注册五段（错误/联机诊断/性能/模块 Stats/Log Recent）；每段 `Append(sink, ctx)` 只产出行；段异常由宿主 try/catch 隔离 |
| 行色调 | UITK 后端每行一个 `Label`：白=正常、灰=次要、黄=警告、红=错误；性能 FPS<30 黄/<15 红、长帧>0 黄；日志按级别 |
| 折叠 | 段标题 `[-]/[+]` 点击（`PointerDownEvent`，普通 Label 不产生 `ClickEvent`）；折叠态仅本会话 |
| 热键 | `LiteClient/Adapters/Platform.Unity/Dev/DevHotkey.cs`：`ENABLE_INPUT_SYSTEM` 下走 `Keyboard.current[...]`，否则旧 `Input`；放平台适配层是因为 App 层禁 import InputSystem（R12），DevTool 仅引用该程序集 |
| 回退 | IMGUI 路径仍用 `_cache` 纯文本（无色调/折叠）；`renderWithUiToolkit=false` 或字体失败即回退 |

### 验证证据

| 项 | 结果 |
| --- | --- |
| Unity 编译 | 0 错（asmdef 新增 Input System 引用后） |
| 段结构 | Play：`contentChildren=6`（状态行 + 5 段）；无对局时联机段 `display=None`，错误段无数据隐藏 |
| 折叠 | 合成 `PointerDownEvent`（带 pointerId/button/position）：`[-] 性能 | Flex` → `[+] 性能 | None`；再点回 `[-] | Flex` |
| 行色调 | 采样：正常行 `RGBA(0.92,0.92,0.92)`、模块名 `RGBA(0.62,0.65,0.68)`、FSM Warning `RGBA(1,0.82,0.4)` |
| DevHotkey | `KeyboardState(Key.F1)` 注入 + `InputSystem.Update()` → `DevHotkey.Pressed(F1)=True` |
| 截图 | 五段标题、性能/联机/Stats/日志行分色；面板盖在游戏画面上 |

### 边界与未决

- **未做**：F6 JSON 导出、文本/tag 过滤、`DiagTrace`/`LogSink` 段、DPI/拖拽/持久化、折叠态记忆（均 P0-A 剩余）。
- **IMGUI 回退**：纯文本白字，无色调/折叠（回退仅保可用）。
- **折叠事件**：用 `PointerDownEvent` 而非 `ClickEvent`——普通 `Label` 不会自动产生 `ClickEvent`（那是 `Clickable` 的行为）。
- **输入后端**：Input System 路径在 `Keyboard.current == null` 时返回 false（New only 下不能回退旧 Input）；旧 Input 路径仅在 `ENABLE_INPUT_SYSTEM` 关闭时编译。
- **开销**：每行一个 Label（Stats 约 80 行）4Hz 更新，UI Toolkit 布局/文本开销尚未量化，归 P0-B“HUD 自身开销”。
- **体量**：`DevHUD.cs` 约 790 行（第10章后），段件已抽出但宿主仍持生命周期/stats 发现/日志过滤/性能采样/过滤/导出/持久化；P0-B 第一批按“发现 / 采样 / 渲染”再拆，避免继续膨胀。
- 无主题资产：标准控件仍无样式；自定义折叠/滚动已可用。

### 回滚

- 还原 `DevHUD.cs` 到“整段 `BuildText`”版本；删 `Hud/DevHudModel.cs`、`LiteClient/Adapters/Platform.Unity/Dev/DevHotkey.cs`；把 `DevHudUiToolkitHost.Render` 还原为 `SetText`；移除 DevTool 对 `LiteClient.Platform.Unity` 的引用（若仅为热键加）；无资产/数据迁移。

---

## 第3章 DevHUD P0-A 剩余：过滤/JSON/Diag/Sink/拖动缩放/持久化
<a id="ch3-devhud-p0-a-剩余过滤jsondiagsink拖动缩放持久化"></a>

<a id="ch3-devhud-p0-a-剩余过滤jsondiagsink拖动缩放持久化"></a>

> 2026-10-21。**状态：已完成（附验证证据）**——Unity 编译 0 错；L1 1819/1819 PASS；Play：七段、`@Fsm` 过滤、F6 JSON、拖动/缩放/重启恢复逐项验证。

范围：P0-A 收口（`DevHUD 演进路线图 §5.5` 的“P0-A 剩余”全部落地）：文本/`@tag` 过滤、F6 JSON、`DiagTrace` 段、日志 sink 状态段、拖动/缩放/持久化、sink 轮转测试。

### 交付面

| 面 | 落点 |
| --- | --- |
| 过滤 | F7 进入过滤模式；`DevHotkey` 文本输入（Input System `onTextInput` / 旧 `inputString`）；`@tag` OR + 文本 AND；Enter 应用、Esc 清除；过滤词持久化 |
| F6 JSON | `ExportJson`：`persistentDataPath/diagnostics/hud-<ts>.json`，schema `devhud/1`，含会话/后端/位置/过滤/七段逐行 `tone/tag/text`；手写转义 |
| DiagTrace 段 | 读 `DiagTrace.Recent` 最近 8 条 + `Total`；`Code` 含 `Fail` 红色；DevTool 新增 `LiteNet` 引用 |
| 日志 sink 段 | `StructuredLogInstaller.Current`（新增只读口）→ `Written/Dropped/LastError/CurrentPath`；掉日志黄、错误红 |
| 拖动/缩放 | 状态行 `PointerDown/Move/Up` 拖动面板（夹屏内）；`hudScale` 只缩放字号；`hudLeft/hudTop` 新字段 |
| 持久化 | `Hud/DevHudPrefs.cs`：宽度/字号/左/顶/缩放/级别/仅本局/过滤词/折叠段；EditorPrefs / PlayerPrefs |
| 测试 | `StructuredLogSinkTests` 新增“单文件上限→轮转且只留 maxFiles 件” |

### 验证证据

| 项 | 结果 |
| --- | --- |
| Unity 编译 | 0 错 |
| L1 | **1819/1819 PASS**（原 1818 + 轮转用例 1） |
| 段结构 | `错误 v=False`、`联机诊断 v=False`（无对局）、`性能 n=2`、`模块 Stats n=97`、`Log Recent n=10`、`DiagTrace n=3`、`日志 sink n=2` |
| 过滤 | 设 `@Fsm` 后 `Log Recent visible=True n=5 firstTag=Fsm`；文本输入路径 `@Fsm` → Enter 退出并写 `DevHUD.filter=@Fsm` |
| F6 JSON | 导出文件可 `json.load`：`schema=devhud/1`、`backend=uitk`、7 段；日志 sink 行 `written=74 dropped=0` |
| 拖动 | 状态行拖动 `8,88 → 48,118`；prefs `left=48 top=118` |
| 缩放 | `hudScale=1.5` → 行字号 18（12×1.5） |
| 重启恢复 | 停/启 Play 后 `left=48 top=118 scale=1.5 filter=@Fsm collapsed=1`；随后复位默认 `8/88/1/空` |
| 轮转 | `Sink_单文件达到上限_轮转并只保留上限文件数` PASS；L1 3 例 sink 全绿 |

### 边界与未决

- **tag 过滤是文本 token**（`@tag`，多个 OR），不是多选控件；需要控件时再评估主题资产。
- **过滤模式不暂停游戏**：输入字符同时进游戏按键（WASD 会动）；这是开发态取舍，暂不抢输入。
- **DPI 只缩放字号**（`hudScale`），不缩放布局/间距。
- **无主题**：标准控件仍无样式；折叠/拖动/滚动/过滤均为自实现。
- **输入后端**：文本输入只验证了 Input System 路径；旧 `inputString` 分支仅编译覆盖。
- **体量**：`DevHUD.cs` 约 790 行（宿主 + 段 + 过滤/导出/持久化），P0-B 第一批先按“发现 / 采样 / 渲染”拆分。

### 回滚

- 过滤/JSON：删 `_filter*` 字段与 `HandleFilterInput/ParseFilter/ApplyFilter/ExportJson/AppendJsonString`，`IHudTextSink` 去掉 `tag`，移除 `HudLine.Tag`；
- Diag/Sink：删 `AppendDiagTrace/AppendLogSink` 与两段注册，移除 `StructuredLogInstaller.Current` 与 DevTool 的 `LiteNet` 引用；
- 拖动/缩放/持久化：删 `Hud/DevHudPrefs.cs`、`hudLeft/hudScale`、宿主拖动回调与 `_collapsed`，还原 `Render` 签名；
- 测试：删轮转用例；无资产/数据迁移。

---

## 第4章 DevHUD P0-B：性能/联机/Stats 读数
<a id="ch4-devhud-p0-b性能联机stats-读数"></a>

<a id="ch4-devhud-p0-b性能联机stats-读数"></a>

> 2026-10-21。**状态：已完成（附验证证据）**——Unity 编译 0 错；L1 1819/1819 PASS；EditMode 4/4；Play：p50/p95/p99 + GC/Draw + HUD 耗时、回滚/输入领先、sparkline 格式化、Stats 排序/阈值逐项验证。

范围：按 ADR P0-B 段能力：帧统计升级、GC/Draw、HUD 自报耗时、联机 sparkline 与回滚/快照年龄、Stats 排序/阈值；同时把性能采样/网络历史/过滤抽成独立件。

### 交付面

| 面 | 落点 |
| --- | --- |
| 帧统计 | `Hud/DevHudPerfSampler.cs`：240 帧环 + 30 帧暖机跳过；p50/p95/p99/最差/长帧；HUD 自报 `HudBuildMs` |
| GC/Draw | `ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame")` / `(Render, "Draw Calls Count")`；invalid → `n/a` |
| 联机扩展 | `BattleDiagnostics.Snapshot` 增 `RollbackCount/DeferredRollbacks/InputLeadFrames/SnapshotAgeFrames`；`AppendExtendedCurrent` 三行（GM 页仍两行） |
| sparkline | `Hud/DevHudNetHistory.cs`：240 采样（60s@4Hz），RTT/丢包两行 + min/avg/max；换局 Reset |
| Stats | 名称排序；`StatsTone`：Error/Failed → 红，Dropped/Warning/Pending/Overflow/Rejected 非零 → 黄 |
| 过滤抽取 | `Hud/DevHudFilter.cs`：Raw/Needle/Tags/Matches/Apply 独立；DevHUD 只留输入态与持久化 |
| 缓存 | UITK 后端 `_cache` 懒构建（F2 才拼整串），IMGUI 回退仍每轮构建 |

### 验证证据

| 项 | 结果 |
| --- | --- |
| Unity 编译 | 0 错 |
| L1 | 1819/1819 PASS |
| EditMode | `BattleDiagnosticsEditModeTests` 4/4（含扩展快照字段、GM 两行口径不变） |
| Play：性能 | `FPS: 95 p50: 10.1 p95: 15.0 p99: 20.1 ms`；`最差: 24 ms 长帧: 0 GC: 16.8KB/帧 Draw: 139 Batches: 129 HUD: 1.18 ms`（不同帧负载下 0.5–1.2ms/轮） |
| Play：联机 | 本地对局：`回滚: 0（延后 0） 输入领先: 3 帧`；无 RTT 样本（本地进程内） |
| sparkline | 合成 30 采样：`RTT 60s +******#... min/avg/max 40/43/47ms`、`丢包 60s ... avg/max 4/25‰` |
| Stats | `_stats` 按名称排序（Audio/Clock.UI/Clock.World/...）；`StatsTone("QueuedDropped","3")=Warn`、`("DispatchErrors","1")=Error`、`("DispatchErrors","0")=Normal` |
| 暖机 | 跳过前 30 帧后不再被启动 9s 长帧支配 p50 |

### 边界与未决

- **对账**：GC/Draw 与 Unity Profiler 来自同一 `ProfilerRecorder` marker；**未做独立 Profiler 窗口抽样比对**，marker 名变化时显示 `n/a`。
- **HUD 开销**：0.5–1.2ms/轮（4Hz ≈0.13–0.30ms/帧；Stats 约 97 行，采样已降到 2Hz、4Hz 只复制缓存行）；高于 ADR 的 0.1ms/帧目标线，当前作为基线，P2 再降。
- **联机样本**：本地进程内对局无 RTT 样本，sparkline 用合成样本验证；真 KCP 对局待联测复核。
- **快照年龄**：本地/无快照时 `-1`，整段省略；在线快照才有值。
- **体量**：`DevHUD.cs` 820 行（第12章已拆为 455 行宿主 + 六个单责件）；拆分债已清。

### 回滚

- 删 `Hud/DevHudPerfSampler.cs`、`Hud/DevHudNetHistory.cs`、`Hud/DevHudFilter.cs`；`BattleDiagnostics` 回退两字段/两行；还原 `AppendPerf/AppendNet/AppendStats` 与 `_perf/_net` 字段；移除 `ProfilerRecorder` 依赖；无资产/数据迁移。

---

## 第5章 清 P0-B 遗留债：DevHUD 拆分
<a id="ch5-清-p0-b-遗留债devhud-拆分"></a>

<a id="ch5-清-p0-b-遗留债devhud-拆分"></a>

> 2026-10-21。**状态：已完成（附验证证据）**——Unity 编译 0 错；L1 1819/1819 PASS；EditMode 4/4；Play：七段读数、过滤、F6 JSON 在拆分后仍等价。

范围：清审计登记“`DevHUD.cs` 约 820 行、宿主多职责”，按“发现 / 采样 / 渲染 / 导出”拆件，宿主只留生命周期、输入、持久化与编排。

### 交付面

| 件 | 行数量级 | 职责 |
| --- | --- | --- |
| `DevHUD.cs` | 455 | 生命周期、热键/过滤输入、Prefs、Toast、IMGUI 回退、编排 |
| `Hud/DevHudSectionSet.cs` | ~400 | 七段构建（Errors/Net/Perf/Stats/Log/Diag/LogSink）+ Stats 2Hz 缓存 |
| `Hud/DevHudStatsDiscovery.cs` | ~60 | 容器 + 场景组件 Stats 发现、去重、剔除、排序 |
| `Hud/DevHudFilter.cs` | ~90 | 过滤词解析/匹配/原地裁剪 |
| `Hud/DevHudPerfSampler.cs` | ~120 | 帧环/分位/ProfilerRecorder/HUD 耗时 |
| `Hud/DevHudNetHistory.cs` | ~90 | 60s RTT/丢包环 + sparkline |
| `Hud/DevHudJsonExporter.cs` | ~130 | F6 JSON（schema devhud/1、转义、落盘） |
| `Hud/DevHudUiToolkitHost.cs` | 392 | UI Toolkit 宿主（未改） |

### 验证证据

| 项 | 结果 |
| --- | --- |
| Unity 编译 | 0 错 |
| L1 | 1819/1819 PASS |
| EditMode | `BattleDiagnosticsEditModeTests` 4/4（重启编辑器后复跑） |
| Play（拆分后） | `data=7`；性能段 2 行（p50/p95/p99、GC/Draw/Batches、HUD）；`@Fsm` → Log 6 行 tag=Fsm；F6 JSON 7 段、filter 空、left/top=8/88 |
| 重启恢复 | 拆分不影响 Prefs/折叠/过滤/位置恢复 |

### 边界与未决

- `DevHudSectionSet.cs` ~400 行仍是“段构建”单责；若段继续增加（世界/回放），再按 Stats/Net/Perf 拆子构建器。
- `DevHUD.cs` 455 行 >400，但已只持宿主职责；不再按“多职责”登记。
- 拆分后 HUD 自身耗时仍在 0.5–1.2ms/轮（Stats 97 行、4Hz）；P2 再优化。
- 无资产/场景改动；仅新增 `Hud/*.cs`（.meta 由 Unity 生成）。

### 回滚

- 还原 `DevHUD.cs` 到拆分前版本（含段构建/导出），删 `Hud/DevHudSectionSet.cs`、`DevHudStatsDiscovery.cs`、`DevHudFilter.cs`、`DevHudJsonExporter.cs`；保留 perf/net/host 件；无资产/数据迁移。

---

<a id="ch5-debug-component-split"></a>

---

## 第6章 调试组件职责拆分（`DebugTuner` → `DevStartupConfig`）
<a id="ch6-调试组件职责拆分debugtuner-→-devstartupconfig"></a>

> 2026-10-22。**状态：已完成（附验证证据）**——Unity 编译 0 错；L1 1819/1819 PASS；EditMode 2/2（工作台资产守卫）+ 13/13（激光回归）。

范围：清审计登记的“`DebugTuner` 单件混合启动配置 / 运行态时钟 / 开发页与工作台生命周期 / GM 命令注册”。拆分后：

| 件 | 职责 |
|---|---|
| `App/Debug/DevStartupConfig.cs` | 启动落点开关（`UseLocalServer` / `DirectToTraining` / `WorkbenchMode` / `DevMenu`）+ 测试模式启动初值 + `ApplySnapshotOrDefaults` + 静态镜像；无服务引用 |
| `App/Debug/DebugRuntimeTuner.cs` | 世界时钟 / UI 时钟 / 事件 StrictMode 连续旋钮 + `Inject` + GM「重置时钟」命令注册 |
| `App/Debug/DevMenuLauncher.cs` | 开发页 `DevMenuUI` 生成、工作台场景 `UiWorkbench` 加性加载/卸载、工作台请求桥与路径常量 |

- **改名保 GUID**：`Assets/LiteGame/App/Debug/DebugTuner.cs` 经 unity-pipeline `rename_asset` → `DevStartupConfig.cs`（GUID `bdd7002c…` 不变），Boot 场景原组件引用保持；同 GameObject 新增 `DebugRuntimeTuner` / `DevMenuLauncher` 两件（pipeline `attach_script`），场景已保存。
- **代码消费者同步**：`GameEntry` 改注入 `DebugRuntimeTuner`；`ProcedureMain` / `ProcedureMatch` / `DevMenuPanel` / `UIWorkbenchDriver` / `GmTestModePage` / `GmClockCommands` / 测试守卫全部改新类型。
- **行为保持**：Boot 序列化值保持 `UseLocalServer=1`、`DirectToTraining=1`、`DevMenu=1`、`WorkbenchMode=0`；时钟默认 `Scale=1`、不暂停、`StrictMode=1`。
- **门禁边界**：本次仅 `Assets/LiteGame` 客户端侧，不触共享源集/BuildHash。Play 冒烟：`DevMenuLauncher` 已开出开发页；首轮启动被工作区既有的 `Assets/ShareResource/SampleContent` 缺失拦住，随后按用户裁决退役样例①（见[资源与工具链线 ch33](资源与工具链线.md#ch16-sample-content-retire)），复跑 Boot Play 启动通过（`entry-assets ok checked=1`、配置 12 表装载、UI 大厅页打开）。

---

## 第7章 统一调试内核与运行期控制台（F12）
<a id="ch7-统一调试内核与运行期控制台f12"></a>

<a id="ch7-统一调试内核与运行期控制台f12"></a>

> 2026-10-22。**状态：已完成（附验证证据）**——Unity 编译 0 错；EditMode 16/16；L1 1819/1819；Doc 0 violation；Play 已走真实 Input System 路径验证 F12 控制台、输入拦截、HUD 六段与编辑器命令页。

范围：执行[《GM 与调试工具分层专项设计》§7](../设计文档/架构/GM与调试工具分层专项设计.md#7-统一内核与三投影)的“统一内核 + 三投影”最小闭环——内核（读模型/动作/发现）、编辑器投影收口、DevHUD 收口、运行期文本控制台。**不新增 UI 调试面板**；F8 仍归[《UI 运行时调试工具链专项设计》](../设计文档/客户端/UI系统/UI运行时调试工具链专项设计.md)的目标入口。

### 交付面

| 件 | 职责 |
|---|---|
| `Assets/LiteGame/App/Debug/DebugKernel.cs` | 读模型（Stats/Log/Diag/Battle/LogSink）、动作（命令执行/审计/撤销/选项/请求桥/输入拦截租约）、发现（命令/读段）；实例装配注入，dev 三宏 |
| `Assets/LiteGame/App/Debug/DebugStatsDiscovery.cs` | 从 DevTool 迁入内核：容器 + 场景组件 Stats 合并/排序/剔除 |
| `Assets/LiteGame/App/Debug/DebugConsoleCommand.cs` | 控制台命令行纯词法解析（EditMode 可直测） |
| `Assets/LiteGame/App/Bootstrap/ContainerModule.cs`、`App/GameEntry.cs` | 装配期注册内核；`GameEntry.DebugKernel` 只读访问器（与 `Stats` 同口径） |
| `Assets/LiteClient/Adapters/Platform.Unity/Dev/DevHotkey.cs` | 新增 F12；文本输入改为 owner 所有权（HUD 过滤 / 控制台互斥） |
| `Assets/LiteGame/DevTool/DevHUD.cs`、`Hud/DevHudSectionSet.cs` | 延迟绑定内核；六段读数改走内核；场景加载重建/每轮剔除由内核承担；HUD 仍只读 |
| `Assets/LiteGame/DevTool/DebugConsole.cs` | F12 运行期控制台：IMGUI、200 行输出、输入拦截、命令派发、异常隔离 |
| `Assets/LiteGame/Editor/Gm/GmCommandsPage.cs`、`GmNetDiagPage.cs` | 编辑器投影改消费内核；页内删除 `CommandBus`/反射执行 |
| `Assets/Tests/EditMode/DebugKernelEditModeTests.cs` | 内核/解析器 16 例（发现、执行、审计、选项、请求桥、无对局、读段、解析） |
| `scripts/gate/unity-tests.py` | Unity 测试门禁包装：`run_tests` 失败时 CLI 仍 exit 0，必须解析 `Summary.Failed` |
| `Docs/项目说明/13-调试手册.md`、`14-客户端开发能力地图.md` | 增补 F12 控制台、内核读段、F8 目标入口边界与已知不足 |

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `unity command recompile` → 0 错 |
| EditMode | `DebugKernelEditModeTests` 16/16 PASS（含带参命令拒绝、未知命令、选项/请求桥、解析器） |
| L1 | `test.py --suite L1 --profile PullRequest` → **1819/1819 PASS** |
| Doc | `test.py --suite Doc` → 0 violation / 0 warning |
| Play：控制台开合 | 真实 Input System 事件：F12 开/关；释放按键后 F8 不再打开控制台（F8 保留给 UI 运行时调试目标） |
| Play：命令 | 键入 `help`（16 行）、`commands`（5 条 GM 命令）、`options`（9 项）、`option InfiniteAmmo on`（回读 True，随后 off）、`run GmResetClockCommand`（OK：时钟已重置）、`audit 4`（#1 OK）、`stats`/`log 3`/`battle` 均有输出 |
| Play：输入拦截 | 控制台打开时 `BlockerCount 1→2`、租约非空；关闭后回 1、`_textOwned=false` |
| Play：HUD | HUD 内核非空；段读数 `Stats=97 行`、`Log Recent=10`、`Perf=2`、`日志 sink=2`；无对局时联机/DiagTrace 段隐藏 |
| Play：编辑器页 | 反射调用 `GmCommandsPage.RefreshCommands` → `cmds=5 audit=1`；`GmNetDiagPage` 改读 `kernel.DescribeBattle()` |
| 红测 | 先落签名骨架 + 16 用例，`evidence/red.json` 记录 16/16 `NotImplementedException`；实现后同用例转绿 |

### 边界与未决

- **F8/F12 分工**：F8 是 UI 运行时调试面板的目标入口（未落地），本批控制台改用 **F12**，不抢占；后续 UI 面板/通用控制台外壳归 T1 决策点。
- **IL2CPP 反射**：控制台对发现命令的 `Activator` + `MakeGenericMethod` 在编辑器 Play 已过；开发包 IL2CPP 出包未实测（本轮不出包），AOT 下可能不可用。内置命令/读数不依赖反射；若真机不可用，控制台应明确提示“需编辑器执行”，内核接口不变。
- **编辑器测试模式页**仍直接调 `TestModeOptions`/`TestModeRuntime`：它们是内核动作模型的静态写点，且页面需在未进 Play 时显示启动项；不视为第二套实现。
- **工作流配置**：为让 Unity 测试失败可见，`.workflow/config.json` 追加了 `debug-kernel-editmode`（`scripts/gate/unity-tests.py`）；同仓另一个进行中的运行后续 verify 会多跑这一项。
- **UI 调试面文档**：`Docs/设计文档/测试与性能/开发包UI调试面专项设计.md` 改为归档重定向指针，现行权威是 `UI运行时调试工具链专项设计`；未复制第二套设计。

### 回滚

- 删除 `DebugKernel.cs`/`DebugStatsDiscovery.cs`/`DebugConsoleCommand.cs`/`DebugConsole.cs`，还原 `ContainerModule`/`GameEntry`/`DevHotkey`/`DevHUD`/`DevHudSectionSet`/两个 GM 页；旧 `DevHudStatsDiscovery.cs` 由 git 恢复。
- 无资产/数据迁移；内核与控制台可分别撤回（先撤控制台不影响编辑器/HUD 收口）。

---

## 第8章 开发页退役与开发控制台 UI Toolkit 化
<a id="ch8-开发页退役与开发控制台-ui-toolkit-化"></a>

<a id="ch8-开发页退役与开发控制台-ui-toolkit-化"></a>

> 2026-10-23。**状态：已完成（附验证证据）**——代码/退役/离线门禁/最终 Play 实测均完成；Unity 编辑器期间曾被并行会话的 PlayMode/TestRunner 状态短暂卡住，恢复后补跑了最终复编译与全宽截图。

范围：用户裁决“开发页直接退役，相关功能接到开发控制台；纯命令；开发控制台改走 UI Toolkit”。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/DevTool/DevMenuPanel.cs`、`DevMenuUI.prefab`、`Assets/LiteGame/App/Debug/DevMenuLauncher.cs` | **删除**（含 `.meta`，经 unity-pipeline `delete_asset`） |
| `Assets/LiteGame/App/Debug/DevStartupConfig.cs` | 删除 `DevMenu` 字段、`DevMenuEnabled` 静态镜像与发布行；保留启动落点/测试模式初值 |
| `Assets/Scenes/Boot.unity` | `DevMenuLauncher` 组件经 pipeline 移除；`DevMenu` 序列化字段清除（重存后 14 行删除） |
| `Assets/LiteGame/App/Procedure/ProcedureMain.cs` | `TakeEnterRequest` 消费点单点调用 `ApplySnapshotOrDefaults`；直入块不再预应用 |
| `Assets/LiteGame/Editor/Gm/GmTestModePage.cs` | 「进入测试模式」只发请求，快照统一由消费点落值 |
| `Assets/LiteGame/DevTool/DebugConsole.cs` | 删 `OnGUI`/`GUIStyle`；UI Toolkit 宿主渲染；保留 `DevHotkey` 输入与 `DebugKernel` 命令面 |
| `Assets/LiteGame/DevTool/DebugConsoleUiToolkitHost.cs` | 新增：运行时 `PanelSettings`（`sortingOrder=10100`）+ 内联样式 + 系统 SDF 字体；输出行/输入行/滚轮滚动 |
| `Assets/LiteGame/DevTool/DevUiToolkitFont.cs` | 新增：DevHUD 与控制台共用的系统 SDF 字体候选链 |
| `Assets/LiteGame/DevTool/Hud/DevHudUiToolkitHost.cs` | 字体创建改走共享单源，删除重复候选链 |
| `Assets/Tests/EditMode/UiPreviewEditModeTests.cs` | 新增 `开发页_已退役`（字段/类型/预制体三面断言）；工作台守卫去掉 `DevMenuLauncher` 依赖 |

### 能力映射（纯命令）

| 原开发页 | 控制台 |
|---|---|
| 测试模式（训练场） | `request enter`（`ProcedureMain` 消费时套 `DevStartupConfig` 快照） |
| 直连对局（真 KCP/本机服） | `request direct` |
| 关闭 | `F12` / `Esc` |
| 形态/状态读数 | `options` / `battle` / `stats` |

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | 首次改造后 `unity command recompile` → 0 错；最终 Play 实际运行宽度修复后的代码，`recompile_status` = `up_to_date`、`compilationFailed=false` |
| 离线编译校验 | 三个控制台文件（`DebugConsole` / `DebugConsoleUiToolkitHost` / `DevUiToolkitFont`）用 Unity 2022.3 Roslyn 引用集单独编译 → 0 错（含宽度修复与调试名） |
| EditMode | `UiPreviewEditModeTests` 6/6 PASS（含 `开发页_已退役`）；`DebugKernelEditModeTests` 16/16 PASS |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1819/1819 PASS** |
| Play：UI Toolkit | 真实 Input System：F12 开面板；`[DebugConsole-UI]` 在场，`panelSettings.sortingOrder=10100`；`help` 输出正常 |
| Play：全宽布局 | 运行时探针：`Screen=1920x1080`，panel `layout/world = 1920x486`、`style.width=1920px`、`bg=RGBA(0,0,0,0.82)`；截图 `AgentScripts/Artifacts/dev-console-uitoolkit-final.png`（1280×720）与 `dev-console-uitoolkit-native.png`（1920×1080） |
| Play：功能链 | 键入 `request enter` → 输出“已请求进入测试模式”，`TestModeRuntime.Active=True`、`Hud_Battle` 在场、场景 `Boot,BattleRig,TrainingGround` |
| Play：启动快照 | `request enter` 后在控制台执行 `options`：`NoDeath = 关`（Boot 序列化 0）、`LaserSight = 开`（Boot 序列化 1）——证明快照由 `ProcedureMain` 消费点落值，而非沿用旧运行时值 |

### 边界

- 控制台 UI Toolkit 面板位于产品 uGUI Overlay 之下：全屏产品页（设置等）打开时会盖住底部面板，命令仍可执行；已在设计文档与调试手册登记。
- 无资产/数据迁移；退役面可从 git 还原三个文件与 Boot 场景两处序列化内容。

---

## 第9章 测试房语义统一与普通房结算
<a id="ch9-测试房语义统一与普通房结算"></a>

<a id="ch9-测试房语义统一与普通房结算"></a>

> 2026-10-23。**状态：进行中**——代码/客户端门禁完成；云侧配置尚未上传重启，GM 页实际建房需在云环境手测（本机无 Meta 登录/口令，不伪造结论）。

范围：用户裁决“普通房验结算、`sandbox` 显式建测试房；测试房由开发者选图；统一测试模式/测试房相关语义”。

### 交付面

| 件 | 变更 |
|---|---|
| `deploy/roomserver.windows.json` | `default_template` 由 `sandbox` 改为 `standard`（普通房恢复结算）；`rooms.sandbox` 保留为云端测试房模板 |
| `Assets/LiteGame/App/Meta/MetaEntryService.cs` | 新增 `TestRoomTemplate = "sandbox"` 与显式 `CreateRoomAsync(mapId, expectedPlayers, template, gmKey)` 重载；普通建房空模板/口令归一为 null（请求体与旧行为一致） |
| `Assets/LiteGame/App/Bootstrap/ContainerModule.cs` | 注册 `MetaEntryService` 供编辑器 GM 页取件（主消费者仍是 `MetaBridge`） |
| `Assets/LiteGame/Editor/Gm/GmTestModePage.cs` | 页标题改“本地测试模式”；新增「云端测试房（sandbox）」块：地图下拉（`tbmap` 全行）+「创建并进入云端测试房」；成功后房号回填 GM 规则区；GM 规则块仅对云端测试房 |
| `Assets/LiteGame/DevTool/DebugConsole.cs`、`TestModeRuntime.cs`、`DevStartupConfig.cs` 等 | 术语统一：`request enter`/GM 按钮 = 本地测试模式（Room-Test）；云端测试房 = sandbox 隐藏房；直连对局 = 本地 Room-A |
| `scripts/gate/toolchain.json` | GM 页标题改「本地测试模式」、摘要补云端测试房创建/选图 |

### 语义口径（现行）

| 名称 | 形态 | 结算 | 入口 |
|---|---|---|---|
| **本地测试模式** | 本进程内本地服 `Room-Test` | 不产结算 | F12 `request enter` / GM 页按钮 / `DirectToTraining` |
| **云端测试房** | 云端隐藏房 `template=sandbox`，真 KCP | 不产结算 | GM 页选图 → 创建并进入（开发者专属） |
| **普通房** | 云端可见房 `default_template=standard` | **会结算** | 大厅选图/人数 → 创建房间 |
| **直连对局** | 本地 `Room-A`，真 KCP（无 Meta） | 视本地服配置 | F12 `request direct` |

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `recompile_status` → completed / 0 错 |
| EditMode | `MetaEntryEditModeTests` **17/17 PASS**（新增「显式模板建房_不依赖部署注入_携带地图与口令」；原“未配置请求体不变”回归通过） |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1819/1819 PASS**（并行 UI 会话夹具清理后复跑通过） |
| Play：数据面 | 真实 Play 探针：`tbmap rows=2`（地图下拉可用）、`MetaEntryService=in-container`、`IsConfigured=True`、未登录时创建按钮按空态禁用 |
| Play：建房 | 待云环境手测（需 Meta 登录 + `room.gmkey`；本机未登录，不伪造结论） |
| Doc | `doc-lint.py` → 0 violation / 0 warning |

### 边界与待办

- **云上配置未发布**：仓库已改 `default=standard`，但云上实例仍按旧 `default=sandbox` 运行；需在用户明确授权后上传 `deploy/roomserver.windows.json` 并重启 `LiteGame-Room`，横幅变为 `default=standard` 才生效。
- 云端测试房每次加入都要求 `template=sandbox` + `room.gmkey`；测试者包不带口令 ⇒ 测试者不能创建/加入云端测试房，日常联机走普通房。
- `sandbox` 永不自然结束且不产结算；测试房用完需 GM abort / 离线清理，`max_rooms=8`。

---

## 第10章 测试路径收口：退役直连对局（Room-A / TestToken）
<a id="ch10-测试路径收口退役直连对局room-a-testtoken"></a>

<a id="ch10-测试路径收口退役直连对局room-a-testtoken"></a>

> 2026-10-23。**状态：已完成（附验证证据）**——直连入口/TestToken/UseLocalServer 已删除；本地测试模式 Play 已复验。本地全链需起 Meta/Mongo，本批未执行。

范围：用户裁决“退役 `request direct` 和 `TestToken` 直连链，只留本地测试模式（进程内）、本地全链（Meta+Room）、云端普通房/测试房”。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/DevTool/DebugConsole.cs` | 删除 `request direct` 帮助/派发/usage；`request` 只接受 `enter/exit/teleport` |
| `Assets/LiteGame/App/Debug/DebugKernel.cs` | 删除 `RequestDirect()` |
| `Assets/LiteGame/App/Debug/TestModeRuntime.cs` | 删除 `_directRequested` / `RequestDirect` / `TakeDirectRequest` |
| `Assets/LiteGame/App/Procedure/ProcedureMain.cs` | 删除 `TakeDirectRequest` 消费块；启动落点不再有“本地服务器→大厅”分支 |
| `Assets/LiteGame/App/Procedure/ProcedureMatch.cs` | 删除 `Room-A`/`TestToken`；免票据入口只允许 `testRoom:true`（进程内 Room-Test，空 token）；非 Meta 的非测试进房显式失败；`CreateTransportForFactory` 只把 `testRoom` 映射到 `LocalServerTransport`，其余一律真 KCP |
| `Assets/LiteGame/App/Debug/DevStartupConfig.cs` + `Boot.unity` | 删除 `UseLocalServer` 字段/静态镜像/发布行与场景序列化值（直连链的进程内回退随之退役） |
| `Assets/Tests/EditMode/DebugKernelEditModeTests.cs` | 删除 `TakeDirectRequest` 夹具清理 |
| 文档 | 07 把直连路径 B 标记退役、本地全链改为 B；09/12/13/01/README/代码地图/修改指南同步；审计登记追加退役条目 |

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `recompile_status` → completed / 0 错 |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1819/1819 PASS** |
| DebugKernel EditMode | **17/17 PASS**（含新增 `直连测试身份_已退役` 守卫） |
| Play：本地测试模式 | F12 → `request enter` → `TestModeRuntime.Active=True`、`Hud_Battle` 在场、场景 `Boot,BattleRig,TrainingGround`（空 token 的进程内 Room-Test 进房正常） |
| Play：本地全链 | 未执行（需 `local-chain.py` 起 Meta/Mongo/Room 并登录） |
| Doc | `doc-lint.py` → 0 violation / 0 warning |

### 边界

- 本地测试模式仍使用 `TestHost/TestPort` 作为**占位端点**（`LocalServerTransport` 不建 Socket），token 传空字符串；服务端 token 非空校验不适用于进程内形态。
- 本地真 KCP 只走 Meta 票据（本地全链/云端）；服务端带票据门禁后不会再接受测试身份。
- `Boot.unity` 的 `DirectToTraining` 保持不变；`UseLocalServer` 序列化值已清除。

---

## 第11章 常用调试面板（F11，UI Toolkit）
<a id="ch11-常用调试面板f11ui-toolkit"></a>

<a id="ch11-常用调试面板f11ui-toolkit"></a>

> 2026-10-23。**状态：已完成（附验证证据）**——用户裁决“控制台交互麻烦，只把常用调试项放到面板”；本批不建通用调参 schema。

范围：新增 F11 常用调试面板，动作与即时开关全部经 `DebugKernel`；任意命令仍走 F12 控制台。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/DevTool/DebugPanel.cs` | 新增：F11 自创建覆盖件；本地测试模式进入/退出/传送 + `TestModeOptions` Live 开关；输入拦截 `debug.panel`；内核延迟绑定；release 三宏剥离 |
| `Assets/LiteGame/DevTool/DebugPanelUiToolkitHost.cs` | 新增：UI Toolkit 顶部右侧面板；运行时 `PanelSettings`（`sortingOrder=10200`）+ 内联样式；选项行短名 + 完整说明 tooltip；无 ThemeStyleSheet 依赖 |
| `Assets/LiteClient/Adapters/Platform.Unity/Dev/DevHotkey.cs` | 新增 F11（Input System 与旧 Input 两路映射） |
| 文档 | 13 手册 §1.1/§2.8、14 能力地图、GM 分层设计 §5/§7、01/README、代码地图同步 |

### 设计口径

- **只放常用项**：面板动作=本地测试模式进入/退出/传送到准心；开关=`TestModeOptions` 的 `Live` 组（不展示 Startup 项，进房初值仍在 `DevStartupConfig`）。
- **单一内核**：按钮点击 → `DebugKernel.Request*` / `TrySetOption`；不直调业务服务、不另拼读数。
- **无通用 schema**：选项列表来自 `TestModeOptions.All`；无需新增调参注册表；F12 仍负责任意命令/带参命令的发现与专面板提示。

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `recompile_status` → completed / 0 错 |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1819/1819 PASS** |
| DebugKernel EditMode | **17/17 PASS**（含直连退役守卫） |
| Play：F11 | 真实 Input System F11 打开；`[DebugPanel-UI]` 在场；按钮数 9（3 动作 + 6 个 Live 开关） |
| Play：开关联动 | UI Toolkit `Clickable.Invoke` 点击「无限子弹」：`InfiniteAmmo 0 → 1`，再次点击恢复 0；状态行显示 `本地测试模式：关 · 即时开关走本进程` |
| 截图 | `AgentScripts/Artifacts/debug-panel.png`（顶部右侧面板；选项短名不重叠） |
| 未做 | OS 级鼠标坐标注入在 Editor 未命中（InputSystem→UI Toolkit 坐标偏移）；真机/Player 的可点性归运行期验证；本地测试模式 Play 另见第17章 |

### 边界

- 面板只做常用动作/即时开关；不带参命令、云侧测试房创建仍在 GM 页/F12；F8 UI 运行时调试面仍是独立目标。
- 面板与 DevHUD/控制台共用 UI Toolkit 运行时面板与字体单源；未引入 dev-only ThemeStyleSheet，因此不用标准 Toggle/ScrollView 控件。

---

## 第12章 通用调参注册表与编辑器「调试参数」页
<a id="ch12-通用调参注册表与编辑器调试参数页"></a>

<a id="ch12-通用调参注册表与编辑器调试参数页"></a>

> 2026-10-23。**状态：已完成（附验证证据）**——用户裁决“抽通用注册表；编辑器面板”；本批把现有手写调参块迁入描述驱动页面。

范围：`DebugTunable` 描述 + `IDebugTunableProvider` 发现（容器 + 场景）+ `DebugKernel.Tunables/TrySetTunable/ResetTunable` + Hub 第七页「调试参数」；迁移爆头区/持枪幅度/准心/视角灵敏度/时间事件。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/App/Debug/DebugTunable.cs` | 描述符（Id/Group/Label/Kind/Scope/Default/Min/Max/Get/Set/Reset）+ provider 接口 |
| `Assets/LiteGame/App/Debug/DebugTunableDiscovery.cs` | 容器 + 场景 provider 合并、Id 去重、Group/Label 排序、销毁件剪枝 |
| `Assets/LiteGame/App/Debug/FeatureDebugTunables.cs` | 静态功能 provider：爆头/持枪/准心/视角；默认值来自烘焙/表/机制常量 |
| `Assets/LiteGame/App/Debug/DebugRuntimeTuner.cs` | 实现 provider：时间同步/世界倍率/暂停/UI 暂停/事件严格模式 |
| `Assets/LiteGame/App/Debug/DebugKernel.cs` | 新增 `Tunables` / `RebuildTunables` / `PruneTunables` / `TrySetTunable` / `ResetTunable`；读段 `tunables` |
| `Assets/LiteGame/App/Bootstrap/ContainerModule.cs` | 注入 `FeatureDebugTunables` 到内核 |
| `Assets/LiteGame/Editor/Gm/GmDebugTunablesPage.cs` | 新 GM 页：分组/过滤/开关/滑杆/复位/scope 标记；默认值来自描述 |
| `Assets/LiteGame/Editor/Gm/GmTestModePage.cs` | 移除已迁移的爆头/持枪/准心/视角滑杆；保留爆头导出与 FOV 编辑器独占块 |
| `Assets/LiteGame/Editor/Toolchain/EditorToolHandlers.cs`、`scripts/gate/toolchain.json` | 注册 `debug.tunables` 页（第七页） |
| 文档 | 13 手册 §3.4、GM 分层设计 §4/§7、14 能力地图、工具索引同步 |

### 迁移口径

- **爆头区/持枪幅度/准心/视角灵敏度与 ADS 收敛/时间事件** → 「调试参数」页；`Reset` 清除覆写回源值。
- **保留本地测试模式页**：爆头区导出 `HeadBake.g.cs`（编辑器独占动作）、FOV 试调（场景 rig 值）。
- 连续/开关参数直调 provider setter；不强制命令化（不刷审计）。`Product` scope 目前无条目，供未来转正参数使用。

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `recompile_status` → completed / 0 错 |
| DebugKernel EditMode | **18/18 PASS**（新增 `调参发现_按描述读写与复位`） |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1819/1819 PASS** |
| Play：注册表 | 真实 Play 探针：**16 项**（准心 6/时间事件 5/爆头 2/视角 2/持枪 1）；`time.world-scale` set 0.5 → reset 成功 |
| Play：编辑器页 | Hub 选中「调试参数」页，显示 provider 自动发现说明、过滤、准心参数分组与滑杆行；截图 `AgentScripts/Artifacts/tunables-hub.png` |
| Doc | `doc-lint.py` → 0 violation / 0 warning |

### 边界

- 默认值单源在功能 provider（烘焙/表/机制常量）；页面不写字面量默认值。
- 参数只在本机运行时覆写，不落盘、不进摘要；release 三宏剥离。
- FOV/爆头导出仍留本地测试模式页（编辑器独占/场景值），不强行塞进通用调参模型。

---

## 第13章 运行期调参面（F12 tune + F11 白名单）与 scope 策略
<a id="ch13-运行期调参面f12-tune-+-f11-白名单与-scope-策略"></a>

<a id="ch13-运行期调参面f12-tune-+-f11-白名单与-scope-策略"></a>

> 2026-10-23。**状态：已完成（附验证证据）**——F12 `tune` 全量可调；F11 只放 `RuntimeVisible` 白名单；Product 默认不进运行期。

范围：把第19章的调参注册表接到运行期；不新增注册表/不复制默认值。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/App/Debug/DebugTunable.cs` | 增 `Tags`、`Decimals`、`RuntimeVisible`；`Scope` 作为可见性/写入策略 |
| `Assets/LiteGame/App/Debug/DebugTunableText.cs` | Bool/Float 文本格式与解析单源（InvariantCulture） |
| `Assets/LiteGame/App/Debug/DebugTunableDiscovery.cs` | 范围/默认值/Bool 0..1/重复 Id 校验；`Decimals` 夹取 |
| `Assets/LiteGame/App/Debug/DebugKernel.cs` | `RuntimeTunables`（白名单 ∩ 非 Product）；`PruneStats` 连带剪枝 |
| `Assets/LiteGame/DevTool/DebugConsole.cs` | `tune` / `tune list [scope]` / `tune <id> [value|reset]` / `tune resetall` |
| `Assets/LiteGame/DevTool/DebugPanel.cs`、`DebugPanelUiToolkitHost.cs` | F11「快捷调参」区：自定义滑杆/开关/复位；只读 `RuntimeTunables` |
| 参数标记 | 6 项运行期白名单：世界时间倍率/世界暂停/爆头线下沿/持枪跟随强度/准心静态满张/视角灵敏度 |
| 文档 | 13 手册 §2.7/§2.8/§3.4、14 能力地图、GM 分层设计 §5/§7 |

### scope 策略（现行）

| scope | 编辑器页 | F11 | F12 tune | 持久化/摘要 |
|---|---|---|---|---|
| Sandbox | ✅ | 需 `RuntimeVisible` | ✅ | 否/否 |
| Presentation | ✅ | 需 `RuntimeVisible` | ✅ | 否/否 |
| Product | ✅（警告） | ❌ | 显式 `tune list product` 可看 | 否（定档后迁表/配置） |

### 参数规模管理（约定）

- Id：`group.item`（如 `head.line`、`crosshair.static`）；Group 分组、Tags 检索。
- 功能各自 `IDebugTunableProvider`，不维护中央手写清单；重复 Id 由 discovery 告警并忽略后者。
- F11 只放现场能解释的少量参数（当前 6 项）；长尾/未定型参数只进编辑器页。
- `Product` 默认不进运行期，避免临时值变成事实默认值；定档后把默认值迁到表/配置。

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `recompile_status` → completed / 0 错 |
| DebugKernel EditMode | **20/20 PASS**（新增运行期白名单/Product 排除、Bool/Float 文本解析） |
| Play：注册表 | `16` 项总表，`RuntimeTunables=6` |
| Play：F12 | 真实键盘：`tune list` 含 `time.world-scale`/scope；`tune time.world-scale 0.5` → 0.5；`tune time.world-scale reset` → 1 |
| Play：F11 | 面板 17 个按钮（3 动作 + 快捷调参 header/6 行 + 6 开关）；Bool「世界暂停」点击翻转并恢复；截图 `AgentScripts/Artifacts/debug-panel-tunables.png` |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1819/1819 PASS** |
| Doc | `doc-lint.py` → 0 violation / 0 warning |

### 边界

- F11 滑杆为自绘控件（无 ThemeStyleSheet）；OS 级指针坐标注入在 Editor 未命中，真机/Player 可点性待验；Bool 按钮已用 `Clickable` 验证。
- `tune` 不落盘、不进摘要；`Product` 参数显式可见但仍无持久化/命令审计。
- 参数很多时靠 Id/Group/Tags + 运行期白名单管理，不做“全部参数都上 F11”。

---

## 第14章 产品参数定档（准心与视角 8 项）
<a id="ch14-产品参数定档准心与视角-8-项"></a>

<a id="ch14-产品参数定档准心与视角-8-项"></a>

> 2026-10-23。**状态：已完成（附验证证据）**——用户追问“目前有产品参数吗”后裁决“现在定一些”：把默认值仍写在代码常量里的准心/视角参数标为 `Product`，作为待迁表/配置的定档项。修正第 19 章“Product scope 目前无条目”与第 20 章“Product 0 项”的结论。

范围：只改 provider 的 scope 标记与 `RuntimeVisible`，不新增注册表、不改读写链路。

### 定档口径

判据（回写设计 §7）：**默认值仍写在代码常量、定档后应迁表/配置** 的参数标 `Product`；默认值已由烘焙产物提供的参数不标——其 tunable 只是运行态试验覆写。

| scope | 项数 | 参数 | 判据 |
|---|---:|---|---|
| Sandbox | 7 | 爆头区 2（`head.line`/`head.radius`）、时间/事件 5 | 调试期试验；爆头默认已来自 `HeadBake` 烘焙 |
| Presentation | 1 | 持枪幅度（`grip.torso`） | 纯表现；默认已来自 `GripBake` 烘焙 |
| Product | 8 | 准心 6（`crosshair.*`）、视角 2（`look.sensitivity`/`look.ads-scale`） | 默认值仍为代码常量（`CrosshairFeel.Default`、`BattleViewRig` 常量），定档后迁表/配置 |

- `Product` 项不再声明 `RuntimeVisible`：F11 快捷调参由 6 项收为 4 项（换弹跟随强度/世界时间倍率/世界暂停/爆头线下沿）。
- F12 `tune` 仍可按 Id 读写全部 16 项；`tune list product` 显式列出 8 项，写入仍受范围校验。
- 编辑器「调试参数」页照常全量渲染，Product 项带 `[产品]` 前缀且页尾给迁回表/配置警告。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/App/Debug/FeatureDebugTunables.cs` | 准心 6 项 + 视角 2 项 `Scope=Product`；撤销 `crosshair.static`/`look.sensitivity` 的 `RuntimeVisible` |
| `Assets/Tests/EditMode/DebugKernelEditModeTests.cs` | 新增 `产品参数_准心与视角已定档且不进运行期白名单`（Product 集合/无 RuntimeVisible/计数守卫） |
| `AgentScripts/TunableProbe.cs`、`PanelCloseProbe.cs` | Play 探针补 RuntimeTunables/白名单输出与 F11 关闭收尾（非入库脚本） |
| 文档 | 13 手册 §3.4、GM 分层设计 §5/§7 现行口径回写 |

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `recompile_status` → completed / 0 错 |
| DebugKernel EditMode | **21/21 PASS**（新增产品参数守卫） |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1819/1819 PASS** |
| Play：注册表 | `Tunables=16` / `RuntimeTunables=4`；Product 8 项全部 `visible=False`；`time.world-scale` set 0.5 → reset 成功 |
| Play：F11 | 面板 15 个按钮（3 动作 + 快捷调参 header/4 行 + 6 开关）；Bool「无限子弹」Clickable 翻转并恢复；截图 `AgentScripts/Artifacts/debug-panel-tunables4.png` |
| Doc | `python scripts/gate/doc-lint.py` → 0 violation / 0 warning |

### 边界

- 定档只改标记与运行期可见性；F12/编辑器仍可临时覆写，覆写不落盘、不进摘要、release 三宏剥离。
- **迁表/配置尚未实施**：届时把准心/视角默认值单源移到表/配置，并同步改造 provider 默认值来源；本批只完成“标注 Product + 隔离运行期”。
- F11 不再显示准心/视角参数；运行期调试这两组走 F12（`tune <id>`）或编辑器页。
- F11 滑杆的 OS 级指针可点性仍待真机/Player 验证（同第 20 章边界）。

---

## 第15章 武器试验参数运行期调参（伤害/射速）
<a id="ch15-武器试验参数运行期调参伤害射速"></a>

<a id="ch15-武器试验参数运行期调参伤害射速"></a>

> 2026-10-23。**状态：已完成（附验证证据）**——用户裁决“按第二条开工”：枪械数值本体不进调参注册表（已是 `#weapon.xlsx` 表数据），但给本地测试模式加**运行期试验覆写**（伤害/射速起步）。修正第 21 章“18 项未含武器参数”时的基数（16→18）与 F11 白名单（4→6）。

范围：`MatchTestRules` 实例覆写（R13 口径）+ 武器试验 provider；**动共享源（`Packages/com.litegame.sim/Core`）→ BuildHash 重算**。

### 交付面

| 件 | 变更 |
|---|---|
| `Packages/com.litegame.sim/Core/Scripts/MatchTestRules.cs` | 增 `DamageOverride`/`RpmOverride`（不进摘要、不可重放）+ 解析口 `ResolveWeaponDamage`/`ResolveFireIntervalFrames`（null/未覆写恒表值） |
| `Packages/com.litegame.sim/Core/Systems/WeaponSystem.cs` | `TryConsumeShot` 击发节拍走解析口（rpm 覆写按 `ceil(TickRate×60/rpm)` 重算，不改表定义） |
| `Packages/com.litegame.sim/Core/Systems/ShootingSystem.cs` | `baseDamage`（已装备武器）走解析口 |
| `Assets/LiteGame/App/Debug/TestModeRuntime.cs` | 增 `WeaponDamageOverride`/`WeaponRpmOverride` 跨局待用值 |
| `Assets/LiteGame/App/Debug/WeaponDebugTunables.cs`（新） | `weapon.damage`/`weapon.rpm`（Sandbox、RuntimeVisible、默认值来自武器表 `WeaponConfig.Default`，复位清 -1 回表值；活动局 + 待用值双落） |
| `Assets/LiteGame/App/Bootstrap/ContainerModule.cs` | 注入 `WeaponDebugTunables` 到内核 |
| `Assets/LiteGame/App/Procedure/ProcedureMatch.cs` | 进房种子（TestModeRuntime 待用值 → MatchTestRules，同爆头带覆写链） |
| 测试 | `WeaponSystemTests` +2（解析口语义 / 开火链消费覆写节拍）；`DebugKernelEditModeTests` +1（发现/写口/待用值双落） |
| 文档 | 13 手册 §3.4（18 项 / Sandbox 9 / F11 6 项） |

### 口径

- 覆写**只对本地测试模式生效**（同爆头带覆写：待用值 → 进房种子；真服务器无此链——房间级在线下发未做）。
- 覆写不进 `CombatValues` 摘要、不可重放；机制只读注入实例（R13），静态待用值仅调参工具读写。
- 定档仍走 `Luban/Data/#weapon.xlsx`（改表 → `Luban/gen.bat` → 数据面运行期摘要比对）；本覆写只作运行期试验。
- 覆写对**全武器**生效（不分武器行）；标签“默认步枪”指默认值/范围的显示来源。

### 验证证据

| 项 | 结果 |
|---|---|
| BuildHash | `gen-build-hash.py` → shared=`0a998c8ac6c9de89`（110 files）/ meta=`a149cc4b1906e9f7`；Play 主菜单版本号同值 |
| Unity 编译 | `recompile_status` → completed / 0 错 |
| DebugKernel EditMode | **22/22 PASS**（新增 `武器试验参数_发现写口与待用值双落`） |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1821/1821 PASS**（+2 武器覆写用例） |
| Play：注册表 | `Tunables=18` / `RuntimeTunables=6`；`weapon.damage=16`、`weapon.rpm=600`（Sandbox）入白名单；`time.world-scale` set/reset 正常 |
| Play：F11 | 面板 17 按钮（3 动作 + header/6 行 + 6 开关），武器两行在列；Bool「无限子弹」Clickable 翻转并恢复；截图 `AgentScripts/Artifacts/debug-panel-weapon-tunables.png` |
| Doc | `python scripts/gate/doc-lint.py` → 0 violation / 0 warning |

### 边界

- 只做伤害/射速两项；散布/弹匣/换弹时长等如需运行期试验，再扩 `MatchTestRules` 字段与 provider（同模式）。
- 房间级 GM 下发未做（同爆头带覆写“在线下发未做”挂账）——云端普通房/测试房无此覆写链。
- F11 滑杆 OS 级指针可点性仍待真机/Player 验证（同第 20/21 章边界）。
- 共享源改动已重算 BuildHash；两端构建需同哈希重建后才可联机（出包门禁 `--check` 兜底）。

---

## 第16章 弱网注入（传输层损伤 + HUD 可视化）
<a id="ch16-弱网注入传输层损伤-+-hud-可视化"></a>

<a id="ch16-弱网注入传输层损伤-+-hud-可视化"></a>

> 2026-10-24。**状态：已完成（附验证证据）**——L3 定向 **18/18**；WeakNet EditMode **9/9**；L1 **1838/1838**；BuildHash `--check-shared` 不变。

范围：客户端双向延迟/抖动（可靠帧固定延迟、严格 FIFO 保序）与不可靠帧丢包/重复/乱序；固定种子上下行独立 PRNG；注入行与 RTT/丢包曲线；L3 固定种子 loss-only 对跑；夜间定向步骤。

### 交付面

| 件 | 变更 |
|---|---|
| `Packages/com.litegame.net/Diagnostics/WeakNet/`（新） | `WeakNetProfile`/`WeakNetRandom`/`WeakNetStats`/`WeakNetClientTransport`；整目录三宏守卫（服务端 .NET 无宏 → 不含类型；release 不编译） |
| `Assets/LiteGame/App/Debug/WeakNet/`（新） | `WeakNetRuntime`（实例，profile/包装/统计/`IDebugTunableProvider`）、`WeakNetPresets`、`WeakNetSnapshot`、`NetHistory`（4Hz/240/降采样）、`WeakNetWiring`、`SetWeakNetPreset` 命令 |
| 装配 | `ContainerModule` 开发宏内建 runtime、包装真 KCP 工厂（`testRoom` 不包）；`DebugKernel` 注入并暴露快照；`BattleClient` 转发 `WeakNet OnError` |
| 读数/写口 | DevHUD 联机段注入行；F12 `weak <preset>` 经命令中心审计；F11/`tune` 数值旋钮 |
| 门禁 | `unity-tests` 定向；`test.py --filter`（替换分类表达式 + Quarantine 排除）；`nightly-gate.py` L3 WeakNet 步骤（独立 `L3-*` 日志） |
| 测试 | `WeakNetTransportTests` 17 例 + `WeakNet_LossOnly_StillCompletes` 对跑；`WeakNetWiringEditModeTests` 9 例 |

### 验证证据

| 项 | 结果 |
|---|---|
| L3 内核/对跑 | `dotnet test --filter FullyQualifiedName~WeakNet` → **18/18**；`test.py --suite L3 --filter ...` → **18 tests PASS** |
| EditMode | `unity-tests.py --mode editor --filter WeakNetWiringEditModeTests` → **8/8** |
| L1 | **1838/1838 PASS** |
| BuildHash | `--check-shared` OK（`0a998c8ac6c9de89`，110 files；本批不动闭包） |
| Unity 编译 | 0 error |

### 边界（如实）

- 只做客户端注入；服务端/云侧与 KCP 以下 UDP 层（可靠帧丢包）另批。
- 对跑用 loss-only（上行延迟会让输入帧在服务端过期；延迟语义由内核用例覆盖）。
- 本地测试房（进程内服）不包装；HUD 注入行只在真 KCP 房出现。
- 组合信封（SecureEnvelope+WeakNet+Kcp）未在 L3 强制，留云测手动覆盖。
- HUD 注入行的**运行期渲染** Play 冒烟未执行（需真 KCP 对局）：本批由 App 层 `WeakNetSnapshot`/`NetHistory` EditMode 用例 + Unity 编译覆盖，联机时按 13 手册 `weak` 命令人工确认一次。

---

## 第17章 调试内核收口（投影旁路修复 + R14 纪律守卫）
<a id="ch17-调试内核收口投影旁路修复-+-r14-纪律守卫"></a>

<a id="ch17-调试内核收口投影旁路修复-+-r14-纪律守卫"></a>

> 2026-10-25。**状态：已完成（已提交 3b50f245——与在途并行线同快照入库，见边界）**——L1 **1843/1843**（含 R14 新用例 5 例与「真实源码_全部目标_零违规」含两新受守根）；EditMode `DebugKernelEditModeTests` **26/26**（含新增 4 例）；Unity 编译 0 错；L0 依赖/秘密扫描 PASS；BuildHash `--check-shared` 不变（`0a998c8ac6c9de89`，110 files）。

范围：两个投影程序集根（`LiteGame.DevTool` + `Editor/Gm`）的调试**读数/动作/发现面**全部收口经 `DebugKernel` 门面，并新增纪律扫描 R14 防复辟（设计 §7.1 裁决落成机制）。

### 交付面

| 件 | 变更 |
|---|---|
| `DebugKernel` | 新读口：`IsTestModeActive`/`CurrentMatchId`/`CurrentSessionId`/`StartupBotCount`；新动作口：`RequestBotReset()`（`SimTestRules.BotResetRequested` 宿主钩子收口）；性能读模型三口：`SampleFrame(dt)`/`RecordHudBuildMs(ms)`/`TryTakePerf(out PerfReading)` |
| `App/Debug/DebugPerfSampler.cs`（新） | 性能读模型入住内核（§7.2 读模型"性能样本"行落实）：帧环 240 + p50/p95/p99（MathF 纯逻辑）+ GC/Draw/Batches ProfilerRecorder + HUD 耗时平滑；投影侧 `DevHudPerfSampler` 退役删除 |
| `GmTestModePage` | 测试模式段（进入/退出/传送/现场开关/启动项一览）、bot 段（重置假人/无限生命读数）、爆头导出段（`head.line`/`head.radius` 当前值经调参发现面）全部改经内核；非 Play 空态提示（与兄弟页同口径） |
| `DevHUD`/`DevHudSectionSet` | F5 现场包改 `TryTakeBattleSnapshot`（原直读 `BattleDiagnostics.Current/Take`）；日志过滤 `Log.CurrentMatchId`、导出会话键 `Log.CurrentSessionId` 改经内核；性能段改 `TryTakePerf`；构造器去 perf 参数 |
| `DebugPanel`/`DebugPanelUiToolkitHost` | Live 开关清单改经 `kernel.Options` 发现面（BindKernel 成功后填充，早建 UI 重建一次补按钮）；状态行改 `IsTestModeActive`；Host `FindInfo` 改查构造清单（原兜底直读 `TestModeOptions.All`） |
| `GmConfigDiagnosticsPage` | 状态行 `ErrorCount` 改经内核（未装配显示 `—`） |
| `DisciplineScanner`/`ScanTargets` | 新规则 **R14 投影禁直调调试源**（成员级禁令表 + `StripStrings` 防页面文案误报 + `lint-allow R14` 豁免机制）；`ScanTarget.IncludeEditorDirs` 让 Editor/Gm 受守根不被默认排除吞掉；两受守根登记进 `Default` |
| 测试 | L1 `DisciplineScannerTests` +5 例（命中/不误报/字面量/受守根登记/Editor 子树覆盖）；EditMode `DebugKernelEditModeTests` +4 例（读口/重置钩子/性能读模型×2） |

### 验证证据

| 项 | 结果 |
|---|---|
| L1 | `test.py --suite L1 --profile PullRequest` → **1843/1843 PASS**（定向 DisciplineScannerTests 48/48 先行） |
| EditMode | `unity command run_tests --mode editor --filter DebugKernelEditModeTests` → **26/26 PASS** |
| 全仓纪律 | 「真实源码_全部目标_零违规」含 `Assets/LiteGame/DevTool` 与 `Assets/LiteGame/Editor/Gm`（includeEditorDirs）两新受守根 → 0 违规 |
| Unity 编译 | 0 error（console_status `compilationFailed:false`；新 meta `DebugPerfSampler.cs.meta` 由管线刷新生成） |
| BuildHash | `gen-build-hash.py --check-shared` OK（本批不动共享闭包） |
| L0 | `l0-dep-scan.py` PASS（零浮动依赖/零秘密命中） |

### 边界（如实）

- **GmScenePage＝带参命令专面板**（§2.2 既有裁决）：`CommandBus.SendAsync` 直用为全仓唯一 `lint-allow R14` 判例（权限门/拦截器/审计链全量生效，非旁路）。
- GmTestModePage 相关段在非 Play（内核未装配）时空态提示——编辑态直改静态表的旧路径退役（静态表态随 domain reload 归零，该路径本就不可靠）。
- DevHUD 性能段采样起点改为内核装配后（原为 HUD 自创建即采样；装配前空态，与 §7.5 失败语义一致）。
- `ClientDiagnosticsBundle`（业务诊断包）与 Runtime Pipeline/云端 GM 通道不在 R14 辖区（§7.8 非目标维持）。
- **入库形态**：与并行线（弱网注入批〔第23章〕、UI P2 令牌引用线、准心手感线、build-preflight 线）同入并行线快照 **3b50f245**——本批与弱网批共享 `DebugKernel.cs`/`DebugConsole.cs`/`DevHudSectionSet.cs`/施工进度卷 4 个文件，文件级暂存无法拆分两批 hunks，按仓库并行线快照惯例一并入库。

---

## 第18章 DevHUD 初始展开集（启动配置 + GM 重排）
<a id="ch18-devhud-初始展开集启动配置-+-gm-重排"></a>

<a id="ch18-devhud-初始展开集启动配置-+-gm-重排"></a>

> 2026-10-26。**状态：已完成（附验证证据）**——Unity 编译 0 错；L1 **1843/1843 PASS**；Play 首启布局、GM 重排、折叠持久化三路径通过。不动共享闭包（BuildHash 不变）。

范围：DevHUD 首次运行的段展开集改为可配置（Boot 场景 `DevStartupConfig` 段掩码），折叠记忆仍优先；GM「联机诊断」页提供按启动配置重排入口。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/App/Debug/DevStartupConfig.cs` | 新 `DevHudSectionFlags`（七段身份位）+ `DevHudDefaultExpanded`（出厂＝错误/联机诊断/性能/模块 Stats）+ `ResolveDevHudDefaultExpanded()`（未挂组件套出厂默认） |
| `Assets/LiteGame/DevTool/DevHUD.cs` | 无 `LiteGame.DevHUD.collapsed` 记忆时按启动配置初始化折叠集；public `ApplyDefaultSectionLayout()`（覆盖记忆、保存、Toast） |
| `Assets/LiteGame/DevTool/Hud/DevHudModel.cs` | `DevHudSectionData` 增 `Flag`（段位） |
| `Assets/LiteGame/DevTool/Hud/DevHudSectionSet.cs` | 七段逐一登记段位；`AddSection` 拒绝 `None` 与重复位（构造期 fail-fast） |
| `Assets/LiteGame/Editor/Gm/GmNetDiagPage.cs` | 增「按启动配置重排段」与「选中场景 DevStartupConfig」 |
| 文档 | 13 手册 §1.3/§2.1/§2.3、GM 分层设计 §1/§4/§5、DevHUD 演进路线图 §1/§2 |

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `recompile_status` → completed / failed=false / errors=[] |
| Play：首次运行 | 备份并删除 `LiteGame.DevHUD.collapsed` 后进 Play → 展开「联机诊断/性能/模块 Stats」，折叠「Log Recent/DiagTrace/日志 sink」；「错误」段无错误自动隐藏 |
| Play：GM 重排 | 运行时把掩码改为 `Perf\|LogSink` 并调 `ApplyDefaultSectionLayout()` → 仅展开「性能/日志 sink」，其余段折叠 |
| Play：折叠持久化 | 退出 Play 后 `collapsed=错误\|联机诊断\|模块 Stats\|Log Recent\|DiagTrace`（与最后布局一致）；随后恢复验证前原值 `模块 Stats\|Log Recent\|日志 sink\|DiagTrace` |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1843/1843 PASS** |
| BuildHash | `gen-build-hash.py --check-shared` → OK `0a998c8ac6c9de89`（110 files；本批不动闭包） |
| Doc | `python scripts/gate/doc-lint.py` → 0 violation / 0 warning |

### 边界（如实）

- 启动配置只在**本机无折叠记忆**时自动生效；已有记忆以 HUD 内折叠态为准，GM 重排或清 `LiteGame.DevHUD.collapsed` 才会按新配置重排。
- 新增段必须登记非 `None` 且唯一的段位（构造期抛错）；同时要在 `DevHudSectionFlags` 加位，否则无法纳入初始布局配置。
- GM 重排是编辑器入口（`Editor/Gm`，不进包）；开发包 Player 只能改 Boot 配置（随包/场景）或清偏好。
- GM 页按钮本批以入口方法直调验证重排副作用；IMGUI 按钮的 OS 级点击可点性未验（与 F11 滑杆同口径挂账）。
- 本批不动共享源集与 Luban 生成面，BuildHash 无变化。

---

## 第19章 网络调试收口（会话断线/重连动作 + 模块 Stats 白名单）
<a id="ch19-网络调试收口会话断线重连动作-+-模块-stats-白名单"></a>

<a id="ch19-网络调试收口会话断线重连动作-+-模块-stats-白名单"></a>

> 2026-10-26。**状态：已完成（附验证证据）**——Unity 编译 0 错；L1 1844/1844 PASS；EditMode 定向 38/38；Play 运行态校验通过。不动共享闭包（BuildHash 不变）。

范围：网络调试统一收进调试内核的网络组件（读数 + 动作单门面）；补"强制断线 / 强制重连"两个会话动作（F11、GM 联机诊断页、F12 三个入口）；DevHUD 模块 Stats 从"未登记默认显示"改为"白名单按需显隐 + 持久化"。

### 交付面

| 件 | 变更 |
|---|---|
| `Assets/LiteGame/App/Debug/NetDebug/NetworkDebug.cs` | 新件：网络调试组件——读数（`HasBattle/Phase/Quality/WeakNet/MatchId` + `AppendLines` 文案单源）＋动作（`TryForceDisconnect`/`TryBeginReconnect`/`TrySetSuppressAutoReconnect`）＋相位判定（`CanForceDisconnect` = Connected/Restoring；`CanBeginReconnect` = SuspectedLost） |
| `Assets/LiteGame/App/Debug/NetDebug/NetworkDebugCommands.cs` | 新件：`ForceDisconnectCommand`/`ForceReconnectCommand`/`SetAutoReconnectSuppressedCommand` 与处理器（命令中心审计链） |
| `Assets/LiteClient/Runtime/Battle/BattleContext.cs` | 开发三宏内新增 `DebugBattle`（会话客户端调试口）与 `DebugSuppressAutoReconnect`（抑制位；`OnPhaseChanged` 的 SuspectedLost 分支据此跳过自动重连），release 无此面 |
| `Assets/LiteGame/App/Debug/DebugKernel.cs` | 新 `Network` 属性 + `TryForceDisconnect`/`TryBeginReconnect`（走命令中心）；构造参数追加 `NetworkDebug`（可选，保持既有测试构造可用） |
| `Assets/LiteGame/App/Bootstrap/ContainerModule.cs` | 装配 `NetworkDebug`（会话取件 `BattleDiagnostics.Current`）＋两条命令注册＋内核注入；Shutdown 对称注销 |
| `Assets/LiteGame/DevTool/DebugConsole.cs` | F12 新 `net`（状态/`auto on|off`/`drop`/`reconnect`）与 `hud stats`（列表/`on|off <模块名>`/`all|none`）；帮助文本同步 |
| `Assets/LiteGame/DevTool/DebugPanel.cs` + `DebugPanelUiToolkitHost.cs` | F11 增「联机（会话）」区：相位/RTT/弱网读数行 + 两个动作按钮 + 「抑制自动重连」勾选钮 |
| `Assets/LiteGame/Editor/Gm/GmNetDiagPage.cs` | GM「联机诊断」页增会话动作块（两按钮 + 抑制开关 + 结果行）与模块 Stats 白名单勾选清单（含全开/全关） |
| `Assets/LiteGame/DevTool/DevHUD.cs` | `ShowSection` 改白名单（未登记默认隐藏）；新增 `StatsSectionNames/IsStatsSectionVisible/SetStatsSectionVisible/SetAllStatsSectionsVisible`；勾选态持久化键 `LiteGame.DevHUD.statsOn`（有记忆时覆盖 Inspector 预置） |
| `Assets/LiteGame/DevTool/Hud/DevHudSectionSet.cs` | 联机诊断段改调 `DebugKernel.Network.AppendLines`（会话 + 弱网注入文案单源） |
| `Assets/Tests/EditMode/NetworkDebugEditModeTests.cs` | 新用例 3 例：无对局动作拒绝原因、相位判定、读数空态 |
| 文档 | 13 手册 §1.1/§2.2/§2.3/§3.8/§7.5、GM 分层设计 §5/§7.2/§7.3、本卷第 26 章 |

### 验证证据

| 项 | 结果 |
|---|---|
| Unity 编译 | `refresh` → 0 error（16 warning 全为既存 CS0618/CS0628 噪声） |
| EditMode 定向 | `NetworkDebugEditModeTests` + `DebugKernelEditModeTests` → **30/30 PASS**（含新增「无对局抑制拒绝」用例） |
| L1 | `python scripts/gate/test.py --suite L1 --profile PullRequest` → **1844/1844 PASS**（含纪律扫描） |
| Play：组件装配 | Boot 场景进 Play：`entry/kernel/hud` 均就绪，`kernel.Network` 非空且 `HasBattle=False`（未进房） |
| Play：动作拒绝 | 无对局时 `TryForceDisconnect`/`TryBeginReconnect` 均返回 false，原因＝「无对局（未进房）」 |
| Play：Stats 白名单 | 发现 16 个模块，仅 5 个白名单段显示（Clock.World/Clock.UI/EventCenter/Lua/MainThreadDispatcher），其余 11 个隐藏 |
| Play：按需显隐 | 取一个隐藏模块 `SetStatsSectionVisible(true/false)` 往返 → `False→True→False`，随后恢复原值 |
| Play：抑制自动重连（本地测试局） | 进 Room-Test（`Connected`）→ `TrySetSuppressAutoReconnect(true)` ok → `TryForceDisconnect` ok → 观察 2.5s **停在 `SuspectedLost`**（未自动重拨）→ `TryBeginReconnect` ok → 相位进 `Reconnecting`；本地测试房无真实重连响应（`LocalServerTransport` 无 Socket），restore 不完成属既有边界 |

### 边界（如实）

- **自动重连抑制是"每局"开关**：`BattleContext.DebugSuppressAutoReconnect`（开发三宏内实例属性，默认 false）只影响当前对局，换局复位；`SuspectedLost` 时若开启则不自动 `BeginReconnect`，需要时用「强制重连」手动恢复。release 编译后该属性与守卫一并剔除，产品行为不变。
- **"强制重连"是状态机接管后的一击式**：`BattleContext` 在进入 `SuspectedLost` 时会自动发起重连（凭 JoinAck 票据）；未抑制时按钮只在仍处 `SuspectedLost` 时有效，其余相位如实拒绝。抑制开启后该按钮才是常规恢复路径。
- **本地测试房只验协议层**：`LocalServerTransport` 无 Socket（无丢包/乱序/延迟/MTU），断线后手动重连会停在 `Reconnecting`（无真实重连响应）；恢复完成链仍须真 KCP 服务器；弱网注入同样不覆盖本地测试房。
- **白名单是行为变更**：`statToggles` 未登记的模块默认**不显示**；首次运行只显示预置 5–6 项。需要时经 GM 页或 F12 `hud stats on <模块名>` 打开，勾选态跨 Play 持久化（清 `LiteGame.DevHUD.statsOn` 可回到 Inspector 预置）。
- **同 StatsName 的重复模块**（本机观测到两个 `Scheduler`）按名共用同一可见性开关——归属既存问题（两个 `IModuleStats` 同名），不在本批处理。
- Play 校验走 API 直调（`DebugKernel`/`DevHUD` 公共面）；F11/GM 页按钮的 OS 级点击可点性未验（与既有面板同口径挂账）。
- 本批不动共享源集（`LiteSim`/`LiteNet` 协议与传输）与 Luban 生成面，BuildHash 无变化。

---

## 第20章 热键收口（F11/F12 → F2/F3，HUD 内部键顺延 F4–F9）
<a id="ch20-热键收口f11f12-→-f2f3hud-内部键顺延-f4–f9"></a>

<a id="ch20-热键收口f11f12-→-f2f3hud-内部键顺延-f4–f9"></a>

> 2026-10-26。**状态：已完成（工作区未提交）**——按用户裁决重排功能键；Unity 编译 0 错；文档全量同步；一条既有 EditMode 边沿用例在后台环境恒红（非本次映射引入，已登记技术债）。

### 映射

| 键 | 现功能 | 原功能 |
|---:|---|
| F1 | DevHUD 总开关 | F1（不变） |
| F2 | 常用调试面板总开关 | F11 |
| F3 | 开发控制台总开关 | F12 |
| F4 | DevHUD 复制文本 | F2 |
| F5 | DevHUD 日志级别 | F3 |
| F6 | DevHUD 仅本局 | F4 |
| F7 | DevHUD 落现场包 | F5 |
| F8 | DevHUD 导出读数 JSON | F6 |
| F9 | DevHUD 过滤模式 | F7 |
| F10 | 预留给 UI 运行时调试面板（目标形态，未落地） | 原规划的 F8 面板 |

### 落点

- `DevHotkey.cs`：`DevKey` 收敛到 F1–F9（删除 F11/F12），Input System / 旧 Input 两张映射同步。
- `DevHUD.cs`：内部键 F2–F7 → F4–F9；帮助行与过滤提示同步。
- `DebugPanel.cs` / `DebugConsole.cs`：入口 F11/F12 → F2/F3；帮助文本同步；控制台两处"先按 F7 退出过滤"改 F9。
- 文档：13 调试手册（§0/§1.1/§2.1/§2.6–2.8/§10.1）、07 本地联测、14 能力地图、项目说明 README、代码地图、GM 分层设计、UI 运行时调试设计（F8 面板 → F10）、DevHUD 演进路线图、设计文档 README。

### 验证

| 项 | 结果 |
|---|---|
| Unity 编译 | 0 错（`recompile_status failed=false`） |
| DevHotkey 用例 | 文本过滤 1/1 通过；`退格键边沿_经状态事件可见` 在后台 EditMode 恒红（`wasPressedThisFrame` 需聚焦/PlayMode），已登记技术债，非本次映射引入 |
| 文档门禁 | `doc-lint` 0 violation / 0 warning |
| BuildHash | 不涉及（仅 DevTool/DevHotkey/文档） |

### 边界

- UI 运行时调试面板仍未落地；原规划的 F8 已被 DevHUD 导出占用，现预留 **F10**（`DevKey` 尚未扩到 F10——面板落地时再加）。
- 本批只覆盖开发三宏内热键；release 无这些键。

