# B4-b 抽象件抽取结果（实测）

> 2026-11-19 · 主代理执行。方案 §2 说抽 4 件，实测结果：**抽了 2 件，2 件不成立**。

## 已抽取（2 件）

| 抽象件 | 原 | 现 | 依据 |
| --- | --- | --- | --- |
| **Pump** | `Apps/GameRoom/Runtime/ServerLoop.cs`（190 行） | `Features/Hosting/Pump.cs`，类型 `Pump` / `PumpStats` | 设计「可注入时钟的定步进」；已注入 `IMonotonicClock` + `IDelayStrategy`，有界追赶，与业务无关 |
| **ActorMailbox** | `Apps/GameRoom/Realtime/RoomMailbox.cs`（286 行） | `Features/Realtime/ActorMailbox.cs`，类型 `ActorMailbox<,,>` / `ActorMailboxLane` / `ActorMailboxEnqueueResult` / `ActorMailboxCounts` | 设计「稳定键、有界邮箱、单写者」；三队列有界 + 显式拒绝 + 计数，泛型无业务耦合 |

两者都**只有 GameRoom 一个消费者**，但它们是设计抽象表点名的通用机制（非业务），放 `Features` 是「机制归口」而非预建。

## 未抽取（2 件，理由如下）

### Outbox：没有可抽的通用内核

`ISettlementOutbox` 的契约**每一行都是结算语义**：
- `Enqueue(MatchResultSummary summary, string[] seatAccountIds)` — 载荷是结算摘要 + 席位账号
- `TryMarkCompleted(string matchId)` — 幂等键是 matchId
- `TryAbandon(string matchId, string reason)`
- `ListPending()` 返回 `IReadOnlyList<PendingSettlement>`

`PendingSettlement` 本身就持有 `MatchResultSummary` 与 `SeatAccountIds`。

**结论**：它是有界幂等队列，但「幂等键」和「载荷」都绑死在结算域。抽成 `Outbox<T>` 需要把 `matchId` 抽象成 `key`、把 `MatchResultSummary` 抽象成 `TItem` —— 这等于**为一个消费者造泛型层**，违反设计「新增共享抽象须有实际复用场景」。

**处置**：保留在 `Apps/GameRoom/Storage/`。若将来 Meta 也需要 Outbox（例如战绩投递），届时再按两个真实消费者的共同形状抽取。

### RateLimiter：算法不同，不能合并

| | Room `RateLimiter`（205 行） | Meta `FixedWindowRateLimiter`（125 行） |
| --- | --- | --- |
| 算法 | **令牌桶** `Lane(Burst, RefillPerSec)` | **固定窗口** `_permitLimit` / `_windowMs` |
| 语义 | 允许突发，按速率恢复 | 硬窗口上限，窗口末重置 |
| 维度 | 多维（ipConnect/ipEntry/accountEntry/session） | 单维 |

不是同一算法的两份实现，是**两种限流语义**。合并必然改变一方行为。

**处置**（用户 2026-11-19 裁决「按这个方案继续」）：两者都归 `Features/Access/`，命名区分：
- `TokenBucketRateLimiter`（原 Room 那份，多维令牌桶）
- `FixedWindowRateLimiter`（原 Meta 那份，单维固定窗口）

**本批暂不移动**：两者各自只有本进程消费者，移到 Features 不产生共用收益，且 `TokenBucketRateLimiter` 依赖 `JoinAdmissionGate`/`SessionManager`（同批 Access 域件）。等 Access 域整体上提时一起做，避免半搬状态。

## 与方案 §2 的偏差汇总

| 方案原定 | 实际 | 原因 |
| --- | --- | --- |
| 抽 `Actor` | ✅ 抽了（改名 ActorMailbox） | — |
| 抽 `Pump` | ✅ 抽了 | — |
| 抽 `Outbox` | ❌ 不抽 | 无通用内核，契约全是结算语义 |
| 合并 `RateLimiter` | ⚠️ 不合并，但规划为两实现同域 | 算法不同（令牌桶 vs 固定窗口） |
| 不建 `SupervisedTask`/`AtomicConfig`/`VersionedSnapshot` | ✅ 未建 | 无第二消费者 |
