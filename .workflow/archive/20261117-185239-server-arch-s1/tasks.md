# 实施任务清单：服务端架构迁移 S1：三层骨架与进程壳/出口归位

> 本文件由 workflow.py 生成，请使用 `task` 子命令更新，勿手改。

## 任务清单

阶段：已收尾（待归档） ｜ 完成 8/8（取消 0，阻塞 0）

| ID | 任务 | 依赖 | 状态 | 验收标准 | 验证方式 | 证据 |
|---|---|---|---|---|---|---|
| T1 | B1-a 新增 server-arch.py 架构守卫 | - | 完成 | 脚本存在；现行树 exit 0；8 类违规各 exit 1 并报对规则号；6 类误报陷阱 exit 0；3 类正向不误报；--help exit 0、未知参数 exit 2 | python scripts/gate/server-arch.py；python -m unittest discover -s scripts/tests -p test_server_arch.py -t scripts/tests | scripts/gate/server-arch.py 318 行（新增）。判据：契约 10 例全绿（Ran 10 tests OK）；真实仓库 exit 0（扫 46 文件 0 违规）；--help exit 0 / --bogus e… |
| T2 | B1-b 给 namespace-path 加 --merge-baseline 并入不删 | T1 | 完成 | 新增 --merge-baseline 参数；并集语义（旧条目保留+新条目加入）；现有 --update-baseline 只缩小语义不变；3 条契约用例通过 | python -m unittest discover -s scripts/tests -p test_namespace_baseline_merge.py -t scripts/tests | scripts/gate/namespace-path.py 新增 53 行/删 1 行（最小改动）。判据：契约 3 例全绿；--merge-baseline 已在 --help 注册且语义为『旧条目一条不删，只补新增』；--update… |
| T3 | B1-c namespace-path 纳入 Server 三根并重采基线 | T2 | 完成 | CODE_ROOTS 含 Server/{RoomServer,MetaServer,ReplayTool}；--merge-baseline 后 HEAD 854 集是新集子集；新增恰 17 条且逐条点名；672 条已解决条目仍在新集中；3 条永久 no-namespace 条目已说明 | python scripts/gate/namespace-path.py | CODE_ROOTS 加 Server/{RoomServer,MetaServer,ReplayTool} 三根（含头部注释同步）。--merge-baseline 重采：854→871。三条判据机械验证全 PASS：①HEAD 854… |
| T4 | B1-d 四件归位：时钟端口/日志/指标/进程壳 | T3 | 完成 | ServerClockPorts→Core/Clock/ClockPorts.cs(RoomServer.Core.Clock)；HostLog→Features/Logging；MetricsHttpListener→Features/Metrics；ServerLoop→Features/Hosting；旧位置零残留；两工程 0 错误 | dotnet build Server/RoomServer/RoomServer.csproj | 四件归位完成：Core/Clock/ClockPorts.cs(RoomServer.Core.Clock)、Features/Logging/HostLog.cs、Features/Metrics/MetricsHttpListener… |
| T5 | B1-e 解命名空间环：ServerLoop 脱宿主 + LoopStats 收窄 | T4 | 完成 | ServerLoop 无接受 ServerHost 的构造；ServerHost.LoopStats setter 非 public；Features/Hosting 不含 ServerHost；5 处测试调用点改写且 lambda 体与断言一字不改 | dotnet build Server/RoomServer/RoomServer.csproj；python scripts/gate/server-arch.py | 解环与 T4 搬迁同批完成（方案 B1 中间态规则强制要求，不可拆开）。三项判据：①ServerLoop 已删除 ServerHost 便捷构造，只剩通用构造 (IMonotonicClock, IDelayStrategy, Actio… |
| T6 | B1-f 接线与注册：L1 串入守卫 + toolchain 登记 | T5 | 完成 | test.py 的 L1 在 namespace-path 后串 server-arch；toolchain.json 含 quality.server-arch；摘链后 L1 输出不再有 quality/server-arch 段 | python scripts/toolchain.py check；python scripts/gate/test.py --suite L1 --profile PullRequest | 接线完成：test.py 新增 invoke_server_arch() 并在 L1/All 的 namespace-path 之后串入（第 284/352 行）；toolchain.json 注册 quality.server-arch… |
| T7 | B1-g C# 结构用例（反射驱动） | T4 | 完成 | 6 例全通过且改前为真红；四件在目标命名空间、旧命名空间 null、无 ServerHost 构造、LoopStats setter 非 public、四旧路径消失、CODE_ROOTS 含 Server | dotnet test Tests/LiteNet.Tests/LiteNet.Tests.csproj --filter FullyQualifiedName~ServerArchitecture --nologo | ServerArchitectureTests.cs 150 行 6 例（反射驱动，无 using 新命名空间、无 Trait）。判据：6/6 全绿（改前 6/6 全红）；主代理反向验证有效——注入一个接受 ServerHost 的构造后… |
| T8 | B1-h 文档回写：设计 §2.3/§8 + 进度 + 登记 + 代码地图 | T6, T7 | 完成 | 设计 §2.3 落结论 A 含 B 复活条件；§8 G2 分层口径含 S2 复活条件；代码地图 :154 改真；类设计.md:8 标结清+归档；施工进度新增一章；Apps 面 G2 新债挂 S2；Doc 套件通过 | python scripts/gate/test.py --suite Doc | 文档回写 4 份：①设计 §2.3 由『待裁决』改为『裁决 A』并写 B 的复活条件；②设计 §8 G2 改分层口径（Core 零 Console / Features 除 Logging+Metrics / Apps 暂豁免 + 复活条… |

## 任务详情

### T1 · B1-a 新增 server-arch.py 架构守卫

- 文件: scripts/gate/server-arch.py, scripts/tests/test_server_arch.py

### T2 · B1-b 给 namespace-path 加 --merge-baseline 并入不删

- 文件: scripts/gate/namespace-path.py, scripts/tests/test_namespace_baseline_merge.py

### T3 · B1-c namespace-path 纳入 Server 三根并重采基线

- 文件: scripts/gate/namespace-path.py, arch/namespace-path-baseline.json

### T4 · B1-d 四件归位：时钟端口/日志/指标/进程壳

- 文件: Server/RoomServer/Core/Clock/ClockPorts.cs, Server/RoomServer/Features/Logging/HostLog.cs, Server/RoomServer/Features/Metrics/MetricsHttpListener.cs, Server/RoomServer/Features/Hosting/ServerLoop.cs

### T5 · B1-e 解命名空间环：ServerLoop 脱宿主 + LoopStats 收窄

- 文件: Server/RoomServer/Features/Hosting/ServerLoop.cs, Server/RoomServer/ServerHost.cs, Server/RoomServer/HostAssembly.cs, Tests/LiteNet.Tests/ServerLoopTests.cs, Tests/LiteNet.Tests/ShutdownChainTests.cs

### T6 · B1-f 接线与注册：L1 串入守卫 + toolchain 登记

- 文件: scripts/gate/test.py, scripts/gate/toolchain.json

### T7 · B1-g C# 结构用例（反射驱动）

- 文件: Tests/LiteNet.Tests/ServerArchitectureTests.cs

### T8 · B1-h 文档回写：设计 §2.3/§8 + 进度 + 登记 + 代码地图

- 文件: Docs/设计文档/架构/服务端通用架构专项设计.md, Docs/施工进度/服务端装配与结构线.md, Docs/审计/服务端/登记/类设计.md, Docs/说明/14-代码地图与根目录.md

