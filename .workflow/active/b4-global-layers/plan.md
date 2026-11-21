# 方案：B4 · 全局三层 + 按功能模块划分 + 抽象件解耦

> 2026-11-19 · 用户裁决：①程序集 `Server.Core`/`Server.Features`/`Server.Apps.*`；②`Features` 严格准入；③`Contracts→Features/Contracts`、Mongo→`Features/Storage`；④**单进程内按功能模块划分（路径 B：目录 + 收敛入口）**；⑤**抽象件能真正解耦就直接用**。
> 本文待审阅，未开工。

## 1 划分依据（回答「依据是什么」）

**一个目录 = 一个功能模块**。判定用四条可验证标准（不是主观感觉）：

| # | 标准 | 怎么验 |
| --- | --- | --- |
| 1 | **独占状态**：该功能有自己的状态要维护 | 目录内是否有状态字段/集合（设计原文「先确定谁独占写入」） |
| 2 | **单一变化原因**：改一个业务规则只动本目录 | 是否总被同一类需求一起改动 |
| 3 | **经入口对外**：其他模块只调门面/接口，不碰内部类型 | 跨目录引用只允许指向目录根的公开类型 |
| 4 | **可独立测试**：能不依赖其它模块的内部细节验证 | 目录内是否有可直接构造的用例 |

**明确不用**：技术分层名（`Inbound/`、`Boot/`、`Runtime/`、`Services/`、`Utils/`）——它们描述“怎么实现”，不描述“是什么功能”，且会把同一功能拆散。守卫 G3 已禁止 `Utils/Common/Helpers/Services`。

## 2 抽象件先落地（这是解耦的抓手）

实测：8 件抽象中**只有 `RateLimiter` 有独立类型**，其余都是散在各业务类里的雏形：

| 抽象件 | 现有雏形 | 位置 | 抽取动作 |
| --- | --- | --- | --- |
| `Actor` / `Pump` | `RoomMailbox<TInput,TControl,TOutbound>`（有界三队列 + 计数） | `Features/Realtime` | 抽为 `Server/Features/Realtime/` 的通用 `ActorMailbox<T>`；`RoomMailbox` 保留为它的**实例化** |
| `Pump`（定拍） | `ServerLoop`（60Hz 有理数锚点 + 追赶有界） | `Apps/GameRoom` | 抽为 `Server/Features/Hosting/Pump`（时钟/延迟可注入），`ServerLoop` 变成薄配置 |
| `Outbox` | `ISettlementOutbox` + `FileSettlementOutbox`（幂等键/有界/四态结果） | `Features/Storage` | 抽通用 `Outbox<TItem>`（有界追加/幂等键/重启续投）；结算侧保留策略 |
| `RateLimiter` | `RateLimiter`（分桶/TTL）+ Meta 的 `FixedWindowRateLimiter` | 两处各一份 | **合并为 `Server/Features/Access/RateLimiter`**，Meta 的改为调用它（消掉平行件） |
| `SupervisedTask` / `AtomicConfig<T>` / `VersionedSnapshot<T>` | **无雏形** | — | **本批不建**：没有第二消费者，建了就是预建（设计「新增共享抽象须有实际复用场景」） |

**判据**：抽象件只在「已存在 ≥2 处重复实现」或「本次重构必然产生第 2 个消费者」时抽取。上表前 4 行满足；后 3 行不满足，**明确不做**（避免为假想需求设计）。

## 3 目标形态

```
Server/
├─ Apps/
│   ├─ GameRoom/   exe · Server.Apps.GameRoom
│   └─ Meta/       exe · Server.Apps.Meta
├─ Features/       lib · Server.Features（严格准入：≥2 进程）
│   ├─ Hosting/    Pump（定拍抽象件）
│   ├─ Logging/    HostLog
│   ├─ Realtime/   ActorMailbox（Actor 抽象件）
│   ├─ Storage/    Outbox（抽象件）+ Mongo 适配
│   ├─ Access/     RateLimiter（抽象件，两进程合并后唯一实现）
│   ├─ Diagnostics/回放与现场包
│   └─ Contracts/  跨进程线形状
└─ Core/           lib · Server.Core
    └─ Clock/      单调时钟
```

> 严格准入后 `Features` 仍保留 `Hosting`/`Realtime`/`Storage`/`Access`，**理由变了**：不再是「Room 在用」，而是「这里放着跨进程抽象件」——与设计「抽象件归 Features」一致。

## 4 单进程内按功能模块划分

### 4.1 `Apps/GameRoom/`（功能模块）

| 模块目录 | 功能 | 独占状态 | 入口类型 |
| --- | --- | --- | --- |
| （根） | **进程装配**：CLI/配置/密钥/组合根 | `RoomServerConfig`、`HostTuning` | `Program`、`HostAssembly` |
| `Rooms/` | **房间生命周期与承载**：建房/回收/Worker 调度 | 房间表、Worker 池 | `ServerHost`（门面）、`RoomRegistry` |
| `Inbound/` | **入站**：连接、Join、重连的准入与派发 | 会话映射 | `IInboundPorts` |
| `Boot/` | **启动装载**：表与图装载 | 装载缓存 | `ServerTableLoader`、`ServerMapLoader` |
| `Ops/` | **运维**：GM、Lobby 注册、指标出口 | 注册心跳 | `GmHttpListener`、`Ops` |
| `Settlement/` | **结算**：入盒与提交 | Outbox 策略 | `SettlementSubmitService` |

> `Access/`（RateLimiter 等）与 `Realtime/`（Mailbox）、`Storage/`（Outbox 实现）**上提到 `Features`**（抽象件归口）。
> `ServerLoop` 上提为 `Features/Hosting/Pump`。

### 4.2 `Apps/Meta/`（功能模块）

| 模块目录 | 功能 | 入口类型 |
| --- | --- | --- |
| （根） | 进程装配：配置/宿主装配 | `Program`、`MetaHost`、`MetaConfig`、`MetaServiceRegistration` |
| `Endpoints/` | HTTP 端点与响应收口 | 各 `*Endpoints`、`MetaResults` |
| `Auth/` | 访客登录与令牌 | `GuestLoginUseCase`、`AccessTokenService` |
| `Lobby/` | 建房、实例注册、票据签发 | `CreateRoomUseCase`、`InstanceRegistry`、`JoinTicketIssueUseCase` |
| `Profile/` | 战绩应用 | `ApplyMatchResultUseCase` |
| `Ops/` | 实例鉴权/限流（改用 Features 的）/指标/启动迁移 | `InstanceKeyAuth`、`Ops`、`MigrationStartupService` |

## 5 收敛入口（路径 B 的核心工作）

按功能分目录后，必须同时把跨目录的**直接类型引用**收敛成入口调用，否则只是换文件夹。实测耦合现实：

| 枢纽 | 入度 | 现状问题 | 收敛做法 |
| --- | --- | --- | --- |
| `ServerHost`（1957 行） | 被 14 个文件依赖 | 谁都直接摸它的内部方法 | 拆为「房间表门面 `IRoomCatalog`」（Rooms）+「入站编排」（Inbound）各自入口；`ServerHost` 退化为装配点 |
| `RoomInstance`（336 行） | 被 8 个文件依赖 | 入站三件 + 队列 + 注册表都直接碰 | 只暴露 `IRoomSeat`（席位操作）+ `IRoomStatus`（只读状态），内部类型模块私有 |

**代价必须说清**：这两个是热路径核心类，收敛入口会动它们的公共面，回归面最大。建议**分两步**：
- B4-b 先按功能搬目录（不动内部引用）；
- B4-c 再收敛两个枢纽的入口（独立验收，可单独回退）。

## 6 落地步骤

| 批 | 内容 | 验证 |
| --- | --- | --- |
| **B4-a** | 建 `Server/{Core,Features,Apps}` + 4 个 csproj；搬 `Core/Clock`、`Features/{Logging,Diagnostics,Contracts}`；守卫改扫 `Server/` 根 | 4 工程 0 错误；守卫 exit 0 |
| **B4-b** | 抽 4 件抽象（Actor/Pump/Outbox/RateLimiter 合并）；`Apps/GameRoom` 6 模块 + `Apps/Meta` 6 模块；搬 88 件；测试改引用 | 全量 L1；两 exe 冒烟；`build-hash --check` |
| **B4-c** | 收敛 `ServerHost`/`RoomInstance` 入口（模块私有化内部类型） | 同上 + 结构用例钉住「跨模块只经入口」 |

## 7 影响面

| 项 | 数 |
| --- | --- |
| 源码搬迁 | 88 件 |
| 抽象件抽取 | 4 件（新增/合并） |
| 新工程 | 4 |
| 枢纽类改造 | `ServerHost` 1957 行、`RoomInstance` 336 行（B4-c） |
| 测试文件改引用 | 113 |
| BuildHash | 必须重跑（Meta 源集路径变） |
| 双编包 / Unity | 不受影响 |

## 8 待确认

1. **抽象件只抽 4 件**（Actor/Pump/Outbox/RateLimiter），`SupervisedTask`/`AtomicConfig`/`VersionedSnapshot` 本批不建（无第二消费者）——认可？
2. **游戏房 6 个功能模块**（装配 / Rooms / Inbound / Boot / Ops / Settlement）与 **Meta 6 个**（装配 / Endpoints / Auth / Lobby / Profile / Ops）——认可？
3. **B4 拆三步**（a 骨架 → b 搬运+抽象 → c 收敛入口），还是想一次性做到 c？
