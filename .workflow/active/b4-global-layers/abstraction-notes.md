# B4-b 抽象件核实记录

> 2026-11-19 · 主代理实测。方案 §2 说要"合并 RateLimiter 两处为一份"，实测发现**不成立**。

## RateLimiter：不能合并（算法不同）

| 维度 | Room 的 `RateLimiter`（205 行） | Meta 的 `FixedWindowRateLimiter`（125 行） |
| --- | --- | --- |
| 算法 | **令牌桶**：`Lane(Burst, RefillPerSec)`，按速率补充令牌 | **固定窗口**：`Window { _permitLimit, _windowMs }`，窗口内计数 |
| 维度 | 多维（ipConnect / ipEntry / accountEntry / session），按 key 分桶 | 单维（permitLimit），按 key 分窗口 |
| 语义 | 允许突发（burst 内瞬间放行，之后按速率恢复） | 硬性窗口上限（窗口内不超过 N 次，窗口结束重置） |
| 输出 | `bool TryAcquire*(key, nowMs)` | `bool TryAcquire(key, out retryAfterMs)` |

**结论**：不是"同一算法的两份实现"，是**两种不同的限流语义**。强行合并会改变其中一方行为（要么 Room 失去突发容量，要么 Meta 失去窗口语义）。

**处置**（需用户确认）：
- **方案 A（推荐）**：各自保留，但都归 `Server/Features/Access/`，命名区分 `TokenBucketRateLimiter` / `FixedWindowRateLimiter`。二者都是"限流"能力，属同一域；不合并实现。
- 方案 B：保留在两处（Room 一份、Meta 一份），不算 `Features` 抽象件——但这与"两进程共用 Access 域"的意图不符。

## 另 3 件的核实结论（待段二执行时验证）

| 抽象件 | 结论 | 依据 |
| --- | --- | --- |
| `Actor`（RoomMailbox） | 可抽：`RoomMailbox<TInput,TControl,TOutbound>` 是通用三队列有界邮箱，只有 GameRoom 用 | 泛型化良好 |
| `Pump`（ServerLoop） | 可抽：60Hz 有理数锚点 + 追赶有界，时钟/延迟已可注入 | 构造已注入 `IMonotonicClock`/`IDelayStrategy` |
| `Outbox`（SettlementOutbox） | 可抽：`ISettlementOutbox` 有四态结果（Appended/Duplicate/RejectedFull/Failed），幂等键 + 有界 | 接口已存在 |
| `SupervisedTask`/`AtomicConfig`/`VersionedSnapshot` | **不建**（无第二消费者，方案已定） | — |
