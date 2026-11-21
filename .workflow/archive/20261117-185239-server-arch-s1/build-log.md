# 施工记录：B1 守卫与地基（服务端架构迁移第一批）

> 运行 server-arch-s1 · 2026-11-17 · 开工基线 HEAD `2d0da54bd5d27a5cc704c561960f234f8adc61b9`

## 交付摘要

B1 是「服务端架构全量迁移（A+C+D 三批）」的第一批，目标是**先把机制立起来**，让后续 B2（RoomServer 全量三层化）、B3（MetaServer 重排 + 双编包改名）每一步都有守卫兜底。

| # | 交付物 | 规模 |
| --- | --- | --- |
| 1 | `scripts/gate/server-arch.py` 架构守卫（L1/L1b/L1c/G1/G2/G3） | 319 行 |
| 2 | 守卫串入 L1 + `toolchain.json` 登记 | `test.py` +14 行 |
| 3 | `namespace-path.py` 加 `--merge-baseline`（并入不删） | +60/-1 行 |
| 4 | `namespace-path.py` 纳入 `Server/` 三根 + 基线并入重采 | 854 → 871 |
| 5 | 四件归位到三层（`Core/Clock`、`Features/{Logging,Metrics,Hosting}`） | 4 删 / 4 新 |
| 6 | 解命名空间环（`ServerLoop` 脱宿主、`LoopStats` 收窄） | 3 文件 |
| 7 | 三组测试：守卫契约 11 例 / 基线并入 3 例 / 结构反射 6 例 | 20 例 |
| 8 | 文档回写 4 份 + 审计登记 2 份 | — |

**最终状态**：`Server/RoomServer` 已具备真实三层骨架（`Core/`、`Features/`），`Application/`（10 件）与 `Diagnostics/`（6 件）作为过渡目录待 B2 清空。

## 施工记录

| 时间 | 任务 | 内容 | 验证 |
| --- | --- | --- | --- |
| 17:0x | 开工前 | 实测基线：RoomServer 0 错/15 警告、MetaServer 0 错/0 警告、L1 1910+1 失败、namespace 182 条无增长、toolchain 3 warning、`Server/` 0 项未提交 | 记入 `evidence/baseline-b1.md` |
| 17:2x | 测试先行 | 子代理写 3 个测试文件（380+188+150 行），三组全红 | `red.json`：10 例 / 3 例 / 6 例均断言失败，无环境故障 |
| 17:5x | T1 | 子代理实现 `server-arch.py`（318 行，单遍状态机剥注释/字符串） | 契约 10 例绿；真实树 exit 0；`--bogus` exit 2 |
| 18:0x | T1 验收 | **主代理独立写 12 项负向自检**（不复用子代理用例） | 0 处不一致：8 类违规各红报对规则号、Application 5 个合法、6 类误报陷阱合法、MetaServer 不套 L1 |
| 18:0x | T2 | 子代理加 `--merge-baseline`（59 行纯新增，旧 item 字典整条复用避免字段丢失） | 3 例绿；`--update-baseline` 语义未变 |
| 18:1x | T3 | **主代理亲自执行**（写真实基线，风险最高）：加 Server 三根 → 扫描 199 条 → merge 重采 871 | 三条判据全 PASS：854⊆871（missing=0）、新增恰 17 且全在 Server、672 条已解决全保留 |
| 18:2x | T4+T5 | 子代理搬迁四件 + 解环（同批，不可拆） | 四旧路径消失、四新命名空间正确；RoomServer 0 错；守卫 exit 0；结构用例 6/6 转绿 |
| 18:2x | T4 验收 | **主代理字节级验证**搬迁保真 + 测试侧 lambda 体未动 | 3 件除 namespace 完全一致；ServerLoop 仅少便捷构造；`:158` 三行逐字节未动 |
| 18:3x | T6 | 主代理接线（`test.py` + `toolchain.json` + 工具索引） | L1 输出出现 `quality/server-arch` 段；toolchain 告警回到基线 3 |
| 18:3x | T7 | 结构用例验收 + **反向验证**（注入宿主构造） | 注入后立刻红，恢复后绿——用例非空跑 |
| 18:4x | T8 | 文档回写 4 份 + 审计登记 2 份 | Doc 套件通过（初次相对路径写错被 D4 抓到，已修） |
| 18:4x | **代码评审** | **主代理发现并修复 1 个真实缺陷** | G1 漏报裸 `ServerHost`；已修 + 补用例 + 反向验证 |
| 18:5x | 终验 | `wf verify` 10 项 | **全部 PASS** |

## 关键决定

| # | 决定 | 依据 |
| --- | --- | --- |
| 1 | 物理载体取设计 §2.3 候选 A（单工程多目录，按部署物成层），B 写复活条件 | 改动最小，不动 csproj/包名/BuildHash |
| 2 | B1 只搬四件 + 解环，`Application/`/`Diagnostics/` 留作过渡目录（带数量棘轮） | 「过渡不得大搬迁」；守卫先立，B2 再清 |
| 3 | G2 分两层：`Core` 零 Console / `Features` 仅 Logging+Metrics / **`Apps` 暂豁免** | `Apps` 面收口会改运维可见日志行，需与云侧 `out.log` 抓取口径同批核对；设计 §8 已同步改口径并写复活条件 |
| 4 | 基线重采用 `--merge-baseline`（并入不删），不删基线 | HEAD 854 条 vs 实算 182 条，差 672 条是合法解决的；按现状重写会静默抹掉 |
| 5 | C# 结构用例用反射（类型名只在字符串里） | 「编译期即失败」会让 1900+ 用例同时变红，与「生产坏了」不可区分 |
| 6 | T3（写真实基线）由主代理亲自执行，不派子代理 | 本批唯一会写全局状态的一步，且错了会静默丢 672 条历史条目 |
| 7 | 守卫规则表全部数据化（7 张常量表 + 3 条正则） | B2/B3 只改表项不改逻辑 |

## 偏差与处理

| # | 偏差 | 处理 |
| --- | --- | --- |
| 1 | **开工前即有 2 条 L1 失败**（`Assets/Artifacts/` 未登记、`Assets/LiteGame/Modules/` 未跟踪，均为并发方 2026-11-17 新建） | 用户确认「记录为基线偏差继续开工」；verify 用精确 `FullyQualifiedName!~` 排除这两条，其余全跑；**不宣称 L1 全绿** |
| 2 | 方案内数字（L1 1889 / 基线 730 / 警告 16 / toolchain 6）与本次实测（1910+1 / 182 / 15 / 3）全部不同 | 印证「不设永久数字基线」的必要性；开工前重测并落盘 `baseline-b1.md` |
| 3 | T2 子代理报告「检测到并发冲突」（基线被改成 871、CODE_ROOTS 出现 6 行不属于它的改动） | **是我本人跑 T3 造成的**，不是第三方；T2 的 `git status -- arch/` 判据失败是我的操作时序问题，T2 无过。已向子代理澄清记录 |
| 4 | verify 首轮把 `MetaServer.Integration.Tests` 拉进来跑出「真击杀未发生」失败 | 我为排除 2 条外部失败而加 `--filter`，但 `compose_filter()` 是**替换**默认过滤（丢了 `Category!=Integration`）。已改为写全默认条件 |
| 5 | Doc 门禁初次失败：施工进度里相对路径写成 `../../` | 该文件在 `Docs/施工进度/`，应为 `../`；doc-lint D4 抓到并已修 |
| 6 | 结构用例一次「恢复后仍红」 | 是编译产物陈旧（增量构建未感知文件替换），强制重建后 6/6 绿 |

## 问题与修复

### P1（真实缺陷，已修）：G1 漏报裸宿主类型名

- **发现方式**：主代理代码评审时写独立探针，构造 `Features/Hosting/S.cs` 内含 `RoomServer.ServerHost h;`，守卫 **exit 0**（应 1）。
- **根因**：`FEATURE_UPWARD = re.compile(r"RoomServer\.Apps\.")` 漏了 `\bServerHost\b`，而 `CORE_UPWARD` 有——两者不对称。既有契约用例只测了 `RoomServer.Apps.` 限定形式，故缺陷逃逸。
- **危害**：G1 是本批存在的唯一理由；漏掉裸宿主类型名 = 「禁止反向依赖」承诺打折，命名空间环会悄悄长回来。
- **修复**：补 `|\bServerHost\b`；新增契约用例 `test_features_referencing_bare_host_type_reports_g1`。
- **证明有效**：注入回退（改回旧正则）→ 新用例精确红（`failures=1` 指向该用例）；恢复后 11/11 绿。
- **教训（写入本文件作为纪律）**：**施工子代理的自测不等于验收**。子代理跑了既有用例全绿就交付了，但它没有对 G1 做「裸类型名」这类独立探针。主代理必须自己写反向探针。

### P2（自己引入，已修）：`--filter` 覆盖默认过滤

见「偏差 4」。

## 验证结果

> 终轮 `wf verify`，2026-11-17T18:48）

| 项 | 结果 |
| --- | --- |
| L1（排除 2 条外部基线失败） | **PASS**（exit 0） |
| server-arch | PASS（46 文件 / 0 违规） |
| server-arch-contracts | PASS（**11 例**） |
| namespace-merge-contracts | PASS（3 例） |
| doc-lane | PASS |
| build-hash-shared | PASS（未触发常量变化，符合预期：`Assets/RoomServer` 不在源集） |
| hot-boundary | PASS |
| settings-playmode | PASS |
| toolchain-docs / toolchain-check | PASS（3 warning，与基线一致） |

**补充证据**：
- 结构用例 6/6 绿（改前 6/6 红）；反向注入宿主构造后立刻红、恢复后绿。
- 守卫 12 项独立负向自检 0 处不一致。
- 搬迁字节级验证：3 件除 namespace 完全一致，`ServerLoop` 仅少便捷构造。
- 基线 854 → 871：854⊆871、新增恰 17 全在 Server、672 条已解决全保留。

## 未决事项

| # | 事项 | 归属 |
| --- | --- | --- |
| 1 | **2 条 L1 外部失败**：`Assets/Artifacts/` 未登记、`Assets/LiteGame/Modules/` 未跟踪（并发方产物） | 并发方或后续基线校正批 |
| 2 | `Apps/**` 的 `Console` 未收口到 `HostLog` | **B2** 决策点（A 收口 / B 挂 B4）；已登记债 + 设计 §8 写复活条件 |
| 3 | 基线 `dirty=true`（重采时工作树含并发方改动） | 树稳定后 `--update-baseline` 收紧 |
| 4 | `Application/`（10 件）与 `Diagnostics/`（6 件）仍是过渡目录 | **B2** 全量三层化 |
| 5 | `MetaServer` 的 `Host/` 命名空间与路径不符（15 条基线条目） | **B3** |
| 6 | 双编包名未改（`LiteGame.Room.{Core,Application}`） | **B3** |
| 7 | 本批未提交 git（工作树含并发方改动） | 用户决定提交时机 |

## 文件清单

**新增（7）**
- `scripts/gate/server-arch.py`
- `scripts/tests/test_server_arch.py`、`scripts/tests/test_namespace_baseline_merge.py`
- `Tests/LiteNet.Tests/ServerArchitectureTests.cs`
- `Server/RoomServer/Core/Clock/ClockPorts.cs`
- `Server/RoomServer/Features/Logging/HostLog.cs`、`Features/Metrics/MetricsHttpListener.cs`、`Features/Hosting/ServerLoop.cs`

**删除（4）**
- `Server/RoomServer/Application/ServerClockPorts.cs`、`Application/ServerLoop.cs`
- `Server/RoomServer/HostLog.cs`、`Server/RoomServer/MetricsHttpListener.cs`

**修改（生产 10 + 测试 6 + 门禁 3 + 文档 6 + 基线 1）**
- 生产：`HostAssembly.cs`、`ServerHost.cs`、`Program.cs`、`Application/Ops.cs`、`Application/ReconnectService.cs`、`Diagnostics/CrashCapture.cs`、`Diagnostics/RoomDiagnosticsService.cs`、`ServerMapLoader.cs`、`ServerTableLoader.cs`
- 测试：`ServerLoopTests.cs`、`ShutdownChainTests.cs`、`SessionLifecycleTests.cs`、`HostAssemblyTests.cs`、`RoomDiagnosticsServiceTests.cs`、`RoomMetricsTests.cs`、`MetaServer.Integration.Tests/CloudLoopbackL3Tests.cs`
- 门禁：`scripts/gate/test.py`、`scripts/gate/toolchain.json`、`scripts/gate/namespace-path.py`
- 文档：设计 §2.3/§8、`Docs/说明/14-代码地图与根目录.md`、`Docs/说明/工具索引.md`、`Docs/施工进度/服务端装配与结构线.md`（第 8 章）、`Docs/审计/服务端/登记/类设计.md`、`Docs/审计/服务端/登记/不统一路径.md`、`Docs/审计/服务端/归档/类设计-01.md`
- 基线：`arch/namespace-path-baseline.json`（854 → 871）

## 后续建议

1. **B2 开工前**：`--update-baseline` 收紧基线（届时 672 条历史条目会被删，属正常收紧）；确认 `Apps/**` 的 G2 取 A 还是 B。
2. **B2 施工时**：`TRANSITION_DIRS` 的值改 0、删目录；`GmHttpListener` 搬迁要同批改 `scripts/_gm_contract.py:14` 的 `SERVER_SOURCE`。
3. **B3 施工时**：`META_TARGETS` 覆盖整个 MetaServer 树，搬 `Host/` 后必须**全跑** `build-hash`（不只 `--check`），并同批改 `META_OUT_FILE` 与 3 处路径引用；`META_EXTRA_FILES` 3 条会 fail-fast。
4. **纪律沉淀**：本批验证了「子代理自测 ≠ 验收」——主代理必须自写反向探针（本批靠这个抓到 G1 漏报）。建议写入 `staged-delivery` 的评审清单。

## 阶段流转
- 2026-11-17T18:51:56+08:00 · 完成「回写与收尾」→ 完成
