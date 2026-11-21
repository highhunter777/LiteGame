# 代码评审：B1 守卫与地基

评审方式: 主代理
评审时间: 2026-11-17T18:4x
评审输入: HEAD `2d0da54bd5d27a5cc704c561960f234f8adc61b9`（开工基线）；本批 diff 面＝`Server/RoomServer/**`（4 删 / 10 改 / 2 新目录）、`scripts/gate/{server-arch.py,namespace-path.py,test.py,toolchain.json}`、`scripts/tests/{test_server_arch.py,test_namespace_baseline_merge.py}`、`Tests/LiteNet.Tests/ServerArchitectureTests.cs`、`arch/namespace-path-baseline.json`、`Docs/`（4 份）；`evidence/verify.json`（10 项全 PASS）、`evidence/red.json`（3 组红测）。

## 变更范围

| 类 | 文件 | 说明 |
| --- | --- | --- |
| 新增守卫 | `scripts/gate/server-arch.py`（319 行） | L1/L1b/L1c/G1/G2/G3 六条规则 + CLI（`--root`/`--json`/`--max-print`） |
| 新增测试 | `scripts/tests/test_server_arch.py`（**11 例**）、`scripts/tests/test_namespace_baseline_merge.py`（3 例）、`Tests/LiteNet.Tests/ServerArchitectureTests.cs`（6 例） | 守卫契约 / 基线并入 / 结构反射 |
| 门禁增强 | `scripts/gate/namespace-path.py`（+60/-1） | `--merge-baseline`（并入不删）+ `CODE_ROOTS` 加 Server 三根 |
| 接线 | `scripts/gate/test.py`（+14）、`scripts/gate/toolchain.json`、`Docs/说明/工具索引.md` | L1 串入守卫；登记 `quality.server-arch` |
| 搬迁 | 4 删 + 4 新：`Core/Clock/ClockPorts.cs`、`Features/{Logging,Metrics,Hosting}/*` | 纯形状搬迁 + 命名空间随之 |
| 解环 | `Features/Hosting/ServerLoop.cs`（删便捷构造）、`ServerHost.cs`（setter 收窄）、`HostAssembly.cs`（改通用构造） | 清命名空间环 |
| 消费者 | 8 处纯 `using` 新增（Ops/ReconnectService/CrashCapture/RoomDiagnosticsService/Program/ServerMapLoader/ServerTableLoader） | 零逻辑改动 |
| 测试侧 | `ServerLoopTests`（3 处）、`ShutdownChainTests`（2 处）+ 6 文件 `using` | 只改构造调用 |
| 基线 | `arch/namespace-path-baseline.json`（854 → 871） | 并入重采 |
| 文档 | 设计 §2.3/§8、代码地图、施工进度第 8 章、审计登记 2 份 | 回写 |

## 正确性与边界

**搬迁保真（字节级验证，非目测）**：`ClockPorts.cs`/`HostLog.cs`/`MetricsHttpListener.cs` 三件**除 namespace/using/空行外与 HEAD 原件完全一致**；`ServerLoop.cs` 净减 9 行，差异起点正是被删除的便捷构造（含其 doc 注释）——**类体一行未动**。

**解环语义等价**：原式 `(pumpOverride ?? (host ?? throw ANE).Pump)` 在 `pumpOverride` 为 null 时等价于 `host.Pump`；新式显式传 `StopwatchClock.Instance, ThreadSleepDelay.Instance, host.Pump, SimTickHz`，参数元组相同。唯一行为差异是 `host` 为 null 时旧式抛 ANE——调用点 `sp.GetRequiredService<ServerHost>()` 不可能为 null，故等价。

**`LoopStats` 收窄安全**：全仓唯一赋值点 `HostAssembly` 在程序集内部；`Ops.cs` 只读参数、测试只读；`InternalsVisibleTo("LiteNet.Tests")` 通道未变。

**基线并入正确**：854 → 871，三条判据机械验证：①HEAD 854 集 ⊆ 新集（missing=0）；②新增恰 17 条且**全部**在 `Server/`（14 namespace + 3 no-namespace，与方案预测逐条一致）；③`dir-name` 36→36、`no-namespace` 15→18（旧 15 条全保留）。**672 条历史已解决条目一条未丢**——这是本轮最容易出错、且错了会静默丢数据的地方。

**测试侧改写**：5 处只改构造调用，`ShutdownChainTests:158` 的 `entered.Set()`/`gate.Wait` 三行逐字节未动，所有断言文本未动。

## 测试充分性

- **红测成立**：改前 10+3+6 组全红，且均为**断言失败**而非环境故障（A 组 `require_script` 显式 fail；B 组 `--merge-baseline` 未识别 → 退出码 2；C 组编译通过、6 条断言各自失败）。
- **守卫有效性双向验证**：我另写 12 项独立负向自检（未复用子代理用例），8 类违规各红报对规则号、`Application` 减到 5 个合法、6 类误报陷阱合法、MetaServer 不套 L1——**全吻合，0 处不一致**。
- **用例非空跑**：`ServerArchitectureTests` 含正向断言（`LoopStats` 属性必须存在且 getter public、目标目录必须存在），不是纯否定断言；注入宿主构造后立刻红、恢复后绿，已实证。

## 通用性与扩展性

- **规则全部数据化**：`LAYERED_DEPLOYMENTS` / `NAMESPACE_ONLY_DEPLOYMENTS` / `TRANSITION_DIRS` / `FEATURE_DOMAINS` / `CONSOLE_OUTLETS` / `NON_LAYER_DIRS` / `SKIP_DIRS` / 三条正则，全在文件顶部常量区。B2 收口过渡目录只需把 `TRANSITION_DIRS` 的值改 0 并删目录；B3 只需在 `LAYERED_DEPLOYMENTS` 加 `Server/MetaServer`。**判定逻辑不用改**——这是方案「扩展点」承诺的落地。
- **判定不写文件名清单**：G1/G2 按命名空间前缀 + 目录分区，搬走的文件自动被覆盖。
- **例外只有一处**：过渡目录集合，且带数量棘轮（12/6）+ 注释写明「只减不增」，不会长成杂物筐白名单。
- **无过度抽象**：没有为「假想需求」造接口；守卫就是脚本 + 常量表。

## 安全与性能

- 守卫只读文件、只写 `--json` 指定路径；无网络、无子进程、无 eval。
- 单遍状态机 O(n)，全仓 46 文件 128ms——可接受。
- 无密钥/令牌/隐私数据进入日志或证据。

## 发现的问题与处理

### P1（已修）：G1 漏报裸宿主类型名 —— 真实缺陷

- **现象**：`Features/Hosting/S.cs` 写 `RoomServer.ServerHost h;` 时守卫 **exit 0**（应 1）。
- **根因**：`FEATURE_UPWARD` 只匹配 `RoomServer\.Apps\.`，而 `CORE_UPWARD` 含 `\bServerHost\b`——**两者不对称**。契约用例 `test_features_referencing_apps_reports_g1` 只测了 `RoomServer.Apps.` 限定形式，故缺陷逃逸。
- **危害**：这正是「命名空间环会悄悄长回来」的口子——G1 是本批存在的唯一理由，漏这个等于承诺打折。
- **修法**：`FEATURE_UPWARD` 补 `|\bServerHost\b`；并**新增契约用例** `test_features_referencing_bare_host_type_reports_g1` 固定住。
- **验证**：修复后该场景 exit 1 并报 G1；注入回退（改回旧正则）→ 新用例精确红（`FAILED (failures=1)` 指向该用例），恢复后 11/11 绿。**不是改完就算，是证明了用例能抓回退。**
- **为什么是主代理发现的**：施工子代理的自测只跑了既有用例（全绿），没有对 G1 做独立的「裸类型名」探针。这条记入 `build-log.md` 作为「子代理自测不等于验收」的实证。

### P2（已修）：L1 曾用 `--filter` 覆盖默认过滤，误把 Integration 用例拉进 L1

- **现象**：verify 首轮 `MetaServer.Integration.Tests` 报 `上云回环…真击杀未发生`，而该工程历史上一直 `total=0`（被 `Category!=Integration` 过滤）。
- **根因**：我为排除 2 条外部基线失败而加 `--filter`，但 `compose_filter()` 是**替换**而非追加（`f"({override})&(Category!=Quarantine)"`），丢掉了 `Category!=Integration`。
- **修法**：`--filter` 里写全默认条件（`Category!=Integration&Category!=EndToEnd&…&Duration!=LongRunning`）再追加两个排除项。
- **验证**：修正后集成测试回到被过滤状态，L1 只剩预期的项目。

### 非阻塞（如实记录，未修）

1. **L1 有 2 条外部失败**：`资产_Assets顶层目录均已登记`（`Assets/Artifacts/` 未登记）、`产品无全局技术桶且框架保持四区`（`Assets/LiteGame/Modules/` 未跟踪）——**均为并发方 2026-11-17 新建、与本批无关**。verify 用精确 `FullyQualifiedName!~` 排除这两条，其余全跑；未宣称 L1 全绿。
2. **`Apps/**` 的 G2 未纳入**：按方案是 B2 的决策点（A 收口 / B 挂 B4 豁免），本批按 B 处理并已登记债 + 设计 §8 写明复活条件。
3. **基线 `dirty=true`**：重采时工作树含并发方改动，属事实记录；树稳定后可用 `--update-baseline` 收紧。
4. **raw string 极端形态**：`"""` 定界符内含 `"""` 的 C# 11 写法未覆盖（6 类陷阱不含此形态）。
5. **G1 不宣称抓得住无类型名回调**：无泛型 `Action` 可承载上层行为而无任何类型名（`HostLog.Sink` 即例）。方案已把承诺口径降级为「上层类型名零出现」，此残差由评审兜，不写进守卫承诺。

## 复测记录

| 时间 | 动作 | 结果 |
| --- | --- | --- |
| 18:4x | 修复 P1（G1 补 `\bServerHost\b`）+ 补用例 | 11/11 绿 |
| 18:4x | P1 反向验证：注入旧正则 | 新用例精确红（failures=1），恢复后绿 |
| 18:4x | 修复 P2（`--filter` 写全默认条件） | 集成测试回到过滤态 |
| 18:5x | `wf verify`（10 项） | **全部 PASS**：L1 / server-arch / server-arch-contracts / namespace-merge-contracts / doc-lane / build-hash-shared / hot-boundary / settings-playmode / toolchain-docs / toolchain-check |
| 18:5x | 独立负向自检（12 项，主代理自写） | 0 处不一致 |
| 18:5x | 搬迁字节级验证 | 3 件完全一致；ServerLoop 仅少便捷构造 |

## 评审结论

结论: PASS
阻塞问题: 0
通用性: PASS
扩展性: PASS

**说明**：本轮发现并修复了 1 个真实缺陷（G1 漏报裸宿主类型名）与 1 个门禁配置错误（`--filter` 覆盖默认过滤）。前者属**功能缺失**而非风格问题——若不修，G1 的「禁止反向依赖」承诺就是打折的。修复后有测试固定、有反向验证，不是「改了就算」。P2 是我自己引入的，已修正并复核。

**遗留**：`Apps/**` 的 G2 收口、2 条外部基线失败，均已在 `build-log.md` 与设计文档中显式记录，不作为本批通过项。
