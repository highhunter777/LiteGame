# 实施任务清单：服务端架构迁移 B2：RoomServer 全量三层化 + Apps 面 Console 收口

> 本文件由 workflow.py 生成，请使用 `task` 子命令更新，勿手改。

## 任务清单

阶段：实施任务清单（breakdown） ｜ 完成 4/6（取消 0，阻塞 0）

| ID | 任务 | 依赖 | 状态 | 验收标准 | 验证方式 | 证据 |
|---|---|---|---|---|---|---|
| T1 | T1 基线处理：清点 RoomServer 条目 + merge + 定向删旧键 | - | 完成 | 第0步清单落盘；搬迁后 --merge-baseline 并入新键；定向删除旧的 Server/RoomServer/Program.cs 条目（不清表）；namespace-path exit 0；基线 871 净不变 | python scripts/gate/namespace-path.py | 第0步清点：RoomServer 相关基线条目仅 2 条（Program.cs + Properties/AssemblyInfo.cs）。执行：①--merge-baseline 并入（871→873，新增 Apps/GameRoom/… |
| T2 | T2 守卫改造：TRANSITION_DIRS 归零 + G2 扩 Apps 按形态 | - | 完成 | TRANSITION_DIRS 空字典；G2 对 Apps 按 CONSOLE_INFRA_PATTERNS 形态豁免；Console.Error/Out/In.WriteLine 必红；契约用例补 2 例全绿 | python -m unittest discover -s scripts/tests -p test_server_arch.py -t scripts/tests | 守卫改造 4 项：①TRANSITION_DIRS 清空（L1b 机制保留、表空不触发）；②CONSOLE_INFRA_PATTERNS 按整条调用形态正则（6 条）；③check_file 增 Apps 分支（G2 判据）；④conso… |
| T3 | T3 HostLog.Raw + 41 处 Console 收口 | T2 | 完成 | HostLog.Raw 新增且有调用点；Apps 面 Console.WriteLine 计数 0；6 处控制台基础设施保留；启动冒烟 4 条原文断言通过 | python scripts/gate/server-arch.py | ①HostLog.Raw 新增（EmitLine 共用环形缓冲+Sink，签名向后兼容）；②41 处 Console.WriteLine 全部收口：Program 22→HostLog.Raw、ServerHost 9→Raw、GmHtt… |
| T4 | T4 按组搬迁 41 件到三层 | T3 | 完成 | 41 件全在目标域目录；Application/Diagnostics 目录已删；两工程 0 错误；守卫 exit 0 | dotnet build Server/RoomServer/RoomServer.csproj | 41 件全部归位：Apps/GameRoom 21、Features/{Access 6, Diagnostics 6, Storage 5, Realtime 2, Metrics 2, Hosting 1, Logging 1}、Co… |
| T5 | T5 结构用例扩展 3 例 | T4 | 进行中 | 过渡目录不存在；Apps/GameRoom/Program.cs 存在；Apps 面无日志级 Console；9 例全绿 | dotnet test Tests/LiteNet.Tests/LiteNet.Tests.csproj --filter FullyQualifiedName~ServerArchitecture --nologo | - |
| T6 | T6 文档回写 | T5 | 待办 | 设计 §8 G2 去 Apps 豁免；代码地图改真；施工进度第9章；不统一路径 Apps G2 债结清；Doc 通过 | python scripts/gate/test.py --suite Doc | - |

## 任务详情

### T1 · T1 基线处理：清点 RoomServer 条目 + merge + 定向删旧键

- 文件: arch/namespace-path-baseline.json

### T2 · T2 守卫改造：TRANSITION_DIRS 归零 + G2 扩 Apps 按形态

- 文件: scripts/gate/server-arch.py, scripts/tests/test_server_arch.py

### T3 · T3 HostLog.Raw + 41 处 Console 收口

- 文件: Server/RoomServer/Features/Logging/HostLog.cs, Server/RoomServer/Program.cs, Server/RoomServer/ServerHost.cs, Server/RoomServer/GmHttpListener.cs

### T4 · T4 按组搬迁 41 件到三层

- 文件: Server/RoomServer/Apps, Server/RoomServer/Features

### T5 · T5 结构用例扩展 3 例

- 文件: Tests/LiteNet.Tests/ServerArchitectureTests.cs

### T6 · T6 文档回写

- 文件: Docs/设计文档/架构/服务端通用架构专项设计.md, Docs/施工进度/服务端装配与结构线.md, Docs/审计/服务端/登记/不统一路径.md, Docs/说明/14-代码地图与根目录.md

