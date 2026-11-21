# 方案：B2 · RoomServer 全量三层化 + `Apps` 面 Console 收口

> 运行 b2-three-layer · 2026-11-18 · 承接 B1（已归档 `20261117-185239-server-arch-s1`）
> 依据：[服务端通用架构专项设计](../../设计文档/架构/服务端通用架构专项设计.md) v2.0（§2.1 三层准入 / §3.1 模块=目录 / §3.4 Features 域 / §8 守卫）

## 背景与目标

### 现状（2026-11-18T12:5x 实测，HEAD `ca4f710b`）

B1 已建立三层骨架并落地守卫。当前 `Server/RoomServer/` 41 个 `.cs` 仍散在两处过渡目录与根目录：

| 位置 | 件数 | 说明 |
| --- | --- | --- |
| `Application/` | 10 | `GmAction`/`JoinAdmissionGate`/`Ops`(552)/`RateLimiter`/`ReconnectResponder`/`ReconnectService`/`RoomMailbox`(286)/`RoomMailboxMessages`(233)/`SessionManager`/`TransportRemoteAddress` |
| `Diagnostics/` | 6 | `CrashCapture`/`RoomDiagnosticsOptions`/`RoomDiagnosticsService`(341)/`RoomReplayRunner`(209)/`RoomRunEnvelope`(596)/`RoomRunStore` |
| 根目录 | 25 | 含 `ServerHost`(1951)/`RoomServerConfig`(680)/`Program`(405)/`SettlementOutbox`(419)/`GmHttpListener`(383) |
| `Core/`·`Features/` | 4 | B1 已归位 |

**实测基线**

| 项 | 值 |
| --- | --- |
| RoomServer build | 0 错误 / 15 警告 |
| MetaServer build | 0 错误 / 0 警告 |
| L1 | 1910 通过 / **2 失败**（均为外部：`Assets/Artifacts` 未登记、`Assets/LiteGame/Modules` 未跟踪）/ 0 跳过 |
| `namespace-path` | pass：1159 文件；**基线 871 条**；**当前违规 199 条**（守卫输出的即当前扫描命中数）；无增长 |
| `server-arch` | pass：46 文件 / 0 违规 |
| `toolchain.py check` | OK / 3 warning |
| `Apps` 面 `Console` | `Program` 26（含 4 处非日志白名单）+ `ServerHost` 9 + `GmHttpListener` 10 → **需收口 41 处** |

### 目标（可观察）

1. `Server/RoomServer/` 顶层只剩 `Apps/`、`Features/`、`Core/`（+ 工程文件与 `Properties/`）；`Application/`、`Diagnostics/` **目录已删除**。
2. 41 个 `.cs` 全部落在设计指定的域目录，`namespace` 与路径逐段相等。
3. **`Apps/**` 的 41 处日志类 `Console` 收口到 `HostLog`**（用户 2026-11-18 明确裁决「G2 取收口」），守卫 G2 对 `Apps/**` 开启，**非日志类控制台调用豁免**（见假设 H3）。
4. 门禁全绿（L1 除 2 条外部失败外全过）+ 启动行为不变。

## 评审记录

**2026-11-18 主代理实测核查**（两个独立评审子代理均超时未返回：一个 30min 被中断、一个 22min 仍在运行；改由主代理按同样的 4 点清单实测完成）：

| # | 核查项 | 实测结论 |
| --- | --- | --- |
| 1 | `Apps` 面 `Console` 成员清单 | `Console.WriteLine` **恰 41 处**；非日志调用 **6 处**：`CancelKeyPress` / `OpenStandardError` / `OpenStandardOutput` / `OutputEncoding` / `SetError` / `SetOut` —— **全部落在白名单内，无遗漏**。方案数字准确 |
| 2 | `HostLog.Raw` 必要性 | `HostLog.Emit` 输出 `[LEVEL][area] message`，与 `[RoomServer] ...` 格式不同 → 改用 `Info` 会**丢失 `[RoomServer]` 前缀**。`deploy/remote_runner.py:87` 用正则 `buildHash=` 匹配（不依赖前缀），但测试夹具与人工排障依赖完整行 → **逐字保留正确，`Raw` 必要** |
| 3 | `TRANSITION_DIRS={}` 后守卫行为 | `check_layers()` 的 `allowed` 集合不再含过渡目录 → **目录还在会报「超纲」**；`for name,limit in sorted({}.items())` 零迭代不崩。方案「先删目录再清表」顺序**必要且正确** |
| 4 | 归属抽查 | ①`GmAction` 消费者＝`GmHttpListener`+`ServerHost`（均在 Apps）→ 归 `Apps/GameRoom` **正确**；②`Ops` 依赖 `ServerLoop.LoopStats`（Hosting）→ `Metrics`→`Hosting` 为**同层跨域引用**，G1 不拦，记已知耦合；③`JoinAdmissionGate` 依赖 `RateLimiter`（Access）→ 放 `Hosting` 形成 `Hosting`→`Access` 同层引用，**可接受但记入评审** |
| 5 | 守卫是否扫描 `Tests/` | `iter_cs_files()` 只扫 `Server/<deployment>`，**不扫 `Tests/`** → 测试引用 `Apps` 命名空间不会违反 G1。风险排除 |

**遗留待施工时验证**：`Tests/LiteNet.Tests/CloudGMChannelTests.cs`（11 处引用 `GmAction`）等测试文件需补 `using RoomServer.Apps.GameRoom;` —— 编译器会逐条报红，不会静默漏面。

## 需求澄清与假设

- 用户 2026-11-18 裁决：**`Apps/**` 的 G2 取「收口」**——不再是 B1 时的「暂豁免挂 B4」。本批即落地，`server-arch.py` 的 G2 扫描面扩展到 `Apps/**`。
- 采用假设：
  - **H1 归属按 B1 方案 §3.2 表**（已过六轮评审，且 B1 施工时未发现异议）。本批只补该表未列的根目录 25 件。
  - **H2 `Console` 收口不改「人类可读」的输出形态**：`HostLog.Info/Warn/Error` 输出 `[LEVEL][area] message`，而现有 `Console.WriteLine("[RoomServer] ...")` 是单行文本。收口会改变可见格式。
    - **口径更正（第二轮评审实测）**：**云侧抓取并不依赖 `[RoomServer]` 前缀**。`deploy/remote_runner.py:87` 用正则 `buildHash=` / `0x[0-9a-fA-F]{8}` 匹配任意行；`scripts/gate/sync-and-sim-e2e.py:34` 用 `buildHash=([0-9a-f]{16})`；`scripts/tests/test_remote_runner.py:140` 只断言子串。**全仓无生产代码依赖该前缀**（唯一出现处是测试夹具）。
    - **因此 `HostLog.Raw` 的理由是**：①运维人工排障时 `[RoomServer] xxx` 比 `[INFO][Boot] xxx` 更易扫读；②启动横幅是部署文档与现场排障的**逐字证据**，不该被日志门面改写；③保持 `out.log` 现有观感，避免无谓的运维习惯变更。
    - **`Raw` 仍采用，但理由按上述三条**——初稿「否则抓取失效」是**事实错误**，已更正。
  - **H3 `Apps` 面 G2 的判据**：`Apps/**` 出现 `Console.` 即 error。唯一例外＝`HostLog` 自身的 `Console.WriteLine`（它已在 `Features/Logging`，不在 `Apps`）。所以 `Apps` 面应该**零 Console**。

## 范围与非目标

### 范围内

1. **41 件归位**（逐件给归属，见「设计要点」表）。
2. **`HostLog` 新增 `Raw` 口**（`Features/Logging/HostLog.cs`，B1 已归位）。
3. **41 处日志类 `Console` 收口**：`Program.cs` 22（另 4 处非日志豁免）、`ServerHost.cs` 9、`GmHttpListener.cs` 10（实测见 H3）。
4. **`server-arch.py` G2 扩到 `Apps/**`** + 契约用例补 1 例（`Apps` 出现 `Console` 报 G2）。
5. **`TRANSITION_DIRS` 归零** + 删两个目录 + `L1c` 域表确认含实际用到的域。
6. **结构用例扩展**：`ServerArchitectureTests` 补「`Application`/`Diagnostics` 目录不存在」「`Apps/GameRoom/Program.cs` 存在」。
7. 文档回写：设计 §8 G2 去掉 Apps 豁免、代码地图、施工进度第 9 章、审计登记（`不统一路径.md` 的 Apps G2 债结清）。

### 非目标

| 不做 | 理由 | 复活条件 |
| --- | --- | --- |
| 八件抽象件的**实装** | 本批是结构归位，不是能力建设 | 出现第二个真实消费者时按 §7 新增 |
| `ServerHost`(1951 行) 拆分 | 它已登记「构造参数 20 个」债，但拆分是**职责重构**不是结构归位；混进来会把回归面放大到不可控 | 单独立项；触发条件＝B3 完成后单独评估 |
| `MetaServer` 重排、双编包改名 | 属 B3 | B3 |
| 修那 2 条外部 L1 失败 | 并发方产物，非本批范围 | 并发方或基线校正批 |
| 改 `Program.cs` 的 CLI 参数/启动流程 | 只改输出通道，不改行为 | — |

## 现状与约束

- **语义零变化**：装载期 fail-closed 清单、排空 5 步、60Hz、释放序、`/metrics` 与 GM 启停条件、启动横幅文本（**逐字不变**）。
- 路径＝命名空间：搬文件须同批改 `namespace` 与全部 `using`。
- **不动 `Assets/**`、`Packages/**`**：本批只碰 `Server/RoomServer`、`scripts/gate`、`scripts/tests`、`Tests/LiteNet.Tests`、`Docs`。
- **不提交 git**（工作树含并发方 146 项改动）。
- 守卫必须在**每一步**保持绿，不能靠「最后一起修」。

## 候选方案与取舍

### 搬迁批次

| 方案 | 思路 | 优点 | 代价 | 结论 |
| --- | --- | --- | --- | --- |
| **A. 按目标层分组搬（推荐）** | 先搬 `Apps/GameRoom`（25 根 + 2 应用件），再 `Features/*`，最后 `Diagnostics` | 每组内 `using` 改动集中，可每组编译验证；出错定位快 | 中间态守卫会红（过渡目录被掏空但未删） | **采用**，中间态用意念手工放行（临时把上限调高，或每组搬完整即编译） |
| B. 一次全搬 | 41 件一起 | 一次到位 | 编译错会一次性爆几十条 `using`，定位困难 | 不采用 |

**A 的执行细节**：`TransitionDirs` 的上限在搬的过程中会先降后清零。为保持守卫绿，**先把上限调到当前实际数、搬完一艘即删目录**——即按「`Apps` 组 → `Features` 组 → `Diagnostics` 组」三艘，每艘搬完后：删已空的目录 + 更新守卫表 + 编译 + 跑守卫。

### `Console` 收口方式

| 方案 | 思路 | 优点 | 代价 | 结论 |
| --- | --- | --- | --- | --- |
| **A. `HostLog` 加 `Raw` 口** | `HostLog.Raw(line)` 逐字输出不带前缀 | `out.log` 抓取口径**零变化**；G2 单源达成 | `HostLog` 多一个口（但它是唯一出口，合理） | **采用** |
| B. 全部走 `HostLog.Info("Boot", …)` | 加 `[INFO][Boot]` 前缀 | 结构化更彻底 | **改变 41 行的可见格式** → 运维人工排障时 `[RoomServer] xxx` 比 `[INFO][Boot] xxx` 更难扫读；启动横幅是部署文档的逐字证据，不该被改写（**注：云侧脚本抓取并不依赖该前缀**，见假设 H2） | 不采用 |

**A 的判据**：收口后 `grep -c '\[RoomServer\]' out.log` 的输出行数不变；启动横幅逐字相同。

## 设计要点

### 归属表（41 件，逐件）

**`Apps/GameRoom/`（`RoomServer.Apps.GameRoom`）—— 进程入口与独占编排**

| 文件 | 行 | 依据 |
| --- | --- | --- |
| `Program.cs` | 405 | §3.1 部署物入口 |
| `HostAssembly.cs` | 210 | 组合根，部署物独占 |
| `ServerHost.cs` | 1951 | 宿主编排，单进程独占 |
| `RoomServerConfig.cs` | 680 | 部署配置 |
| `HostTuning.cs` | 133 | 部署调参 |
| `RoomRegistry.cs` | 94 | 房间表，宿主独占 |
| `RoomInstance.cs` | 334 | 房间实例编排 |
| `RoomWorkerPool.cs` | 205 | Worker 池 |
| `RoomWorkerDriver.cs` | 289 | Worker 驱动 |
| `PendingDisconnectQueue.cs` | 92 | 断开队列 |
| `InboundHandlers.cs` | 176 | 入站编排 |
| `InboundJoinHandlers.cs` | 145 | 入站 Join 分族 |
| `InboundReconnectHandlers.cs` | 231 | 入站重连分族 |
| `InboundPorts.cs` | 110 | 入站端口 |
| `LobbyRegistrationClient.cs` | 248 | 大厅注册（部署面） |
| `GmHttpListener.cs` | 383 | 运维端点（部署面） |
| `ServerMapCatalog.cs` | 49 | 地图目录（部署装载） |
| `ServerMapLoader.cs` | 45 | 地图装载 |
| `ServerTableLoader.cs` | 215 | 表装载 |
| `SettlementRewardPolicy.cs` | 26 | 结算奖励策略（部署策略） |
| `RoomBroadcastSeat.cs` | 43 | 内核接口的本地席位实现（B1 方案已改判 Apps） |
| `Application/GmAction.cs` | 112 | 运维命令消息（唯一消费者在 Apps） |

**`Features/Hosting/`（`RoomServer.Features.Hosting`）**

> 本批 **不新增**文件（B1 已有 `ServerLoop`）。`JoinAdmissionGate` 按第二轮评审**改判 `Features/Access`**，理由见下。

**`Features/Realtime/`（`RoomServer.Features.Realtime`）**
| `Application/RoomMailbox.cs` | 286 | 邮箱（§4.6 P1 Actor 域） |
| `Application/RoomMailboxMessages.cs` | 233 | 邮箱消息形状 |

**`Features/Access/`（`RoomServer.Features.Access`）**
| `Application/RateLimiter.cs` | 205 | §4.6 P7 RateLimiter |
| `Application/JoinAdmissionGate.cs` | 156 | 准入闸门：依赖 `RateLimiter`(同域) + `IJoinTicketValidator`(鉴权面)。设计 §193/§196「认证/鉴权 → `Features/Access`」；**第二轮评审改判**：放 `Hosting` 会新增 `Hosting`→`Access` 跨域引用，放 `Access` 同域零跨域 |
| `Application/SessionManager.cs` | 112 | 会话表 |
| `Application/ReconnectService.cs` | 128 | 重连票据 |
| `Application/ReconnectResponder.cs` | 39 | 重连响应 |
| `Application/TransportRemoteAddress.cs` | 20 | 远地址适配 |

**`Features/Storage/`（`RoomServer.Features.Storage`）**
| `SettlementOutbox.cs` | 419 | §4.6 P6 Outbox |
| `SettlementSubmitService.cs` | 280 | 结算提交 |
| `HttpSubmitWorker.cs` | 141 | HTTP 提交 worker |
| `HttpWorkerSupport.cs` | 49 | HTTP worker 支撑 |

**`Features/Metrics/`（`RoomServer.Features.Metrics`）**
| `Application/Ops.cs` | 552 | 指标单源（`FormatMetrics`） |

**`Features/Diagnostics/`（`RoomServer.Features.Diagnostics`）**
| `Diagnostics/` 6 件 | 1300 | 回放/现场包（≥2 进程用：GameRoom + ReplayTool） |

> **`Ops`(Metrics) 的跨域耦合（第二轮评审补全，比初稿多两条）**：`Ops.Format(...)` 签名依赖 `ServerLoop.LoopStats`（→`Hosting`）、`SessionManager`（→`Access`）、`RateLimiter`（→`Access`），即实际是 **`Metrics` → {`Hosting`, `Access`} 两条跨域引用**（初稿只记了 `LoopStats` 一条）。
> G1 只判「`Features` 不得引用 `Apps`」，同层跨域不拦，故不阻断本批；**作为已知耦合登记**——若后续 `Access`/`Hosting` 需独立成库，`Ops.Format` 的参数面需先收窄为只读抽象。

### 基线处理（blocker 修复：路径变则键变）

**问题（第二轮评审实测确认，我初稿完全漏了）**：`item_key()` 对 `no-namespace` 用 **`(kind, file)`** 作键（`namespace-path.py:186-189`）。基线里有：
`{"kind":"no-namespace","file":"Server/RoomServer/Program.cs","expected":"RoomServer","actual":""}`

`Program.cs` 搬到 `Apps/GameRoom/` 后键变成 `no-namespace Server/RoomServer/Apps/GameRoom/Program.cs` —— **不在基线里** → `namespace-path.py` 走 `new_items` 分支 `return EXIT_FAIL`；`--update-baseline` 对新键直接 `REFUSE`（基线只允许缩小）。且 `Program.cs` 是 **top-level statements，不能声明 `namespace`**，无法靠补 namespace 消除。

**影响面不止 `Program.cs`**：**任何带基线条目的文件，路径一变键就变**。当前 `Server/RoomServer` 相关基线条目需先清点（施工第 0 步），搬完后统一并入、再定向删旧键。

| 文件 | 现状 | 搬后处理 |
| --- | --- | --- |
| `Server/RoomServer/Program.cs` | 基线条目 `no-namespace` | → `Apps/GameRoom/Program.cs`：`--merge-baseline` 并入新键 + 定向删旧键 |
| `Server/RoomServer/Properties/AssemblyInfo.cs` | 基线条目 `no-namespace` | **不搬**（`Properties/` 在 `NON_LAYER_DIRS` 白名单）→ 键不变 |
| 其余 39 件 | 无 `no-namespace`；但若带 `namespace` 基线条目，路径变键也变 | 同批 `--merge-baseline` 并入；旧键成孤儿后定向清 |

**修法（按顺序，不可省）**：

1. **施工第 0 步**：`python scripts/gate/namespace-path.py --all --scope Server/RoomServer` + 从 `arch/namespace-path-baseline.json` 里**清点所有 `Server/RoomServer/**` 的条目**，落清单（这是「哪些键会因搬迁失效」的唯一依据）。
2. 按组搬迁 → 每组编完跑 `namespace-path.py`，预期红（报新路径条目）。
3. 全搬完后跑 `python scripts/gate/namespace-path.py --merge-baseline`（并入新键，**不删旧的**）。
4. 用一次性脚本**定向删除**「旧路径」条目（只删清单里那几条，逐条比对 `kind+file`，绝不清表）。
5. 复跑 `namespace-path.py` → 必须 exit 0；核对「除新增的 `Apps/GameRoom/Program.cs` 外，其余条目与搬迁前一致」。

**第 0 步已执行（2026-11-18，主代理实测）**：Server/RoomServer 相关基线条目**只有 2 条**（全库 871 条中）——

| 条目 | 搬后处理 |
| --- | --- |
| 
o-namespace Server/RoomServer/Program.cs | → Apps/GameRoom/Program.cs，键失效：--merge-baseline 并入新键 + 定向删旧键 |
| 
o-namespace Server/RoomServer/Properties/AssemblyInfo.cs | **不搬**（Properties/ 在 NON_LAYER_DIRS 白名单）→ 键不变，无需处理 |

其余 39 件**均无基线条目**（命名空间已正确），路径变化不产生新键。**影响面比评审估计的小，但 blocker 性质不变**（Program.cs 那条若不处理，棘轮必红且 --update-baseline REFUSE）。

**B2-2 判据改为**：「`--merge-baseline` + 定向删旧键后，`namespace-path.py` exit 0；基线条目数 = 搬迁前 199 − 旧路径条目数 + 新路径条目数；**除 `Apps/GameRoom/Program.cs`（top-level statements 永久条目）外无新增**」。

### 守卫调整（`server-arch.py`）

```python
TRANSITION_DIRS = {}                    # 归零：两个过渡目录删掉后为空
LAYERED_DEPLOYMENTS = ("Server/RoomServer",)
FEATURE_DOMAINS = frozenset({
    "Hosting", "Logging", "Metrics", "Realtime", "Access", "Storage", "Diagnostics",
})
# G2 扩到 Apps：G2 扫描面 = Core + Features(除 Logging/Metrics) + Apps（恒定生效，不设开关）
```

`G2` 实现改为：`Core/**` ∪ `Apps/**` ∪ `Features/**`（除 `Logging`/`Metrics`）出现 `Console.` 即 error，
但 **`Apps/**` 豁免非日志类控制台调用**：

```python
# Apps 面允许的控制台基础设施「调用形态」（正则，逐条全匹配）
# 注意：不能只按成员名豁免——Console.Error.WriteLine 的成员名是 Error，会放过真日志。
CONSOLE_INFRA_PATTERNS = (
    r"Console\.OutputEncoding\s*=",
    r"Console\.SetOut\s*\(",
    r"Console\.SetError\s*\(",
    r"Console\.OpenStandardOutput\s*\(",
    r"Console\.OpenStandardError\s*\(",
    r"Console\.CancelKeyPress\s*\+=",
)
# G2 判据：Core/** 与 Features/**(除 Logging/Metrics) 见 `Console.` 即报；
#           Apps/** 见 `Console.` 且不匹配上述任一形态即报（显式拒绝 Console.Out/Error/In.WriteLine）。
# 回归用例必须覆盖：Apps 里 `Console.Error.WriteLine("x")` 必须报 G2。
```

**过渡目录清理顺序（防守卫雪崩）**：`TRANSITION_DIRS = {}` 之后 `L1` 的 `allowed` 集合不再含
`Application`/`Diagnostics`，**若目录还在会立刻报「超纲顶层目录」**。故顺序必须是：
**先删空目录 → 再清守卫表 → 最后跑守卫**，不能反。已核实 `check_layers()` 对空 `TRANSITION_DIRS` 不崩
（`for name, limit in sorted({}.items())` 零迭代）。

### `HostLog.Raw` 契约

```csharp
/// <summary>
/// 逐字输出一行（不加级别/区域前缀）。供启动横幅与运维审计行使用——
/// 这些行的可见格式是部署契约（运维人工排读依赖 `[RoomServer]` 前缀（云侧脚本抓取不依赖，见 H2）），不得被日志门面改写。
/// </summary>
public static void Raw(string line);
```

- 仍进环形缓冲（诊断现场包能看到）
- `Sink` 被接管时同样透传（测试可捕获）
- 与 `Emit` 共用同一把锁

## 通用性与扩展性

- **根因**：不是「文件放错了」，而是「过渡目录成了永久居所」——B1 建立了守卫但留了 16 个文件在过渡区，没人有动力再搬。本批把过渡目录彻底删除，**从此只有三层**，放错即红。
- **复用**：守卫规则表继续是数据；本批只把 `TRANSITION_DIRS` 清空、`FEATURE_DOMAINS` 对齐实际域，判定逻辑不改。
- **`HostLog.Raw` 的通用性**：不是为 41 行特设的补丁——它是「日志门面必须能表达『这一行必须逐字出现』」的正当能力（部署契约行 ≠ 结构化日志行）。判据清晰：**运维排障与文档需要逐字保真的行（启动横幅、GM 审计行）走 `Raw`，其余走 `Info/Warn/Error`**。
- **避免硬编码**：`Raw` 不写死任何前缀；区域名 `"Boot"`/`"Gm"` 用常量。

## 测试策略

| 层 | 内容 | 先失败方式 |
| --- | --- | --- |
| Python 契约（`test_server_arch.py` 补 **2 例**） | ①`Apps/**` 出现 `Console.WriteLine` → 报 G2；②`Apps/**` 出现 `HostLog.` → 合法 exit 0 | 脚本未实现 Apps G2 → 断言失败 |
| C# 结构（`ServerArchitectureTests` 补 **3 例**） | ①`Application/`、`Diagnostics/` 目录不存在；②`Apps/GameRoom/Program.cs` 存在；③`Apps` 面零 `Console.`（反射/源码扫描） | 搬前目录存在、`Console` 在 → 红 |
| 回归 | L1 全量（除 2 条外部）、`server-arch`、`namespace-path`、Doc、`toolchain check`、两工程 build | — |
| **启动冒烟** | `--duration 1500` 跑一次，断言：退出码 0 且 stdout 含 `[RoomServer] 启动（端口`、`buildHash=`、`跑满 1500ms` | 收口改坏了输出则匹配失败 |

**运行方式**：`.workflow/config.json` 沿用 B1 配置（`L1`/`server-arch`/`server-arch-contracts`/`namespace-merge-contracts`/`doc-lane`/`build-hash-shared`/`hot-boundary`/`settings-playmode`/`toolchain-docs`/`toolchain-check`），补 1 条 `startup-smoke`。

> **关于测试留存（红线 17）**：本批新增的 2 个 Python 用例与 3 个 C# 用例是**守卫契约的永久回归面**（防结构化退化），不属于「一次性验证脚本」。按红线 17 的要求，它们在交付时需**逐条说明留存理由**（见「验收标准」末）。一次性探针（如我写的 `probe-*.py`）跑完即删。

## 验收标准

- [ ] B2-1：`Server/RoomServer/` 顶层只有 `Apps/`、`Features/`、`Core/`（+ `RoomServer.csproj`、`Properties/`）；`Application/`、`Diagnostics/` 目录**不存在**。
- [ ] B2-2：41 件全部在目标域目录；`namespace` 与路径逐段相等。**基线判据（blocker 修复后）**：`--merge-baseline` 并入新路径键 + 定向删除旧路径键后，`namespace-path.py` **exit 0**；**基线文件条目数** = 搬迁前 871 − 旧路径条目数（1：`RoomServer/Program.cs`）+ 新路径条目数（1：`Apps/GameRoom/Program.cs`）= **871 净不变**；**当前违规数（守卫输出）应仍为 199**（`Properties/AssemblyInfo.cs` 那条键未变，`Program.cs` 那条只是换了路径）。**除 `Apps/GameRoom/Program.cs`（top-level statements 永久条目）外无新增**。
- [ ] B2-3：`server-arch.py` exit 0；`TRANSITION_DIRS` 为空；`L1c` 域表与实际目录一致。
- [ ] B2-4：**`Apps/**` 零日志类 `Console`**。判据＝`grep` 出全部 `Console.` 后，**逐条按「整条调用形态」正则豁免**（`CONSOLE_INFRA_PATTERNS`：`Console\.OutputEncoding\s*=`、`Console\.SetOut\s*\(`、`Console\.SetError\s*\(`、`Console\.OpenStandard(Output|Error)\s*\(`、`Console\.CancelKeyPress\s*\+=`），**不匹配任一形态的残余计数必须为 0**。**特别注意**：`Console.Error.WriteLine(...)`／`Console.Out.WriteLine(...)`／`Console.In.ReadLine()` 的成员名虽为 `Error`/`Out`/`In`，但**形态不在白名单**，必须判红（这条要有回归用例）。`HostLog.Raw` 已新增且有调用点；41 处 `Console.WriteLine` 全部收口。
- [ ] B2-5：**启动横幅逐字不变**——`--duration 1500` 冒烟，stdout 含 `[RoomServer] 配置：`、`[RoomServer] 启动（端口`、`[RoomServer] buildHash=`、`[RoomServer] 跑满 1500ms`；退出码 0。
- [ ] B2-6：两工程 `dotnet build` 0 错误（警告不超 15/0）。
- [ ] B2-7：L1 除 2 条外部失败外全绿；`ServerArchitectureTests` 9 例全绿（6 旧 + 3 新）。
- [ ] B2-8：Doc 通过；设计 §8 G2 去掉 Apps 豁免；代码地图改真；施工进度第 9 章；`不统一路径.md` 的 Apps G2 债标结清。

- [ ] B2-9（新增·基线处理）：施工第 0 步已清点 `Server/RoomServer/**` 的全部基线条目并落清单；搬迁后 `--merge-baseline` 并入新键、**定向删除**旧路径键（逐条比对 `kind+file`，**不清表**）；复跑 `namespace-path.py` exit 0；清单里每条旧键都有「已删除」或「键未变」的记录。

**测试留存说明（红线 17：留存必须逐条经用户批准）**

本批**申请留存 5 条用例**，逐条理由如下（**需用户在验收阶段明确批准**；不批准则跑绿后删除、只把证据写进施工进度）：

| # | 用例 | 测什么 | 为何必须长期存在 | 何时失效 |
| --- | --- | --- | --- | --- |
| 1 | `test_server_arch.py::Apps 日志 Console 报 G2` | `Apps/**` 里 `Console.WriteLine` 必须报 G2 | 「Apps 收口」的唯一机制守卫；没有它，下次加一行 `Console.WriteLine` 没人知道 | 永不（G2 是设计 §8 常驻规则） |
| 2 | `test_server_arch.py::Apps 控制台基础设施不报` | `Console.OutputEncoding`/`CancelKeyPress` 等不得误报 | 防误报导致门禁不可用；固定住白名单边界 | 白名单变更时 |
| 3 | `ServerArchitectureTests::过渡目录已消失` | `Application/`、`Diagnostics/` 不存在 | 防「过渡目录成为永久居所」——B1 的 16 个文件就是这么留下的 | 永不 |
| 4 | `ServerArchitectureTests::Apps进程入口在GameRoom` | `Apps/GameRoom/Program.cs` 存在且命名空间正确 | 钉住进程入口落点（§3.1） | 永不 |
| 5 | `ServerArchitectureTests::Apps面无日志级Console` | 源码扫描 `Apps/**` 无 `Console.WriteLine`/`Write` | 与 #1 互补：脚本层 + 产物层双保险 | 永不 |

**用户批准（2026-11-18）**：用户已明确「批准」上述 5 条用例留存。留存生效，不需在跑绿后删除。

**一次性件（跑完即删，不申请留存）**：验证用的 `probe-*.py`、`read-l1b.py`、临时负向探针脚本。

## 风险与回滚

| 风险 | 发现 | 处置/回滚 |
| --- | --- | --- |
| 41 件搬迁漏改 `using` | `dotnet build` CS0246 | 编译全量判据；按组搬迁，每组编译 |
| **`Console` 收口改变 `out.log` 格式** | 启动冒烟 + 逐行比对 | 用 `HostLog.Raw` 逐字输出；冒烟断言原文；若不一致立即回退该行 |
| `HostLog.Raw` 引入新的静默分叉 | 评审 | `Raw` 与 `Emit` 共用锁与环形缓冲；用例断言两者都进缓冲 |
| 守卫中间态红 | `server-arch.py` | 按组搬完后立即更新 `TRANSITION_DIRS` + 删空目录；不跨组留红 |
| `Ops`(Metrics) 引用 `ServerLoop.LoopStats`(Hosting) 是同层耦合 | 评审 | G1 不拦（同层），但作为已知耦合记录；若评审认为应解，加只读抽象 |
| 并发方继续改 `Server/` | `git status` | 开工前确认 `Server/` 无**并发方**改动（B1 的改动算本批基线） |

**回滚**：本批不提交 git。新建文件直接删；纯本批修改的文件可 `git checkout --`；**但注意 B1 的改动也在这批文件里**（`ServerHost.cs` 等），回滚需按 hunk 反向 apply，不能整文件 checkout。
