# 服务端 Actor 迁移验收

## 实例注册与心跳

- 2026-11-21，工作区未提交。Fantasy 官方源码 `6c43c98` 在仓外只读对照；只采用跨所有者入队的调度原则，不引入依赖或源码副本。
- GameRoom 注册和心跳共用类型化消息端口。`LocalDev` 进程内直接投递，独立服务经原鉴权 HTTP 投递，Meta 同一有界单消费者邮箱处理。进房、结算、查询、客户端和战斗协议未迁移。
- 独立测试：Meta Lobby 44/44（含串行非内联、队列满、排队取消和停机排空四项临时测试）；GameRoom 心跳 7/7。真实进程拓扑 2/2，每种收到三次心跳、只投影一个实例；Ctrl+C 后均退出 0。临时测试和脚本已移除。
- 主代理：`LocalDev` 隔离输出编译 0 错误 0 警告；服务端分层守卫 0 违规、自测 8/8；Doc 门禁通过。共享哈希 `a0ab214b7b51af88` 不变，Meta 哈希 `74d58aa9728e47a2` 已生成并通过双哈希校验。
- L1 PullRequest 在 .NET 测试之前被本批未改的 `Assets/Tests/EditMode/Battle/Hud/BattleMatchTimerEditModeTests.cs` 命名空间守卫拦截。保留原状；不视为全量 L1 通过。没有新增未接线服务，未结清的服务端登记保留原状。

## 大厅签票、开房与房间列表

- 2026-11-21，工作区未提交。Meta 对注册、心跳、签票、开房和房间列表使用同一有界单消费者邮箱，注册与玩家请求各有独立排队配额。原 HTTP 鉴权、票据验签和房间 Worker 入座不变，未改战斗协议、60Hz 或客户端。
- 独立测试连续 3 轮，每轮 6/6：跨消息 FIFO、两类容量及拒绝指标隔离、排队取消及开始后返回结果、停机排空、房间投影深拷贝。未发现需修复的本批缺陷，无新增测试源码留存。
- 主代理：`MetaServer.Tests` 153/153；`LocalDev` 隔离构建 0 错误、14 条生成读码命名警告；服务端分层守卫扫描 131 文件、0 违规；Doc 门禁通过。
- 双哈希重生成并通过校验：共享 `a0ab214b7b51af88` 不变，Meta `efae8efcb27f2e29`。L1 仍被同一 Unity 命名空间问题拦截；额外 `LiteNet.Tests` 全量尝试在仓外找不到仓内测试数据，改用仓内隔离产物后被 VSTest 父进程监视权限中止，不算通过。本批未验双拓扑真实签票入房。

## 大厅真实进房复验

- 2026-11-21，结算迁移前的基线产物。`LocalDev` 和独立 `Meta + GameRoom` 均在独立端口、临时 Mongo 库完成真实游客登录、建房签票、安全信封和 KCP 入房。各收到正确实例的 `JoinAck`，核对首席位、房主、地图、人数和 60Hz；拒绝误匹配实例、端点和异常输出。仅统计真实进房，不把终止测试子进程计为优雅排空通过。

## 结算 Actor 与真实落账

- 2026-11-21，工作区未提交。Outbox 后台经类型化端口提交，`LocalDev` 直接入队，独立部署经原鉴权 HTTP 入队，两者共用 Meta 有界单消费者结算邮箱。房间 Worker 不等待 HTTP 或 Mongo；战斗协议、60Hz 和客户端不变。
- 基线和迁移后未修复的 Meta 均因同一真实房间载荷的负 `seed` 返回 400，造成 journal 从 `s` 进入弃置 `x`，未落库。修复仅移除 Meta 对种子的非负限制，按原有有符号 `long` 契约原值落库；非法 `finalFrame` 仍返回 400。
- 修复后独立验收 2/2：两种拓扑各用隔离模板显式指定负种子，经真实游客登录、KCP 入房和开局，双方收到 `TimeLimit` 并查到战绩。每场 journal `s → c`，Mongo 各为归档 1、账本 2、修订 2，负种子原样持久化。重启后重投原 `s` 行，重复计数为 1，Mongo 记录不变。`LocalDev` 无结算 POST；独立部署以结算凭据提交返回 200，以大厅凭据提交返回 401。证据：`Library/ActorQa/settlement-logs/topologies-signed-seed.log`。
- `LocalDev`、Meta、GameRoom 隔离构建通过；Meta 155/155，LiteNet 结算 33/33，真实 Mongo L3 通过 6 项、外接服务原用例跳过 1 项，临时结算邮箱测试 3/3。一次性夹具已移除。真开火夹具未取得击杀，不计入通过。
- 服务端架构守卫 134 文件、0 违规，自测 8/8。共享哈希 `a0ab214b7b51af88` 不变，Meta `5ac5c5020873f8c4`，双哈希校验通过。`GET /matches` 仍走公开只读端口，不认定全服 Actor 隔离完成。
- Doc PullRequest 门禁通过。L1 PullRequest 仍在 .NET 测试前被现有 `Assets/Tests/EditMode/Battle/Hud/BattleMatchTimerEditModeTests.cs:10` 命名空间错误拦截；本批不改客户端或存量测试，不计全量 L1 通过。

## 共享 Actor 运行时

- 2026-11-21，工作区未提交。`Features/Actor` 提供类型化固定地址路由、有界串行邮箱。大厅与结算共用机制但独立消费；大厅两类配额共用 FIFO。Meta 在装配时绑定路由，LocalDev 仅传路由表；独立部署的原 HTTP 鉴权入口投递到同一路由。房间 Worker、消息优先级、战斗协议及客户端不变。
- 独立测试：临时 Actor 测试 5/5，钉住地址与精确类型、重复注册、路由表冻结、FIFO、配额、取消、过载、异常隔离及排空。先复现委托逆变误接同地址异型消息，再以不变的绑定类型修复。清理临时测试后 Meta 155/155，LiteNet 定向 56/56。
- 真实双拓扑复跑 2/2：注册和心跳更新，两人 KCP 入房、`JoinAck` 60Hz、自然结束及双方查战绩。每场 Outbox `s → c`、归档 1、账本 2，负种子原值保留。LocalDev 注册和结算 POST 均为零；独立部署结算鉴权返回 200，大厅凭据返回 401。首轮独立部署有一次 503 未定位、复跑未复现；本轮未复验击杀和重启重投。证据在 `Library/ActorQa/runtime-logs/`。
- 三宿主构建通过；服务端架构守卫 140 文件、0 违规，自测 8/8；共享哈希 `a0ab214b7b51af88` 不变，Meta `223209fcfdc307a0`，双哈希校验通过。Doc 门禁通过；L1 仍被同一存量 Unity 测试命名空间问题拦截。房间 Worker 寻址及其他跨所有者读写尚未全面迁移。

## 房间控制面寻址

- 2026-11-21，工作区未提交。生产控制命令经 `RoomControlRouter` 按房间号与实例身份投递；注册表仍是唯一索引。GM 入暂存时固定目标，摘路由前注销本房未用重连票据。原控制邮箱、归属 Worker、控制与输入优先级、战斗协议和 60Hz 不变。
- 独立验收 LiteNet 定向 176/176（含临时回归 13 项）：拒绝旧地址和错房信封，满载/关闭不消费票据、不唤醒；同号重建不继承旧 GM 命令或票据，新房票仍可一次性重连。其他房间票据与淘汰顺序不变；临时测试已清理。
- 真实进房 2/2：`LocalDev` 和独立部署均完成注册、签票、KCP 入房和后续心跳人数回报。真实进程未复验重连、GM、结算。证据：`Library/ActorQa/room-routing-logs/`。
- LocalDev 组合构建、服务端架构守卫（143 文件、0 违规，自测 8/8）、双哈希校验和 Doc 门禁通过。完整 L1 仍被存量 Unity 测试命名空间问题拦截。GM 暂存仍无界，其他跨所有者读取尚未全面迁移。

## GM 有界暂存

- 2026-11-21，工作区未提交。`host_tuning.gm_queue_capacity` 缺省 64，允许 1–1024。待处理与在途批次共用额度；满载或停止接纳返回 503，200 仅表示已受理。优雅排空等待在途批次和在册房间；失效地址或控制邮箱拒绝时不绕路、不重试，并记录未转发计数。
- 独立测试 17/17，LiteNet 全量 592/592（含这 17 项）。验证并发容量、FIFO、在途批次、关闭及强制丢弃计数，以及房间关停或控制邮箱满后不旁路。真实回环 HTTP 校验 401、200、满载和排空 503、额度释放后可重新受理、读接口不受写队列影响。临时测试已清理；证据保存在 `Library/ActorQa/gm-bounded-logs/`。
- LocalDev 组合构建、架构守卫、GM 契约测试 4/4、双哈希及 Doc 门禁通过。全量 L1 仍被存量 Unity 测试命名空间拦截；本批未部署云服，不改客户端、战斗协议、60Hz 或房间控制优先级。

## 读侧所有权收口

- 2026-11-21，工作区未提交。`GET /matches` 继续直读令牌账号的持久化归档；大厅列表会清理 TTL，仍走大厅邮箱。GameRoom 心跳以一次登记快照聚合总量与明细，GM 踢人用已发布的席位投影预检，执行仍由所有者复核。隐藏房在登记前确定可见性，计入总占用、从大厅明细排除。
- LiteNet 全量 580/580（含临时专项 5 项，已移除）；回环 GM HTTP 验证受理与断开分离、断线保留席位仍占用但不可踢；宿主回归校验隐藏房重建、规则目标选择和席位编号边界。Meta 155/155，含双拓扑进房与人数心跳 2/2。
- `GET /matches` 本轮只复验未装配存储返回 503，未接 Mongo；双拓扑未复验重连、结算或进程级 GM。组合构建、架构守卫、双哈希和 Doc 门禁通过；全量 L1 仍被存量 Unity 测试命名空间问题拦截。证据在 `Library/ActorQa/read-boundary-logs/`。

## 提交前真实链路复验

- 2026-11-22。修正 `BattleMatchTimerEditModeTests` 命名空间，Unity 重编译无错误、目标 EditMode 5/5；测试工程排除本地旧产物目录，L1 可编译并实际运行。
- 真实本地双拓扑 2/2：游客登录、签票、安全信封 KCP 入房、60Hz JoinAck、鉴权 GM 开局和踢线、原席位重连和恢复、双方 TimeLimit、按账号查询真实 Mongo。修复重绑时保留席位 Principal 与 BuildHash 后，每场一份归档、两条账本，负种子原样持久化，Outbox 完成且未弃置。临时用例已移除。证据：`Library/ActorQa/precommit-chain/logs/real-chain.trx`。
- L1 不计通过：客户端接口归属守卫 1 项失败，Meta 的两项既有进程用例在 L1 默认输出布局下找不到 Debug 宿主。独立构建的真实进程链与 L1 默认产物布局是不同验证项。

## ServerHost 职责拆分

- 2026-11-22，未提交。`RoomLifecycle` 管登记、预留回滚及终态摘路由，`RoomOperatorService` 管 GM 预检、暂存和转发。复用注册表、邮箱及归属 Worker；建房发布、GM FIFO、终态回传及注销票据的顺序不变。
- 新宿主组合构建通过，LiteNet 全量 575/575。复用上轮回环客户端夹具的编译产物，连接新构建的 LocalDev 和独立服务；真实双拓扑 2/2，覆盖 60Hz 入房、GM 开局与踢线、重连、超时结算及 Mongo 双账号查询。证据：`Library/ActorQa/host-split-logs/`。
- 架构守卫 145 文件、0 违规，双哈希、Doc 门禁通过。L1 仍为上轮同一项客户端接口归属失败及两项默认输出布局缺宿主 DLL；本批未改客户端、Sim 回环、战斗协议和帧率。

## Worker 回传、席位与结算交接

- 2026-11-22，未提交。`RoomOutputApplier` 按显式房间应用输出，删除宿主的临时当前房间状态；`RoomSeatBindings` 统一宿主入座、重绑、释放与结算账号映射。保持会话代次校验、迟到入房补偿、终态回传顺序、隐藏房不落账和正式房 Outbox 行为。
- LocalDev 组合构建通过，LiteNet 全量 575/575；用上轮回环夹具的编译产物连接本轮新建的真实宿主，双拓扑 2/2（60Hz 入房、GM、重连、自然结算、Mongo 双账号查询）。证据：`Library/ActorQa/output-split-logs/`。
- 架构守卫 147 文件、0 违规，双哈希和 Doc 通过。L1 仍为上轮相同三项失败；客户端、Sim 回环、战斗协议、60Hz 与控制队列优先级未改。

## 功能模块归位

- 2026-11-22，未提交。房间信封归 GameRoom 的 Rooms；Meta 业务 HTTP 归 Auth、Lobby、Profile，通用 HTTP 基础设施不搬。表和地图加载归 Features/Room/Tables，ReplayTool 的项目引用和构建产物均不再依赖部署入口。
- LiteNet 全量 575/575、Meta 155/155、真实双拓扑 2/2；Unity 重编译无错误。构建计划 14/14、架构守卫 8/8、双哈希和 Doc 通过；握手共享哈希不变。L1 只剩两项默认布局缺宿主 DLL，隔离产物中的对应进程用例均通过。证据：`Library/ActorQa/module-layout-logs/`。

## 房间准入、Meta 存储与房间邮箱归位

- 2026-11-22，未提交。GameRoom 入站分发与 `SessionRegistry` 归 `Rooms`，准入、限流及重连归 `Rooms/Admission`。账号 Mongo 适配器归 `Auth/Mongo`，账本与战绩归 `Profile/Mongo`，共享迁移等留在 `Storage/Mongo`，实例密钥校验归 `Auth`。房间三通道邮箱归 `Features/Room/Hosting`，撤销空置 `Realtime` 域。
- 三宿主组合构建通过。LiteNet 575/575、Meta 155/155、真实 Mongo 定向 16/16。复用既有回环测试产物连接本轮构建的宿主，真实双拓扑 2/2，覆盖 60Hz KCP 入房、GM、原席位重连、自然结算及 Mongo 双账号查询。证据：`Library/ActorQa/domain-cohesion-logs/`。
- 服务端架构守卫扫描 149 文件、0 违规，自测 8/8。Doc 门禁与 `git diff --check` 通过。共享哈希仍是 `a0ab214b7b51af88`，Meta 哈希为 `6f38320bafca9121`，双哈希校验通过。
- L1 复跑通过命名空间及构建阶段。Meta 的 `ProductionProcessesRegisterIssueAndJoin` 两种拓扑仍因默认 Release 布局缺少用例硬编码的 Debug 宿主 DLL 失败，L1 未通过。

## Meta 进程测试清理

- 2026-11-22，按用户裁决删除 `ProductionProcessesRegisterIssueAndJoin` 的 `LocalDev` 与独立进程两个分支及专用宿主路径生成接线。失败发生在测试夹具加载 DLL 时。保留大厅邮箱与 HTTP 测试，以及 L3 的联机和持久化用例。上一批本地真实双拓扑证据仍见 `Library/ActorQa/domain-cohesion-logs/real-chain.trx`。
- `python scripts/gate/test.py --suite L1 --profile PullRequest` 构建通过，Meta 121/121。全量 L1 剩余 1 项失败，`LiteFramework.Core.Tests` 的顶层目录守卫报告 `Assets/HybridCLR` 未登记。结果见 `TestResults/*-pullrequest-20261122-044841.trx`。
- Meta 全集 Release 复跑 153/153，结果见 `TestResults/meta-process-cleanup-full.trx`。Doc 门禁通过。
