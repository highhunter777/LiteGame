# Server/

服务端使用 .NET 8。房间内核和编排位于 `Features/Room/{Kernel,Hosting}`，统一由 `Features.csproj` 编译，命名空间为 `Server.Features.Room.{Kernel,Hosting}`。Unity 客户端通过 KCP 连接独立的 `GameRoom` 进程。

| 工程 | 职责 |
|---|---|
| `Apps/GameRoom/GameRoom.csproj` | 房间服入口；`Rooms` 管生命周期与调度，`Inbound` 接输入，`Access` 管会话与准入，`Storage` 管结算 |
| `Apps/Meta/Meta.csproj` | Meta 入口；HTTP 路由、账号、大厅、战绩与 Mongo 持久化 |
| `Features/Features.csproj` | 房间内核与编排、宿主节拍、日志、诊断、有界邮箱和跨进程契约 |
| `Core/Core.csproj` | 单调时钟等基础机制 |
| `ReplayTool/ReplayTool.csproj` | 回放房间记录与定位首个分歧帧 |

依赖方向为 `Apps → Features → Core`。从仓库根运行 `python scripts/gate/test.py --suite L1 --profile PullRequest`，门禁会先准备 Unity 与 .NET 共编的 `LiteGame.Sim`、`LiteGame.Net`、`LiteGame.Sync` 本地 NuGet 包，再按 `Tests/Tests.slnx` 验证。直接用 `dotnet build` 或 `dotnet publish` 前，从仓库根运行 `python scripts/build/pack-shared.py --ensure` 准备这三个包。目录和依赖守卫可单独运行 `python scripts/gate/server-arch.py`。
