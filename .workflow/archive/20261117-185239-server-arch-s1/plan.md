# 方案：服务端架构全量迁移（A+C+D 三批）· 等并发方完工后开工

> 运行 server-arch-s1 · 初版 2026-11-15T21:52（S1 四件先行）· **v4 重写 2026-11-16T12:2x**
> v4 变更缘由：用户 2026-11-16「可以搬大目录」+ 结构化选择 A+C+D「分三批施工，逐批验收」+「先更新方案，等并发方完工再开始」。
> 前置状态：v3 已通过三轮评审（PASS）；本轮因范围实质扩大，按 staged-delivery 变更控制「目标/范围实质变化 → rewind 回方案并重评」。

## 背景与目标

### 现状（实测，**所有数字开工前必须重测**）

上次实测：HEAD `75adf806`，工作树 199 项未提交（其中 `Server/` 7 个文件为并发方未完成改动，每个 +1 行 `using`），`dotnet build Server/RoomServer` 0 错误。

| 物理根 | 现状 |
| --- | --- |
| `Server/RoomServer/` | **46** 个 `.cs` 平铺：根 27（含 `ServerHost.cs` **1945 行**、`Program.cs` 401、`ServerHost` 依赖的 `RoomServerConfig.cs` 679）、`Application/` 12（含 `Ops.cs` 551）、`Diagnostics/` 6（含 `RoomRunEnvelope.cs` 588）、`Properties/` 1 |
| `Server/MetaServer/` | 42 个 `.cs`：`Contracts/` 11、`Host/` **16**（其中 15 个是 `namespace MetaServer`——**目录名 `Host` 未映射进命名空间**，已登记为债）、`Infrastructure/` 8、`Modules/` 7 |
| `Assets/RoomServer/Core/` | 14 个 `.cs` + `RoomServer.Runtime.asmdef/.csproj`，`namespace RoomServer.Runtime` |
| `Assets/RoomServer/Modules/` | 20 个 `.cs` + `RoomServer.Application.Runtime.asmdef/.csproj`，`namespace RoomServer.Application` |

**三条结构性现状**（方案要解决的问题）：

1. **三层目录一个都不存在**。设计 §2 的 `Apps`/`Features`/`Core` 在 `Server/` 下零落地。
2. **进程壳住在 Application 层**：`ServerLoop`（60Hz 定拍）在 `Application/`，而它按 §2.2 归 `Features/Hosting`；且它与 `ServerHost` 互相依赖（命名空间环，已登记 `类设计.md:8`）。
3. **命名规则无处可依**：`Server/` 不在 `namespace-path.py` 的 `CODE_ROOTS` 里（脚本注明「暂不纳入」），设计 §8 却要求纳入。

### 目标（可观察）

1. `Server/RoomServer/` 成为**真正的三层结构**：`Apps/GameRoom/`（进程入口与独占逻辑）、`Features/`（可复用能力 + 进程壳 + 抽象件）、`Core/`（纯机制），每个文件都有设计依据的归属。
2. `Server/MetaServer/` 目录与命名空间对齐（`Host/` 不再是「目录名不进命名空间」的例外）。
3. 双编包名与目录名按设计 §2.4 目标命名：`Core` → `Kernel`、`Modules` → `Hosting`，包名 `LiteGame.Room.{Core,Application}` → `{Kernel,Hosting}`。
4. 守卫落地：`server-arch.py`（G1/G2/G3/L1）+ `namespace-path.py` 覆盖 `Server/`，此后放错即红。
5. 每批独立通过全部门禁，行为零变化。

### 为什么必须分批（用户裁决）

用户选择「分三批施工，逐批验收」。技术上也是唯一可行路径：

- **一次性做**：46+44 个文件搬动 + 33 个测试文件 `using` 改 + 5 个 asmdef + 3 个 csproj + `pack-shared` 重打包，工作树会长时间不可编译；而**并发方此刻仍在改 `Server/`**，撞车概率接近必然。
- **分批**：每批结束后工作树可编译、门禁可跑、可回滚；下一批在干净基点上前进。

## 需求澄清与假设

- 用户已确认：
  - 2026-11-15：「开始服务器的架构迁移，主代理调度验收，子代理施工和测试」→ 施工/测试用子代理，验收与推进由主代理。
  - 2026-11-16：「可以搬大目录」→ 范围扩到大目录搬迁。
  - 2026-11-16：结构化选择 **A + C + D**，且「**分三批施工，逐批验收**」。
  - 2026-11-16：「**先更新方案，等并发方完工再开始**」→ 本轮只更新方案，不开工。
- 采用假设：
  - **H1** `Assets/RoomServer` **不在** BuildHash 源集（已实测 `SHARED_TARGETS` 列表不含它）→ D 项改名不触发 BuildHash 常量变化，但**必须重打双编包**（`pack-shared.py --ensure`）。
  - **H2** Unity 侧不引用任何**宿主**类型（`LocalServerTransport` 只引用内核 `RoomRuntime`）→ A 项搬宿主不影响客户端编译。
  - **H3** `Assets/RoomServer` 被 Unity 侧 4 个 asmdef 与 `HybridCLRTool` 引用 → D 项必须同步改这些引用，否则 Unity 编译断。
  - **H4** 三批**串行**，不并行（同一 `Server/` 树、同一双编包，并行必然冲突）。
  - **H5** 本运行**不提交 git**（工作树有并发方的改动，混提交会污染）；三批各自留下可回滚点（补丁留底）。

## 范围与非目标

### 三批划分

| 批 | 内容 | 为什么这个顺序 |
| --- | --- | --- |
| **B1 · 守卫与地基** | ① `server-arch.py` 新增（G1/G2/G3/L1/L1b/L1c）并接 L1；② `namespace-path.py` 覆盖 `Server/` 三根 + `--merge-baseline` 并入不删；③ **四件先行归位**（时钟端口→`Core/Clock`、`HostLog`→`Features/Logging`、`MetricsHttpListener`→`Features/Metrics`、`ServerLoop`→`Features/Hosting`）+ 解命名空间环 | 先把「放错会红」的机制立起来，并把已登记的环解掉；后续大搬迁每一步都有守卫兜底 |
| **B2 · RoomServer 三层化（A）** | 剩余 42 个文件全部归位：`Application/` 与 `Diagnostics/` 清空、根目录清空，`Program.cs`+`HostAssembly.cs` 进 `Apps/GameRoom/` | 在 B1 的守卫下做，任何放错立刻红；也是工作量最大的一批 |
| **B3 · MetaServer 重排 + 双编包改名（C+D）** | ① MetaServer `Host/` 16 文件重排（命名空间与路径对齐）；② `Assets/RoomServer/Core`→`Kernel`、`Modules`→`Hosting`，包名 `{Core,Application}`→`{Kernel,Hosting}`，同步 asmdef/csproj/`pack-shared`/`ScanTargets`/Unity 引用/33 个测试文件 | C 和 D 都动「双编/跨工程」面，且都要重打包 + 多面同步；放最后，前面两批把 `Server/` 结构稳定后再动共享面 |

### B2 的归属判定（每件按设计表，逐条给依据）

`Server/RoomServer` 剩余 42 件（B1 已搬 4 件）→ 目标归属。判据：设计 §2.1（Core 准入）、§2.2（进程壳/日志/指标归 Features）、§3.1（只在一个进程用 → `Apps/<进程>/`）、§3.4（Features 按能力域）、§4.6（八件抽象件）。

| 目标 | 文件 | 依据 |
| --- | --- | --- |
| **`Apps/GameRoom/`** | `Program.cs`、`HostAssembly.cs` | §3.1「一个部署物的入口与独占逻辑」；组合根是部署物独占 |
| | `ServerHost.cs`(1945)、`RoomServerConfig.cs`(679)、`HostTuning.cs`、`RoomRegistry.cs`、`RoomInstance.cs`、`RoomWorkerPool.cs`、`RoomWorkerDriver.cs`、`PendingDisconnectQueue.cs`、`ServerMapCatalog.cs`、`ServerMapLoader.cs`、`ServerTableLoader.cs`、`InboundHandlers.cs`、`InboundJoinHandlers.cs`、`InboundReconnectHandlers.cs`、`InboundPorts.cs`、`LobbyRegistrationClient.cs`、`GmHttpListener.cs`、`SettlementRewardPolicy.cs` | 均为**单一进程（GameRoom）**独占的编排/装载/入站面（§3.1）；`Features` 准入要求「已经或确定会被 ≥2 个进程使用」，这些件目前只有 GameRoom 用 |
| **`Features/Realtime/`** | `Application/RoomMailbox.cs`(286)、`RoomMailboxMessages.cs`(233) | 邮箱/消息形状＝§4.6 P1 `Actor` / P2 `Pump` 的落点域「Realtime」 |
| **`Features/Access/`** | `Application/RateLimiter.cs`(205)、`JoinAdmissionGate.cs`(156) | §4.6 P7 `RateLimiter` 所在域「Access」；准入闸门同域 |
| **`Features/Storage/`** | `SettlementOutbox.cs`(419)、`SettlementSubmitService.cs`(277)、`HttpSubmitWorker.cs`(141)、`HttpWorkerSupport.cs`(49) | §4.6 P6 `Outbox`「有界追加 + 幂等键 + 重启续投」正是这四件的职责 |
| **`Features/Access/`（会话与重连）** | `Application/SessionManager.cs`、`ReconnectService.cs`、`ReconnectResponder.cs`、`TransportRemoteAddress.cs` | 《商业级总设计》§18「会话与重连票据 → `Features/Access` 或双编编排」 |
| **`Features/Diagnostics/`** | `Diagnostics/` 6 件（`CrashCapture`/`RoomDiagnosticsOptions`/`RoomDiagnosticsService`/`RoomReplayRunner`/`RoomRunEnvelope`/`RoomRunStore`） | **有两个真实消费者**：GameRoom（`ServerHost`/`RoomInstance` 现场包与录制）与 **ReplayTool（独立部署物）**——`ReplayTool/Program.cs:57` 用 `RoomRunCodec.Decode`、`:95` 用 `RoomReplayRunner.ReplayEnvelope`。这正符合 §2.1「已经或确定会被 ≥2 个进程使用」→ 归 `Features` 成立 |
| **不搬：`Server/ReplayTool/`** | `Server/ReplayTool/Program.cs`（独立部署物） | **本方案不搬 ReplayTool**（它不属于 `Server/RoomServer` 的三层）。B2-1 的「顶层只剩 Apps/Features/Core」只约束 `Server/RoomServer`，不约束 `Server/ReplayTool/`。依赖形态见 §3.6 |
| **`Features/Metrics/`** | `Application/Ops.cs`(551) | Ops 是指标单源（`FormatMetrics` 被 `/metrics` 消费） |
| **`Apps/GameRoom/`（改判）** | `RoomBroadcastSeat.cs`、`Application/GmAction.cs` | **评审改判**：`RoomBroadcastSeat` 只有 43 行，是 `Assets/RoomServer/Modules/IBroadcastSeat.cs`（内核接口）的本地席位槽实现，放 `Features` 会造成「内核接口实现落在 Features」的倒挂；`GmAction` 唯一消费者是 `GmHttpListener`（Apps）+ `ServerHost`（Apps），按 §3.1「只在一个进程内使用 → `Apps/<进程>/`」应回落 Apps。**`Features/Messaging/` 域因此在本方案中为空，不登记** |

> **本表只列 B2 要搬的件**。B1 已搬走的两件（`Application/ServerClockPorts.cs` → `Core/Clock/ClockPorts.cs`、`Application/ServerLoop.cs` → `Features/Hosting/ServerLoop.cs`）不在本表；B1 后 `Application/` 剩 **10** 件，全部在上表内。

> **归属已定案，不留「施工时再定」**：评审指出原方案有 3 处「开工时定」（`GmAction`、`Properties/`、`GmHttpListener`）。本版全部定案——`GmAction` 与 `RoomBroadcastSeat` 回落 `Apps/GameRoom`（见上表改判行）；`GmHttpListener` 按 §3.1 归 `Apps/GameRoom`（唯一消费者是进程入口）；`Properties/AssemblyInfo.cs` 随工程落 `Server/RoomServer/Properties/`（**非层，不进任何三层目录**，由 L1b 按 `Properties` 白名单放行）。

`Application/` 与 `Diagnostics/` 清空后**删除这两个过渡目录**；根目录只剩 `RoomServer.csproj`、`Properties/`、`Apps/`、`Features/`、`Core/`。

### B3-C：MetaServer 重排

- `Host/` 16 个文件 → `Apps/Meta/`，命名空间 `MetaServer.Host`（**目录名进命名空间**，修掉已登记的「Host 不映射」债）。
- `Program.cs`（无 namespace，顶层语句）留在 `Apps/Meta/Program.cs`，作为永久 AR1 基线条目（原因写进基线说明）。
- `Contracts/`、`Infrastructure/`、`Modules/` 本批**不动**（它们的命名空间已与路径一致）。
- `SettlementSampleUseCase.cs` 住 `Infrastructure/` 却叫 UseCase（已登记债）——**不在本批**，避免把「重排」与「职责再判」混在一起。

### B3-D：双编包改名

| 现 | 目标 |
| --- | --- |
| `Assets/RoomServer/Core/` | `Assets/RoomServer/Kernel/` |
| `Assets/RoomServer/Modules/` | `Assets/RoomServer/Hosting/` |
| 程序集 `RoomServer.Runtime` | `RoomServer.Kernel` |
| 程序集 `RoomServer.Application.Runtime` | `RoomServer.Hosting` |
| 命名空间 `RoomServer.Runtime` | `RoomServer.Kernel` |
| 命名空间 `RoomServer.Application` | `RoomServer.Hosting` |
| 包名 `LiteGame.Room.Core` | `LiteGame.Room.Kernel` |
| 包名 `LiteGame.Room.Application` | `LiteGame.Room.Hosting` |

**必须同批改的引用面**（已实测）：

| 面 | 处 |
| --- | --- |
| `Assets/RoomServer/*/.*asmdef`（name/rootNamespace/references） | 2 |
| `Assets/RoomServer/*/*.csproj`（PackageId/ProjectReference/注释） | 2 |
| Unity asmdef 引用 | `LiteGame.Adapters.Dev.asmdef`(2 行)、`LiteGame.EditModeTests.asmdef`(1)、`LiteGame.UI.PlayModeTests.asmdef`(1) |
| `HybridCLRTool.cs` 热更程序集名单 | 2 行 |
| `ScanTargets.cs`（`ServerAssemblyNames`、`SharedAssemblyDefs`、`ServerHostProjects` 相邻） | 4 处 |
| `scripts/build/pack-shared.py`（PACKAGES 表 + 头注释） | 4 处 |
| `Tests/MetaServer.Tests.csproj`（ProjectReference 路径） | 1 |
| `Tests/LiteNet.Tests` / `MetaServer.Integration.Tests` 的 `using RoomServer.Runtime/Application` | **33 个测试文件**（`using RoomServer.Application`，实测） |
| `Tests/LiteNet.Tests/RoomServerConfigTests.cs:49` 等全限定名 | 若干 |
| `Server/MetaServer/Contracts/Auth/AccessTokenFormat.cs` 的全限定 `RoomServer.Application.Base64Url` | **4 处**（159/160/162/163，含 2 条 XML 注释） |
| `Tests/Tests.slnx`（三个工程路径） | 4 处 |
| `SharedPackages.props`（头注释里的旧包名） | 1 处 |
| `Server/RoomServer/RoomServer.csproj`（两条 PackageReference） | 2 处 |
| `Assets/RoomServer/**` 自身源文件（`namespace` 与跨包 `using`） | 34 个文件 |
| `Assets/LiteGame/Adapters/Dev/LocalServer/LocalServerTransport.cs` + `LocalTestOverrides.cs` | 4 处 |
| `Assets/Tests/EditMode/**`（握手用例 + GameEntry 断言 + 2 个 asmdef） | 4 处 |
| `deploy/Dockerfile.*`、`scripts/build/build-plan.py`、`scripts/_gm_contract.py` | 路径是工程目录，**不受包改名影响**（核对结论，非改动项） |
| `ProjectSettings/HybridCLRSettings.asset:26,27`（`hotUpdateAssemblies` 两条） | **入库序列化资产 → 必须走 unity-pipeline CLI 改**（红线 4） |
| `Assets/Tests/EditMode/Platform/GameEntryEditModeTests.cs:506`（两处**字符串字面量**断言） | 1 处（不在 34 个 using 文件内，改名后必红） |
| `scripts/codegen/gen-build-hash.py` 的 `META_EXTRA_FILES` 3 条 + `META_OUT_FILE` 1 条 | 4 处 |
| `scripts/gate/toolchain.json`（`BuildHash.g.cs` 已生成路径 2 条） | 2 处 |
| `scripts/tests/test_generated_artifacts.py:50`（`BuildHash.g.cs` 路径映射） | 1 处 |
| **全仓实测合计** | **192 个文件命中旧名**（`git grep -l -E` 排除 bin/obj/.dotnet/__pycache__；第五轮评审独立复算同为 192） |

**BuildHash**：`Assets/RoomServer` 不在 `SHARED_TARGETS`/`SHARED_LINK_FILES`（已实测）→ **共享常量不变**，`--check-shared` 应继续通过。但 `META_TARGETS = ['Server/MetaServer']` 覆盖整个 MetaServer 目录——**C 项重排目录后必须重跑 `build-hash` 重录 Meta 常量**（否则发布 Meta 前 `--check` 会红）。

**Meta 构建身份（C 项硬漏项，评审补）**：
- `META_TARGETS = ['Server/MetaServer']` 覆盖**整个 MetaServer 目录树**。C 项把 `Host/` 16 件搬到 `Apps/Meta/` 后，**每个文件的相对路径都变** → Meta 摘要必变 → 必须**全跑 `python scripts/codegen/toolbox.py build-hash`**（不是只 `--check`）。
- 生成物路径 `META_OUT_FILE = 'Server/MetaServer/Host/BuildHash.g.cs'`（`gen-build-hash.py:141`）**随 `Host/` 目录消失而失效**，必须同批改为 `Server/MetaServer/Apps/Meta/BuildHash.g.cs`。
- 同步改引用该路径的面：`scripts/gate/toolchain.json:510,632`、`scripts/tests/test_generated_artifacts.py:50`、`gen-build-hash.py:39`（头部注释）。
- **`META_EXTRA_FILES` 3 条会 fail-fast**（脚本自己报「清单写错/文件被重构掉」）：`Assets/RoomServer/Modules/JoinTicketFormat.cs`、`Assets/RoomServer/Modules/Base64Url.cs`、`Assets/RoomServer/Core/MatchStateMachine.cs`（`gen-build-hash.py:102/106/107`）→ D 项改名后必须改成 `Assets/RoomServer/Hosting/...`、`Assets/RoomServer/Kernel/...`。

**双编包重打与旧包清理（实测补充）**：
- `pack-shared.py --ensure` 必须重跑；包 id 变了 → 新包落 `LiteGame.Room.Kernel.0.1.0.nupkg` / `LiteGame.Room.Hosting.0.1.0.nupkg`。
- `LocalPackages/` 现存旧包 5 件（含 `LiteGame.Room.Core.0.1.0.nupkg`、`LiteGame.Room.Application.0.1.0.nupkg`）→ **必须删除旧包**；`LocalPackages/` 在 `.gitignore:285`（不入库，可安全删）。
- `SharedPackages.props` 的 `LiteGameSharedVersion` 当前 `0.1.0`：**包 id 变化即新包，版本号不需要递增**——守卫 `SharedPackageVersionPinTests` 只校验「`PackageReference` 的 Version 等于 `LiteGameSharedVersion`」，不校验 PackageId 清单，所以改名不触发该用例。但其头注释（第 4 行）列的旧包名必须同步改。真正风险只在 `LocalPackages/` 残留的旧 `.nupkg` 会被 `pack-shared.py --check` 的 glob 当成「现有包」——**清旧包是 B3-4 的硬前提**。
- NuGet 全局缓存需清理旧包目录，否则可能命中旧 dll（`pack-shared.py` 已有 `purge_nuget_cache`）。

### 3.6 ReplayTool 依赖形态（B2 定案；本方案全程不触碰 ReplayTool 工程）

**问题**：`ReplayTool` 是独立 exe，但只引用 `RoomServer.csproj` 整个工程。B2 把 `ServerHost.cs` 等移进 `Apps/GameRoom/` 后，ReplayTool 引它 = **横穿整个 Apps 层**，而 G1 只判「`Core`/`Features` 不准引用 `Apps`」——这个反向穿层守卫看不见。

**倒挂范围（实测不止 Diagnostics）**：`ReplayTool/Program.cs:57` 用 `RoomRunCodec.Decode`、`:95` 用 `RoomReplayRunner.ReplayEnvelope`（Diagnostics 6 件）；**另有 `:86` 用 `ServerTableLoader.LoadFromRepo()`**——而 `ServerTableLoader` 本方案判给 `Apps/GameRoom/`。即倒挂 = **Diagnostics + 表装载**两类。

**定案（B2 采用，写入本方案）**：

| 项 | 决定 |
| --- | --- |
| Diagnostics 6 件的归属 | `Features/Diagnostics/`（判据：≥2 个进程使用——GameRoom + ReplayTool，已实测） |
| ReplayTool 的引用方式 | **B2 期间保持 `ReplayTool.csproj` 现有单条 `ProjectReference RoomServer.csproj` 不变**（零改动、零风险）；B2-3 归属复核表里标注「ReplayTool 经 RoomServer 间接消费 Diagnostics，属已知倒挂」 |
| 何时消除倒挂 | **不在本方案**；作为独立结构项登记（`Docs/审计/服务端/登记/类设计.md` 已有一条「ReplayTool 引用整个宿主工程」的债，本方案在其上追加「B2 后该债从『拖依赖』升级为『横穿 Apps』」） |
| 复活条件 | 抽出 `LiteGame.Room.Diagnostics` 独立库（Diagnostics 6 件 + 其依赖的 `RoomRunEnvelope` 形状），ReplayTool 与 GameRoom 各自引用；**触发条件＝Diagnostics 出现第三个消费者，或 ReplayTool 需要独立发布** |
| 本方案的反向承诺 | **不把 ReplayTool 搬进 `Server/RoomServer/Apps/`**（它是独立部署物，属 `Server/ReplayTool/`），也不为它新增工程 |

### 非目标

| 不做 | 理由 | 复活条件 |
| --- | --- | --- |
| 八件抽象件的实装 | 本方案是**结构与守卫**，不是能力建设；§4.6 要求收敛既有重复而非预建 | 出现第二个真实消费者时按 §7 扩展点表新增 |
| `SettlementSampleUseCase` 从 `Infrastructure/` 迁出 | 「重排」与「职责再判」两件事混在一起会放大回归面 | 单独立项；触发条件＝Meta 侧有独立结构批 |
| 顺手修 `namespace-path` 的 124 条已解决偏差 | 与本次迁移无关 | 单独立「基线校正」项；触发条件＝需要收紧时 |
| 提交 git / 推送 / 部署 / 发布 | 工作树含并发方改动 | 用户明确要求时 |

## 现状与约束

- **并发方约束（本方案最重要的一条）**：开工前 `Server/` 必须**无未提交改动**且 `dotnet build` 0 错。实测 2026-11-16 时 `Server/` 仍有 7 个文件被并发方改着（每个 +1 行 `using`）——**这正是用户要求「等并发方完工再开始」的直接原因**。
- 路径＝命名空间（AR1）：搬文件必须同批改 `namespace` 与全部 `using`。
- 语义零变化：fail-closed 清单、排空 5 步、60Hz 证据、释放序、`HostLog` 环形缓冲、`/metrics` 与 GM 启停条件。
- 依赖方向：`Core` 不持回调/生命周期/进程形状；`Features` 不引 `Apps`。
- **不得 `git checkout --` 任何目标文件**（回滚只用反向 `git apply`）。
- 双编红线：`Assets/**` 的 asmdef 引用名一改，Unity 侧编译立刻断——B3 必须一次性改齐 5 个 asmdef + `HybridCLRTool`，中途不可分步提交。

## 候选方案与取舍

| 方案 | 思路 | 优点 | 代价 | 结论 |
| --- | --- | --- | --- | --- |
| **三批串行（B1 守卫 → B2 RoomServer → B3 Meta+改名）** | 每批一个可验收单元 | 每批可编译可回滚；守卫先立，后续有兜底；C/D 的连锁面最后集中处理 | 三轮评审 + 三批施工，周期长 | **采用（用户选择）** |
| 一次全做 | 46+44 文件 + 改名一次完成 | 总时间短 | 工作树长时间不可编译；与并发方撞车必然；失败时无法定位是哪一步坏的 | 不采用 |
| 只做 A，C/D 留后 | 最小范围 | 风险最低 | 不满足用户明确选择 | 被用户否决 |
| B3 先做改名再做 Meta 重排 | 分开两个双编批 | 粒度更细 | 改名会同时动 `Assets/RoomServer` 与 34 个测试引用，Meta 重排只动 `Server/MetaServer`——**两者无耦合，拆开反而多一轮打包** | 合并为一批 |

## 设计要点

### 终态目录（三批全部完成后）

```text
Server/RoomServer/              namespace 前缀 RoomServer
├─ Apps/GameRoom/               RoomServer.Apps.GameRoom        进程入口与独占编排
│   ├─ Program.cs · HostAssembly.cs · ServerHost.cs · RoomServerConfig.cs …
├─ Features/
│   ├─ Hosting/                 RoomServer.Features.Hosting     60Hz 进程壳
│   ├─ Logging/                 RoomServer.Features.Logging     日志门面与出口
│   ├─ Metrics/                 RoomServer.Features.Metrics     指标（Ops + /metrics）
│   ├─ Realtime/                RoomServer.Features.Realtime    Mailbox / 消息形状
│   ├─ Access/                  RoomServer.Features.Access      限流 / 准入 / 会话 / 重连
│   ├─ Storage/                 RoomServer.Features.Storage     Outbox / 结算提交
│   └─ Diagnostics/             RoomServer.Features.Diagnostics 回放 / 现场包
└─ Core/Clock/                  RoomServer.Core.Clock           单调时钟端口

Server/MetaServer/
├─ Apps/Meta/                   MetaServer.Host                 进程入口与端点
├─ Contracts/ · Infrastructure/ · Modules/                     不动

Assets/RoomServer/
├─ Kernel/                      RoomServer.Kernel               程序集 RoomServer.Kernel / 包 LiteGame.Room.Kernel
└─ Hosting/                     RoomServer.Hosting              程序集 RoomServer.Hosting / 包 LiteGame.Room.Hosting
```

### 守卫（`server-arch.py`，B1 落地，B2/B3 全程生效）

| # | 规则 | 判据 |
| --- | --- | --- |
| L1 | 层目录准入 | 仅 `LAYERED` 部署物（`Server/RoomServer`、B3 后 `Server/MetaServer`）：顶层只允许 `Apps`/`Features`/`Core` + 过渡目录；**只判超纲，不判必需层缺失** |
| L1b | 过渡目录棘轮 | 各批的过渡目录 `.cs` 数 **≤** 登记上限（B1：Application 12 / Diagnostics 6；B2 完成后 Application/Diagnostics 上限归零并删目录）。**`Properties/` 走白名单放行、不计入过渡棘轮**（它是工程属性文件目录，非三层之一，永久存在） |
| L1c | `Features/` 一级登记表 | 只允许登记过的域（B1：Hosting/Logging/Metrics；B2 增补 Realtime/Access/Storage/Diagnostics）。**`Messaging` 不登记**——`GmAction`/`RoomBroadcastSeat` 已改判回落 `Apps/GameRoom`，该域为空 |
| G1 | 单向下行（只判上层类型名） | `Core/**` 不得出现 `RoomServer.Features.*`/`RoomServer.Apps.*`/`ServerHost`；`Features/**` 不得出现 `RoomServer.Apps.*` |
| G2 | 出口单源（分层） | `Core/**` 零 `Console.`；`Features/**` 除 `Logging`/`Metrics` 零 `Console.`；**B2 起 `Apps/**` 也纳入**（届时 `Program.cs` 的 Console 收口到 `HostLog`，与运维日志口径同批核对） |
| G3 | 无归属容器 | `Features/**` 任意深度不得出现 `Utils`/`Common`/`Helpers`/`Services` |

**G1 实现口径**：单遍字符状态机剥 `//`、`/* */`、`"…"`、`@"…"`、`$"…"`、`$@"…"`、`"""…"""`。承诺口径为「上层**类型名**零出现」，不宣称抓得住一切回调。

**B2 的 G2 扩展：先决策、后验收（评审修正）**：`Program.cs` 26 处 + `ServerHost` GM 9 处 + `GmHttpListener` 10 处 `Console.WriteLine` 收口会改变运维可见日志行（云侧 `out.log` 抓取口径）。

- **决策点写进 B2 开工硬前提**（不是施工中二选一）：B2 开工前必须记录「G2 对 `Apps/**` 取 A（纳入并收口）还是 B（豁免并挂 B4 批次号）」，决策结果写入施工记录。
- **验收判据改为**：B2-4 = 「`server-arch.py` 对 `Apps/**` 的 G2 状态 **与本批决策记录一致**」，而不是「G2 全绿」。这样 A/B 两条路都可判定，但**不能两边都算过**（决策记录只有一种）。
- 默认建议 A（纳入并收口），理由：设计 §8 的 G2 最终形态就是全覆盖，越晚收口越难；但需与运维确认 `out.log` 抓取口径。

**B1 中间态规则（正文，非修订表）**：B1 结束时 `Application/` 还剩 10 件、根目录还剩 20+ 件，它们会引用 `Features.Hosting.ServerLoop` 与 `Features.Logging.HostLog`。两条硬约束：

1. **A2（解环）与 `ServerLoop` 搬迁必须在同一批完成**，不允许先搬后解环——否则 `Features/Hosting/ServerLoop.cs` 里那个接受 `ServerHost` 的构造会让 G1（`Features/**` 不得出现 `ServerHost`）当场红。A2 的判据（`ServerLoop` 无接受 `ServerHost` 的构造）与「四件归位」是**同一批的两项，不能拆开验收**。
2. **`Application/` 与工程根目录在 B1 期间登记为「过渡目录」，L1c 对过渡目录放行其对 `Features.*` 的引用**；G1 只判 `Core/**` 与 `Features/**` 的内部引用，不判过渡目录。B2 清空过渡目录后，该放行项随之归零（L1c 登记表删除对应项）。

### 基线重采（B1，沿用 v3 结论）

- HEAD 基线 **854 条**，实算 **730 条**，**124 条已合法解决但未重采** → 不删基线。
- `namespace-path.py` 加 `--merge-baseline`：并入不删，并集 = 854 + Server 侧 17 = **871**（已由三轮评审在临时副本实测）。
- 3 条永久 no-namespace 条目逐条点名：`Server/RoomServer/Program.cs`、`Server/MetaServer/Host/Program.cs`（B3 后 → `Apps/Meta/Program.cs`）、`Server/RoomServer/Properties/AssemblyInfo.cs`——顶层语句入口 ×2 + 程序集特性文件 ×1，AR1 永不可满足。

> **关于「14 条 / 17 条」的口径**：`Server/` 当前不在 `namespace-path.py` 的 `CODE_ROOTS`（脚本明写「暂不纳入」），所以现在**无法用命令复算**这两个数字——它们是**纳入后首跑的推算值**。B1 落地 `CODE_ROOTS` 后必须用 `python scripts/gate/namespace-path.py --all --scope Server/RoomServer` 实测回填，以实测为准。 **注意**：`--scope` 过滤发生在 `CODE_ROOTS` 剪枝之后，B1 落地 `CODE_ROOTS` **之前**跑该命令会得到 `scanned 0 file(s)`（假绿）——判据必须同时要求 **`scanned > 0`**，或改用 `--json` 落盘后核对条目数。

## 通用性与扩展性

- **根因**：设计裁决与代码之间没有任何机制面——不仅有「文件放错」，更严重的是**放错了没有任何东西会红**。三批的产出重心始终是「可执行判据 + 用判据把既有违反清掉」。
- **复用**：守卫规则表/过渡目录表/Features 域表全是数据；B2、B3 只需增删表项，判定逻辑不改。
- **扩展**：新增能力域不改脚本；新增部署物只需在 `LAYERED`/`namespace-only` 表里登记一次。
- **防退化的机制**：守卫自带契约用例（8 类违规必红 + 6 类误报陷阱必绿 + 3 类正向不误报）；规则被改坏即红。这条针对的正是本仓库已发生过的「扫描脚本静默失效」（`ScanTargets.cs` 登记表陈旧守卫即同源动机；124 条基线偏差也是同类问题）。

## 测试策略

| 层 | 内容 | 先失败方式 |
| --- | --- | --- |
| Python 守卫契约（B1，`test_server_arch.py` **10 例**） | 合法三层绿；8 类违规（G1×2/G2×2/G3/L1/L1b/L1c）各红并报对规则号；6 类误报陷阱绿（注释/块注释/`"/*"`/`@"…"`/`$"…"`/raw string）；3 类正向不误报（过渡目录减少/MetaServer 现状/`Apps` 不存在） | 脚本不存在 → 断言失败 |
| Python 基线合并契约（B1，`test_namespace_baseline_merge.py` **3 例**） | 并入不删 / 已解决条目保留 / `旧 ⊆ 新` 且新增可见 | 新参数不存在 → 断言失败 |
| C# 结构（B1 `ServerArchitectureTests.cs` **6 例**，反射驱动） | 四件在目标命名空间 / 旧命名空间 null / `ServerLoop` 无 `ServerHost` 构造 / `LoopStats` setter 非 public / 四旧路径消失 + 四新目录存在 / `CODE_ROOTS` 含 Server | 反射断言失败（编译通过、断言红） |
| C# 结构（B2 追加） | `Application/`、`Diagnostics/` 目录不存在；`Apps/GameRoom/Program.cs` 存在；全部文件命名空间与路径逐段相等（复用 `namespace-path`） | 同上 |
| C# 结构（B3 追加） | `Assets/RoomServer/Kernel`、`Hosting` 存在；程序集名 `RoomServer.Kernel/Hosting`；旧名不再可加载 | 同上 |
| 回归（每批） | L1 全量；Doc；`toolchain.py check`；两工程 `dotnet build`；`pack-shared --ensure`（B3）；`scripts/tests` failures/errors 不增 | — |

**运行方式**：`.workflow/config.json` 已配 `server-arch`、`server-arch-contracts`、`toolchain-check`、`L1`、`red_commands`；B2/B3 追加各自的 `red_commands`（结构用例）。

## 验收标准

> 数字一律「开工前当场实测」为准。

### B1（守卫与地基）

- [ ] A1：四件归位（`Core/Clock/ClockPorts.cs`、`Features/Hosting/ServerLoop.cs`、`Features/Logging/HostLog.cs`、`Features/Metrics/MetricsHttpListener.cs`），命名空间为 `RoomServer.Core.Clock` / `RoomServer.Features.{Hosting,Logging,Metrics}`；四个旧位置零残留。
- [ ] A2：`ServerLoop` 无接受 `ServerHost` 的构造；`ServerHost.LoopStats` setter 非 public；`Features/Hosting` 不含 `ServerHost` 类型名。
- [ ] A3：`server-arch.py` 现行树 exit 0；8 类违规各红、6 类陷阱绿、3 类正向不误报（临时树契约用例证明）；摘掉 `server-arch` 后 L1 输出不再出现 `quality/server-arch` 段。
- [ ] A4：`test.py --suite L1` 通过，总数 = 开工前实测 + 本批新增 C# 用例数，0 失败 0 跳过，无既有 `[Fact]` 删除、无新增 Skip。
- [ ] A5：`namespace-path.py` 通过；`CODE_ROOTS` 含 Server 三根；基线 `--merge-baseline` 后满足：**HEAD 854 ⊆ 新集**、新增恰 Server 侧 **17** 条、**124 条已解决条目仍在**；3 条永久条目已说明。
- [ ] A6：`toolchain.py check` 告警 ≤ 开工前实测；`toolchain.json` 含 `quality.server-arch`。
- [ ] A7：两工程 `dotnet build` 0 错误，警告不超开工前实测。
- [ ] A8：Doc 套件通过；设计 §2.3 落结论 A（含 B 复活条件）、§8 G2 分层口径、代码地图 `:154` 改真、`类设计.md:8` 标结清 + 归档、施工进度新增一章。
- [ ] A9：宿主链路 7 份用例全绿，diff 只允许构造调用改写（lambda 体与断言一字不改）。
- [ ] A10：`scripts/tests` discover 的 failures/errors 不因本批增加。

### B2（RoomServer 三层化）

- [ ] B2-1：`Server/RoomServer/` 顶层只剩 `Apps/`、`Features/`、`Core/` 与 `.csproj`/`Properties`；`Application/`、`Diagnostics/` 目录已删除。
- [ ] B2-2：46 个 `.cs` 全部落在目标域目录内，`namespace` 与路径逐段相等；`namespace-path` 对 `Server/RoomServer` **14 条 namespace 违规全部修掉**，**3 条 no-namespace 永久条目豁免**（两个顶层语句 `Program.cs` + 一个 `AssemblyInfo.cs`）——「严格 0 = 14 修掉 + 3 豁免」，不是「基线条目不许动」。
- [ ] B2-3：每件归属有书面依据（§3.2 表 + 施工时逐件消费者清单），主代理复核通过。
- [ ] B2-4：`server-arch.py` exit 0；L1b 过渡棘轮归零、L1c 域表已登记；G1/G3 全绿；**G2 对 `Apps/**` 的状态与本批「开工前决策记录」一致**（决策取 A＝纳入并收口 → 必须全绿；取 B＝豁免并挂 B4 批次号 → `Apps/**` 不在 G2 扫描面）。
- [ ] B2-5：L1 全量通过（用例数 = 开工前实测），宿主链路 7 份用例全绿，**无断言修改、无新增 skip**。
- [ ] B2-6：两工程 0 错误；Doc 通过；施工进度回写本批。
- [ ] B2-7：`Program.cs`/`HostAssembly.cs` 迁入 `Apps/GameRoom/` 后**启动行为不变**（跑一次 `--duration` 验收形态，退出码 0、启动横幅字段齐全）。

### B3（MetaServer 重排 + 双编包改名）

- [ ] B3-1：`Server/MetaServer/Host/` 不存在；16 个文件在 `Apps/Meta/`，命名空间 `MetaServer.Host`（`Program.cs` 除外，无 namespace）；`namespace-path` 对 MetaServer 严格 0 违规（除 3 条永久条目）。
- [ ] B3-2：`Assets/RoomServer/Core`、`Modules` 不存在；`Kernel`、`Hosting` 存在；程序集名 `RoomServer.Kernel`/`RoomServer.Hosting`，包名 `LiteGame.Room.Kernel`/`LiteGame.Room.Hosting`。
- [ ] B3-3：5 个 Unity asmdef + `HybridCLRTool` + `HybridCLRSettings.asset` + `ScanTargets` + `pack-shared` + `Tests.slnx` + **33 个 `using RoomServer.Application` 测试文件**（实测）+**65 个 Tests 内旧名文件**（实测）引用全部改齐；`grep` 旧名在非构建产物中 **0 命中**，词表必须含**四个**名字：`RoomServer.Runtime`、`RoomServer.Application`、**`RoomServer.Application.Runtime`**、**`RoomServer.Runtime.csproj`**、`LiteGame.Room.Core`、`LiteGame.Room.Application`（只写前两个会漏掉 asmdef/asset 里的程序集全名，判据永不成立）。
- [ ] B3-4：`pack-shared.py --ensure` 成功，`LocalPackages/` 旧包已清理；`build-hash --check-shared` 通过（常量不变，已实测不在源集）。
- [ ] B3-5：L1 全量通过；两工程 0 错误；Doc 通过；Unity 侧编译由 **L2 门禁**或等价命令证明不断（若本机无 Unity，如实记录该项未验证）。
- [ ] B3-6：Meta 启动行为不变——走现有 `Tests/MetaServer.Integration.Tests`（仓内 7 个用例）或 `MetaServer.Tests` 全绿；**不依赖 `--help`**（`MetaHost.ParseCliOverrides` 只认 `--bind`，传未知参数直接报错，没有 help 路径）。

**范围声明**：不做八件抽象件、不动 `SettlementSampleUseCase`、不顺手修 124 条基线偏差、不提交 git/推送/部署。

## 风险与回滚

| 风险 | 影响批 | 发现 | 处置/回滚 |
| --- | --- | --- | --- |
| **并发方仍在改 `Server/`** | 全部 | 开工前 `git status -- Server/` + build | **开工硬前提**：`Server/` 无未提交改动且 build 0 错。否则不开工（用户已要求等完工） |
| 一次性搬 42 文件漏改 `using` | B2 | `dotnet build` CS0246 | 编译是全量判据；逐文件机械替换 + 全量 build |
| 归属判错（如 `GmAction` 该在 `Apps` 却在 `Features`） | B2 | 主代理逐件复核消费者清单 | 搬错代价是再搬一次（同批内可改）；守卫 G1 会在跨层引用时红 |
| `Program.cs` Console 收口改运维日志格式 | B2 | 云侧 `out.log` 抓取口径核对 | 不接受则该 G2 项继续豁免 + 挂 B4 批次号（不改日志行） |
| 双编包改名断 Unity 编译 | B3 | 5 个 asmdef + `HybridCLRTool` + `HybridCLRSettings.asset` 漏改 | 一次性改齐；`HybridCLRSettings.asset` 是**入库序列化资产**，必须走 unity-pipeline CLI；无 Unity 则 L2 如实记为未验证，不得宣称绿 |
| **Meta 摘要失效（C 项）** | B3 | `build-hash --check` 红 | `META_TARGETS` 覆盖整个 MetaServer 树，搬 `Host/` 后必须**全跑 `build-hash`**（非只 `--check`），并同批改 `META_OUT_FILE` 与 3 处路径引用 |
| **`META_EXTRA_FILES` 3 条 fail-fast（D 项）** | B3 | `build-hash` 报「清单写错/文件被重构掉」 | D 项改名后同步改 `gen-build-hash.py:102/106/107` 三条路径 |
| **`_gm_contract.py` 断链（B2 漏项）** | B2 | `test_gm_contract` 红 / `check_consistency` 报 `GM server source missing` | B2 搬 `GmHttpListener` 时**同批**改 `scripts/_gm_contract.py:14` 的 `SERVER_SOURCE` 为 `Server/RoomServer/Apps/GameRoom/GmHttpListener.cs` |
| `LocalPackages/` 旧包残留导致引用旧 dll | B3 | `pack-shared --check` + 清缓存 | 清理旧包 + 清 NuGet 缓存（`pack-shared.py` 已有 `purge_nuget_cache`） |
| BuildHash 被意外改动 | B3 | `build-hash --check-shared` | 已实测 `Assets/RoomServer` 不在源集；若 check 红则说明判断错误，立即停下复核 |
| 并发方与新结构撞车（B3 后有人按旧名改代码） | B3 | 后续 build | 本批不提交；用户决定何时提交 |

**回滚**：每批开工前对全部目标文件做 `git diff > Artifacts/<batch>-before.patch` 留底；回滚 = 反向 `git apply`（**禁止** `git checkout --`）。每批结束若门禁未全绿，本批内回滚，不带病进下一批。

---

## 评审修订记录

### v3（三轮复评 PASS）

见 `reviews/plan-review.md`：首轮 FAIL（2 blocker + 8 major）→ 二轮 FAIL（1 blocker：基线 854 vs 730 静默丢 124 条 + 2 major）→ 三轮 PASS（12 行修复全部落地、AC 全部可判定）。

### v4（本轮，范围扩到 A+C+D）

| # | 变更 | 依据 |
| --- | --- | --- |
| 1 | 范围由「S1 四件先行」扩为 **A+C+D 三批** | 用户 2026-11-16「可以搬大目录」+ 结构化选择 A+C+D |
| 2 | 拆三批串行、逐批验收 | 用户选择「分三批施工，逐批验收」；技术上也是唯一可控路径 |
| 3 | 新增 B2 归属判定表（42 件逐件给依据） | 设计 §2.1/§2.2/§3.1/§3.4/§4.6；`GmAction` 等标注「施工时按消费者清单复核」 |
| 4 | 新增 B3-D 改名影响面清单（34 测试文件 + 5 asmdef + `HybridCLRTool` + `ScanTargets` + `pack-shared`） | 逐项 grep 实测 |
| 5 | 更正 `Features/Diagnostics` 归属（原方案「Diagnostics 过渡目录」→ B2 后归 `Features/Diagnostics`） | 诊断是可复用能力，非进程独占 |
| 6 | G2 的 `Apps/**` 纳入时机从「S2 豁免」改为「B2 起纳入，但若运维日志口径不接受则继续豁免并挂批次号」 | 把 v3 的隐式假设变成显式决策点 |
| 7 | 「等并发方完工再开工」写成硬前提（§4 + §10 第 1 行） | 用户明确要求 |
| 8 | 不做提交/推送/部署 | 工作树含并发方改动 |

### v5（第四轮评审 PASS，但 1 blocker + 8 major 已修）

| # | 问题 | 严重度 | 处置 |
| --- | --- | --- | --- |
| 1 | **§3.2 把 Diagnostics 6 件的唯一外部消费者算错**：`Server/ReplayTool/Program.cs:57` 用 `RoomRunCodec.Decode`、`:95` 用 `RoomReplayRunner.ReplayEnvelope`，ReplayTool 是独立部署物 → 6 件放 `Features/Diagnostics` 后 ReplayTool 会**横穿整个 Apps/GameRoom**，而 G1 只判 `Features→Apps`，反向穿层守卫看不见 | **blocker** | 已核实成立。新增 **§3.6「ReplayTool 与 Diagnostics 的依赖形态」**：Diagnostics 归 `Features`（判据＝≥2 进程使用，实测成立）；B2 期间 ReplayTool 的 `ProjectReference RoomServer` 不变（零风险），倒挂**明示登记**；抽独立 Diagnostics 库写入复活条件；**不把 ReplayTool 搬进 Apps** |
| 2 | §3.2 把 B1 已搬走的 `ServerClockPorts`/`ServerLoop` 又算了一遍，`Application/` 12 件口径自相矛盾 | major | 已修：表头说明「本表只列 B2 要搬的件；B1 后 `Application/` 剩 10 件，全部在本表内」 |
| 3 | 3 处「施工时再定」（`GmAction`、`Properties/`、`GmHttpListener`）＝ B2 归属未定 | major | 已全部定案：`GmAction` 与 `RoomBroadcastSeat` **改判回落 `Apps/GameRoom`**（`RoomBroadcastSeat` 是内核接口 `IBroadcastSeat` 的本地实现，放 Features 会倒挂）；`GmHttpListener` 归 `Apps/GameRoom`；`Properties/AssemblyInfo.cs` 随工程留 `Server/RoomServer/Properties/`（非层，L1b 白名单放行）。**`Features/Messaging` 域因此为空，不登记** |
| 4 | 改名影响面漏 5 类 | major | 已补：`ProjectSettings/HybridCLRSettings.asset:26,27`（**入库序列化资产，须走 unity-pipeline**）、`GameEntryEditModeTests.cs:506` 字符串断言、`gen-build-hash.py` 的 `META_EXTRA_FILES` 3 条 + `META_OUT_FILE`、`toolchain.json:510/632`、`test_generated_artifacts.py:50` |
| 5 | `SharedPackages.props` 版本号为何不递增没写清 | major | 已补理由：`SharedPackageVersionPinTests` 只校验 Version 相等、不校验 PackageId 清单 |
| 6 | **`META_TARGETS` 在 C 项后必须全跑 `build-hash`**（不只是 `--check`），生成物路径与 3 处引用要同批改 | major | 已补：写入 §3.4「Meta 构建身份」小节 + 风险表 |
| 7 | **`META_EXTRA_FILES` 3 条在 D 项改名后 fail-fast** | major | 已补（同上） |
| 8 | B2 的 G2「二选一」使验收不可判定（A/B 都算过） | major | 已改：**决策点提到 B2 开工硬前提**；B2-4 判据改为「G2 对 `Apps/**` 的状态与本批决策记录一致」 |
| 9 | `_gm_contract.py:14` 硬编码 `GmHttpListener.cs` 路径，B2 搬后断链 | major | 已升 major 并写入风险表：B2 同批改 `SERVER_SOURCE` |
| 10 | B1 中间态会红（A2 未落成时 `Features/Hosting` 出现 `ServerHost`） | minor | 已补「B1 中间态规则」：A2 与搬迁**同批**，不允许先搬后解环；过渡目录放行对 `Features.*` 的引用 |
| 11 | B2-2「严格 0」与 17 条基线可能被误读 | minor | 已改：明确「严格 0 = 14 条修掉 + 3 条永久豁免」 |
| 12 | `Tests.slnx` 漏列 | minor | 已补进改名清单 |

### v6（第五轮复评收口：1 major + 2 minor + 实测偏差，全部文字/口径修补）

第五轮复评结论：无 blocker，「可收口」。以下 13 项已修，均不动施工面。

| # | 问题 | 处置 |
| --- | --- | --- |
| 1 | **major · §3.2 表仍把 `Apps/ReplayTool/` 列为目标**，与 §3.6「不搬 ReplayTool」字面矛盾 | 该行改为「**不搬：`Server/ReplayTool/`**」，并写明 B2-1 只约束 `Server/RoomServer` |
| 2 | §3.6 标题写「B3 落实」但 B3 段零落实 | 标题改为「**B2 定案；本方案全程不触碰 ReplayTool 工程**」 |
| 3 | §3.6 问题描述不全（倒挂不止 Diagnostics） | 补：`ReplayTool/Program.cs:86` 还用 `ServerTableLoader.LoadFromRepo()`（判给 `Apps/GameRoom/`）→ **倒挂范围 = Diagnostics + 表装载** |
| 4 | **minor · `Apps/ReplayTool/` 字面冲突** | 与 #1 合并修 |
| 5 | **minor · 「14/17 条」当前不可复算**（`Server/` 未入 `CODE_ROOTS`） | 新增说明：两数是**纳入后首跑推算值**，B1 落地后必须用 `--all --scope Server/RoomServer` 实测回填 |
| 6 | **B1 中间态规则只在 v5 修订表里、正文没有** | 已写进守卫小节正文（A2 与搬迁同批；过渡目录 L1c 放行） |
| 7 | **B2-4 两套判据**（「与决策记录一致」vs「G2 全绿」） | B2-4 正文改为「G2 对 `Apps/**` 的状态与开工前决策记录一致」，决策 A/B 分别写明含义 |
| 8 | **B3-3 grep 词表缺两个程序集全名** → 「0 命中」永不成立 | 词表补 `RoomServer.Application.Runtime`、`RoomServer.Runtime.csproj` |
| 9 | B3-6 依赖 `--help`，但 `MetaHost.ParseCliOverrides` 只认 `--bind` | 改为「走 `MetaServer.Integration.Tests`（7 用例）或 `MetaServer.Tests` 全绿；不依赖 `--help`」 |
| 10 | L1b 规则行没写 `Properties/` 白名单，与「B2 后上限归零」冲突 | L1b 补「`Properties/` 走白名单放行、不计入过渡棘轮」 |
| 11 | 「149 个文件」实测应为 **192** | 已改 192，并注明 `git grep -l -E` 口径与第五轮评审独立复算一致 |
| 12 | 「33 个测试文件」实测 **33**（`using RoomServer.Application`）；全 Tests 旧名文件 **65** | 已改为 33，并在 B3-3 补「65 个 Tests 内旧名文件」 |
| 13 | `AccessTokenFormat` 2 处实为 **4** 处；MetaServer 44 个 .cs 实为 **42** | 均已按实测改正 |

**主代理独立复核**（第五轮评审报告的数字，我逐条重测确认）：`using RoomServer.Application` = **33** 个测试文件；Tests 内含旧名 = **65** 个文件；MetaServer `.cs` = **42**；`Server/` 脏文件 = **0**（已干净）。

### v6.1（第六轮 PASS 后的 2 个 minor 收口）

第六轮复评结论 **PASS，0 阻塞**。评审指出 2 个 minor，已修：

| # | 问题 | 处置 |
| --- | --- | --- |
| 1 | **v6 表声称「B1 中间态规则已写进正文」，实际正文没有**（只有修订表里的两处文字；L1c 的域表白名单 ≠ 放行 `Features.*` 引用的过渡放行口） | **已补进正文**（「基线重采」小节之前独立段落）：①A2 与 `ServerLoop` 搬迁必须同批，不能拆开验收；②过渡目录由 L1c 放行其对 `Features.*` 的引用，B2 清空后归零 |
| 2 | L38/L63 两处仍写「34 个测试文件」（实测 33） | 已改 33；全文「34 个测试文件」残留 = **0** |
| 3 | **回填命令假绿风险**（评审附加发现）：`--scope Server/RoomServer` 在 B1 落地 `CODE_ROOTS` 前跑会 `scanned 0` → 0 违规假通过 | 已在「无法用命令复算」说明里补判据：**必须同时要求 `scanned > 0`**，或用 `--json` 落盘核对条目数 |

**第六轮评审的独立实测复现**（与我此前实测一致）：`Server/RoomServer` 46 个 `.cs`、`Server/MetaServer` 42 个、`using RoomServer.Application` in Tests = 33、Tests 内旧名文件 = 65、`AccessTokenFormat` 4 处、全仓旧名命中 = 192、`Assets/RoomServer` 自身 34 个源文件、`ReplayTool/Program.cs` 的 `:57`/`:86`/`:95` 三处依赖描述与代码一致。

> **开工前置条件（三批通用）**：用户明确放行 → `Server/` 无未提交改动 → 两个工程 `dotnet build` 0 错 → 当场重测全部基线并落盘 → 目标文件补丁留底。