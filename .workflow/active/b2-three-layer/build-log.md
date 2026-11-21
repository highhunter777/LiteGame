# 施工记录：服务端架构迁移 B2：RoomServer 全量三层化 + Apps 面 Console 收口

> 运行 b2-three-layer · 2026-11-18 开工 · 2026-11-19 完成
> 注：`.workflow/scripts/workflow.py`（staged-delivery CLI）在施工期间因技能目录被替换而失效，故本文件由主代理手工维护，不再是自动追加。

## 交付摘要

B2 是「服务端架构全量迁移（A+C+D 三批）」的第二批：把 `Server/RoomServer` 剩余 41 个文件全部归位到三层，删掉两个过渡目录，并按用户裁决把 `Apps` 面的 `Console` 出口收口。

| # | 交付 | 规模 |
| --- | --- | --- |
| 1 | 41 件归位（`Apps/GameRoom` 21、`Features/{Access 6, Diagnostics 6, Storage 5, Realtime 2, Metrics 2, Hosting 1}`、`Core/Clock` 1） | 41 文件迁移 |
| 2 | 删除 `Application/`、`Diagnostics/` 过渡目录 | 2 目录 |
| 3 | `HostLog` 新增逐字透传口；41 处 `Console.WriteLine` 收口 | 41 处 |
| 4 | 守卫 `G2` 扩到 `Apps`，按「整条调用形态」正则豁免（堵住 `Console.Error.WriteLine` 洞） | 1 规则 |
| 5 | `TRANSITION_DIRS` 清空 | 1 表 |
| 6 | 基线并入 + 定向删旧键 | 872 条 |
| 7 | 结构用例 6 → 9 例；守卫契约用例 11 → 14 例 | +6 例 |
| 8 | 文档回写 4 份 + 审计登记 2 条结清 | — |

**最终形态**：`Server/RoomServer/` 46 个 `.cs`，顶层只剩 `Apps`/`Core`/`Features`/`Properties`，根目录零残留。

## 施工记录

| 时间 | 任务 | 内容 | 结果 |
| --- | --- | --- | --- |
| 11-18 16:3x | — | 开工基线：RoomServer 0 错/15 警告、MetaServer 0/0、L1 1910+2 失败、namespace 199 条、toolchain 3 warning、`Server/` 干净 | 记录 |
| 11-18 16:4x | T2 | 守卫改造：过渡目录表清空 + `CONSOLE_INFRA_PATTERNS` 按形态 + `Apps` 分支 + helper | 契约 14 例绿；**主代理独立 7 项验证**：`Console.Error/Out.WriteLine` 均正确判红、6 类基础设施合法 |
| 11-18 16:5x | T3 | `HostLog.Raw` 新增 + 41 处收口 | 构建 0 错；启动冒烟 4 条原文全命中 |
| 11-18 17:0x | T4 | **首轮失败**：一次性搬 41 件后批量替换 using，把注释与全限定名一并改坏（错误 244 → 1222） | 按补丁 + 逐文件比对**整体回退**到 B1 后状态 |
| 11-18 17:1x | T3 重做 | 回退把 T3 也清了，重做 41 处收口 | 0 错 |
| 11-18 17:2x | T4 重做 | **分批搬迁**（apps → realtime → access → storage → metrics → diag），每组编译 | 单组错误最多 2 条，逐步收敛到 0 |
| 11-18 17:3x | T4 | 修复 41 件 + 测试工程 using（含 `ReplayTool`、`HandshakePacker`） | 构建 0 错；守卫 0 违规 |
| 11-19 17:2x | T5 | 结构用例扩至 9 例；清理测试工程旧命名空间引用；**撤销 10 个误加 using**（`LiteFramework.Core.Tests`/`LiteSim.Core.Tests` 不引用 RoomServer） | Tests.slnx 0 错；9/9 绿 |
| 11-19 17:3x | T1 | 基线：并入新键 871→873，定向删旧键 873→872 | namespace exit 0 |
| 11-19 17:3x | T6 | 设计 §8 G2 改「Apps 已收口」；代码地图补三层；进度第 9 章；债务 2 条结清 | Doc 通过 |

## 关键决定

| # | 决定 | 依据 |
| --- | --- | --- |
| 1 | `HostLog` 新增 `Raw` 逐字透传口，而非全部走 `Info("Boot",…)` | `Info` 输出 `[LEVEL][area] msg`，会丢失 `[RoomServer]` 前缀（运维排障与部署文档的逐字证据） |
| 2 | G2 白名单按「整条调用形态」正则，不按成员名 | 成员名豁免会放过 `Console.Error.WriteLine`（成员名是 `Error`）——评审指出的洞 |
| 3 | 分批搬迁、每组编译 | 首轮一次性搬迁产生 1222 个错误且难以定位 |
| 4 | `SettlementRewardPolicy` 从 `Apps` 改判 `Features/Storage` | 守卫 G1 抓到 `Storage` 引用 `Apps`；该策略属结算域，应内聚 |
| 5 | 基线用并入 + 定向删旧键，不清表 | 871 条历史已解决条目不能丢 |

## 偏差与处理

| # | 偏差 | 处理 |
| --- | --- | --- |
| 1 | 首轮 T4 批量替换 using 时把注释/全限定名改坏（`using Ops;` 这类） | 整体回退到 B1 后状态，改分批策略重做 |
| 2 | 回退误把 T3 的 41 处收口一起清掉 | 重做 T3 |
| 3 | 测试 using 脚本给「不引用 RoomServer 的工程」误加 using（10 文件） | 逐行比对 HEAD，只删「当前有而 HEAD 没有」的 using |
| 4 | 结构用例注释写了「用户 2026-11-18 裁决」 | 被 `纪律_代码注释不含施工痕迹` 抓到，改为设计 §8 口径 |
| 5 | `ReplayTool` 引用旧 `RoomServer.Diagnostics` + 需要 `Apps.GameRoom` | 改 `Features.Diagnostics` + 补 `Apps.GameRoom` using（印证方案 §3.6 的倒挂判断） |

## 问题与修复

### P1（真实违规，守卫抓到）：`Features/Storage` 引用 `Apps`

- `SettlementSubmitService`（判 Storage）用 `ISettlementRewardPolicy`（当时在 Apps）。
- 修复：把 `SettlementRewardPolicy` 一并归入 `Features/Storage`（结算域内聚），并从 `SettlementSubmitService` 删掉 `using RoomServer.Apps.GameRoom`。
- 这是**守卫 G1 首次在真实搬迁中抓到分层违规**，证明它有实际价值。

### P2（自己引入，已修）：批量 using 替换工具过粗

见「偏差 1/2/3」。教训：**批量文本替换对 C# 的注释与全限定名无感知**，必须分批 + 编译驱动。

## 验证结果

| 项 | 结果 |
| --- | --- |
| `Server/RoomServer` 结构 | 46 个 `.cs`：Apps 22 / Features 22 / Core 1；顶层 Apps/Core/Features/Properties；根 0 残留 |
| `server-arch.py` | **exit 0**（46 文件 / 0 违规） |
| `namespace-path.py` | **exit 0**（1136 文件 / 195 条基线 / 无增长） |
| RoomServer build | **0 错误 / 15 警告** |
| MetaServer build | **0 错误 / 0 警告** |
| 守卫契约用例 | **14/14 绿** |
| 结构用例 | **9/9 绿** |
| 启动冒烟 | `--duration 1500` exit 0；4 条原文全命中 |
| Doc 套件 | **PASS** |
| `toolchain.py check` | OK / **0 warning** |
| L1 | LiteNet **615/615**、LiteSim 426/426、LiteTesting 7/7、MetaServer 153/153 全绿；LiteFramework 677/680 |

**L1 的 3 条失败（均与本批无关，不宣称 L1 全绿）**：
1. `账号重入_401到回登录页单点接线` — 查 `Packages/com.litegame.sync` 客户端线形状
2. `产品无全局技术桶且框架保持四区` — 并发方新建未跟踪 `Assets/LiteGame/Modules/`
3. `纪律_Assets顶层目录必须已登记` — 并发方新建 `Assets/Artifacts/`

## 未决事项

| # | 事项 | 归属 |
| --- | --- | --- |
| 1 | 上述 3 条 L1 失败（客户端/并发方产物） | 并发方或基线校正批 |
| 2 | `Ops`(Metrics) → `ServerLoop`(Hosting) + `SessionManager`/`RateLimiter`(Access) 同层跨域引用 | 已知耦合，G1 不拦；若 `Access`/`Hosting` 需独立成库时先收窄 `Ops.Format` 参数面 |
| 3 | `ReplayTool` 横穿 `Apps` 依赖 Diagnostics + 表装载 | 方案 §3.6 已登记；抽独立 Diagnostics 库时解决 |
| 4 | `MetaServer` 重排 + 双编包改名 | **B3** |
| 5 | 未提交 git（工作树含并发方改动） | 用户决定提交时机 |

## 文件清单

**迁移 41 件**（详见 `plan.md` 归属表）

**新增**
- `Server/RoomServer/Apps/GameRoom/`（21 件落位，含 `Program.cs`、`ServerHost.cs`、`HostAssembly.cs`）
- `Server/RoomServer/Features/{Access,Diagnostics,Storage,Realtime,Metrics,Hosting}/`
- `HostLog.Raw`（`Features/Logging/HostLog.cs` 内新增）

**删除**
- `Server/RoomServer/Application/`（整目录）、`Server/RoomServer/Diagnostics/`（整目录）

**修改**
- 守卫：`scripts/gate/server-arch.py`（`TRANSITION_DIRS` 清空 + `CONSOLE_INFRA_PATTERNS` + `Apps` 分支 + helper）
- 测试：`scripts/tests/test_server_arch.py`（+3 例）、`Tests/LiteNet.Tests/ServerArchitectureTests.cs`（+3 例）、测试工程 using 迁移
- 其他：`Server/ReplayTool/Program.cs`、`arch/namespace-path-baseline.json`
- 文档：设计 §8、代码地图、施工进度第 9 章、`不统一路径.md`（2 条结清）

## 后续建议

1. **B3 前**：确认 `META_TARGETS` 覆盖整树，搬 `Host/` 后必须**全跑** `build-hash`（不只 `--check`）；`META_EXTRA_FILES` 3 条会 fail-fast。
2. **同源纪律（红线 18）**：本批已按「回源头」执行——`SettlementRewardPolicy` 归入 Storage 而非在 Storage 里另写一份。
3. **下次搬迁**：坚持分批 + 每组编译，不要一次性批量替换 using。
