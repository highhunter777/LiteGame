# 服务端与Meta商业化总设计

> 现行总设计 · v2.1 · 2026-11-27。裁定 G4/G5 服务端商业化正确性加固、Meta 安全轮换与持久恢复（含配枪方案存储与票据注入），以及帧同步重议条件。

## 1. 上线正确性加固目标（P0-1 至 P0-6）

| 编号 | 目标契约与加固要求 | 验收判据 |
|---|---|---|
| P0-1 精确时间轴 | 使用 `Stopwatch` 整数有理数 `start + floor(n * frequency / tickRate)` 计算帧截止时间；注入 `IMonotonicClock` / `IDelayStrategy`；追赶超预算记 dropped debt 与过载指标；`Step()` 固定 `dt=1/60` | 虚拟时间 10 分钟精确调度 36,000 帧，30/60/120Hz 零累计漂移 |
| P0-2 输入隔离 | `PendingInputRing` 每槽保存 `frameNumber`、`SimInputFrame[playerCapacity]` 与 valid bitset；按 `(frame, playerId)` 去重并清理复用槽 | 2–8 人同帧输入各自独立消费，零串位与覆盖 |
| P0-3 数值协议闸 | `Move`/`Aim` 校验有限值与向量范围；解析前限制包长、UTF-8 字节数与 `repeated` 元素数；非法包计数拒绝且日志脱敏 | NaN/Infinity/超长载荷/随机字节 fuzz 不污染 Sim、不泄漏内存 |
| P0-4 可信 ACK/背压 | 每会话维护单调 `LastAcceptedAckSeq` 与有界发送 ledger；仅释放已确认序号字节；优先从底层传输读取真实 pending bytes 供 `NeedsFull` 判断 | 不得以全局 send queue 估算充当 ACK 依据 |
| P0-5 版本摘要分层 | 严格区分 `protocolVersion`、`simVersion`、`buildHash`、`configHash`（规范化 JSON 固定字段排序/类型/浮点规则）与 `contentVersion`；拒绝响应返回可区分原因码（过旧/过新/不兼容） | 跨平台规范化摘要一致；禁用 `GetHashCode` 作协议或持久标识 |
| P0-6 身份与重放 | Join Ticket 绑定 `playerId`/`roomId`/过期/`nonce`/版本/`audience`；Reconnect Ticket CSPRNG 一次性消费；KCP cookie 不充当身份校验 | 篡改、过期、重放、`audience` 不符与时钟回拨均 fail-closed |

## 2. Meta 服务持久化、密钥轮换与容灾目标

- **密钥与非对称签发**：公开部署目标采用 RSA-2048 + PKCS#1 v1.5 + SHA-256 与 `kid` 密钥标识；支持不停机平滑密钥轮换（新旧公钥并存）与撤销；私钥仅经 Secret Provider 注入，永不入库或进日志。令牌与票据过期均以服务端时钟为权威。
- **数据一致与幂等**：MongoDB 采用副本集模式；外部写请求携带 `requestId`/`operationId`，数据库唯一键作最终幂等裁判；扩展库存使用 `revision CAS`（`expectedRevision`），`GameRoom` 永不持永久库存。所有时间字段一律 UTC ISO-8601，错误统一 `{code, messageKey, args}`。
- **结算与故障矩阵**：结算 `Outbox` 与 Meta `Inbox` 必须通过 L3/L4 故障矩阵——每个持久化确认点前后强杀进程、Mongo 不可达/暂停后恢复、Redis 不可达降级、同笔结算重放 100 次仅生效一次、实例排空停止新配并在配置时限内收尾在途房间；运维端点严格分离 `/live`、`/ready` 与 `/metrics`，必备指标含 `settlement_outbox_pending`、`settlement_retry_total`、`settlement_idempotent_hit_total`。
- **配枪方案与入局单向注入**：账号 5 套免费配枪方案（主/副武器 id + 当前出战索引）由 Meta MongoDB 按 `accountId` 持久化，写路径强制 `expectedRevision` CAS 与共享 `LoadoutRules` 合法性校验；签发 Join Ticket 时读取当前出战方案写入签名覆盖字段，房间在 `StartMatch` 首次 Spawn 时一次性灌入 `EntityLoadoutState`（重连不重灌），局内选枪变更永不回写 Meta。
- **多实例 Lobby**：当前注册表驻 Meta 单进程内存；多实例横向扩展时迁移至共享可重建注册表并带实例容量与心跳 TTL 清理。

## 3. G5 商业 Beta 验收门槛

- **时间轴与输入**：10 分钟 36,000 tick 无漂移；非法输入与 fuzz 零崩溃。
- **容量与性能**：目标容量下（由阶梯压测实测定版，不虚构房间数）`Sim/tick` 工作时长 p99 `< 8ms`、CPU 保留 ≥ `30%` 余量；连接池、邮箱、限流桶与重试缓存均有显式上限与清理策略。
- **长稳与弱网**：24 小时无崩溃、无无界队列或内存泄漏；`150ms RTT + 10% 丢包/乱序` 收敛且单慢连接不阻塞他房；重连 5 秒内恢复。
- **运维与发布**：L0–L4 全绿，产物/摘要/SBOM 可追溯；完成滚动升级、灰度撤回、排空与 Mongo 备份回滚演练。

## 4. 暂缓与否决路线

| 路线 | 理由 | 重新考虑的条件 |
|---|---|---|
| 确定性帧同步 / 同构建混跑多同步范式 | 需重做数值层与跨平台重放验证，并倍增发布测试矩阵 | 实测带宽或权威步进成为不可解瓶颈，且能隔离独立策略程序集与房间版本 |
| 跨进程事件总线 / Saga 分布式事务 / 位置透明迁移 | 隐藏失败与延迟，违反显式超时重试与状态单写原则 | 确有不可拆分的多进程原子需求或跨实例迁移需求且定义好丢失/重复语义 |
| `Core` 持有回调或生命周期 / 房间由线程池任务自调度 | 破坏无回调纯机制与固定顺序可重放确定性 | 永不（`Core` 保持纯机制，确定性房间保持归属单线程步进） |
