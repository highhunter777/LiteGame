# Meta服务专项设计

> 现行专项 v1.4 · 2026-11-19。ASP.NET Core 模块化单体以 HTTPS/JSON 承载 Auth、Lobby、Profile。Room 通过本地验签、实例心跳与有界结算提交对接。Mongo 持久化账号、库存、账本和归档。Redis 仅持可重建或限时数据。商业门槛见[服务端总设计](商业级通用服务端框架总设计.md)，物理边界见[服务端通用架构](服务端通用架构专项设计.md)。

## 错误、时间与版本

- **错误统一形状** `{code, messageKey, args}`；`code` 是稳定机器可读标识，`messageKey` 交给本地化，`args` 只放非敏感参数。错误码表归 `Contracts` 单源，客户端不解析自由文本。
- **时间字段一律 UTC**，使用带时区的 ISO-8601；禁止本地时间与隐式时区推断。
- **版本字段分工**见[服务端总设计](商业级通用服务端框架总设计.md)的版本契约。接口在拒绝版本不匹配时返回稳定原因码（"过旧/过新/不兼容"三类可区分），不只返回一个布尔。
- **JSON 规范化必须版本化**：固定字段/表/id 排序、类型、字符串编码、整数宽度、浮点表示、缺省/缺失规则与 schema 标识；拒绝非有限值，规定负零语义。幂等键与任何摘要都算在规范化结果上，不能依赖序列化器默认行为。

## 幂等与并发

- **所有外部写操作带 `requestId`/`operationId`**；数据库唯一键是**最终幂等裁判**，不以应用层重试纪律代替。
- **库存使用 revision CAS**（`expectedRevision`）；CAS 失败返回可区分的冲突码，不静默覆盖。
- **响应丢失后的重放必须返回原结果或首次结果**，不得二次生效；重复提交只允许生效一次。
- 幂等窗口、客户端重试与超时都是**有界的**：上限、退避与放弃条件在配置中显式声明。

## 访问令牌

- 登录产出的访问令牌绑定 `accountId`、签发时刻、过期时刻、`audience` 与令牌版本；校验必须验证**签名、过期、audience 与用途**，任一项失败即拒绝（fail-closed）。
- 游客登录以 `deviceId` 为 get-or-create 业务键：同设备重复请求返回同一 `accountId`，首次创建由 Mongo 唯一索引 `ux_account_device` 裁决并由存储端赋予创建时刻；账号 ID 由签发端 CSPRNG 生成。
- 访问令牌采用 `v1.kid.accountId.jti.audience.purpose.iatMs.expMs.sig` 线格式，HMAC-SHA256 签名，`kid`/`audience`/TTL 由宿主配置注入；密钥缺失时 Auth 功能关闭，不回退内存存储。
- HTTP 入口为 `POST /auth/guest`，成功返回 `accountId`、Bearer 访问令牌与 `expiresAtMs`；缺少真实密钥或 Mongo 依赖时返回稳定 503 错误码，非法请求返回稳定 400 错误码。
- 令牌**不进日志**。
- 刷新与吊销：刷新令牌与访问令牌分离；吊销以 `jti`/版本号在服务端可判定，不依赖客户端配合。

## Join Ticket

Join Ticket 是 Meta 与 GameRoom 之间**唯一**的身份接缝，必须满足：

- 绑定 `playerId`/`accountId`、`roomId`/`matchId`、过期时刻、`nonce`、`build`/`sim` 版本与 `audience`。
- 由 Meta 签发，`GameRoom` 本地验证；对局热路径**不查询** Profile 数据库。
- 有效期**短期**；`nonce` 用于重放判定，`GameRoom` 维护有界的一次性消费窗口。
- 拒绝语义 **fail-closed**：任何校验失败即作废该票据，不降级为"仅警告"。
- `KCP cookie` 只解决连接探测，**不等同**业务身份、加密或完整性保护——不得以 cookie 存在宣称身份已校验。

封闭测试同信任域使用 HMAC-SHA256 共享验证器。公开部署目标采用非对称签发与本地公钥验证。两端共编 `JoinTicketFormat`。

## 签名原语、密钥与轮换

**裁决：RSA-2048 + PKCS#1 v1.5 + SHA-256，与 `SignatureVerifier` 同源。**

- 发布签名与公开部署的非对称签发采用同一签名原语。换算法前须验证目标客户端、服务端与密钥轮换全链兼容。
- **密钥标识**：签名信封携带 `kid`，验签方按 `kid` 选择公钥；轮换期间新旧公钥并存。
- **轮换与撤销**：必须有可执行流程与到期策略；禁止把"换密钥"实现为需要同时停机的操作。
- **私钥永不入库**、不进入仓库或客户端产物；由受控签名环境持有，经 Secret Provider 注入。
- **失败语义**：验签失败、`kid` 未知、描述过期、时钟回拨、长时间离线，各自有明确结果；**不得仅依赖本地系统日期断言安全**。

**客户端时钟回拨与离线**：票据与令牌的过期判定以**服务端时钟**为准；客户端本地时间只用于提前刷新，不作为拒绝或接受的依据。

## Lobby：房间注册与分配

- **实例注册**：`GameRoom` 实例启动后向 Lobby 注册（实例 ID、版本、房间容量、当前占用、健康状态），并周期性上报；心跳超时即从可分配集合移除。
- **容量驱动分配**：Lobby 只在**已上报容量**的实例间分配；不按估算值分配，不把运行中的新 Match 分给正在 drain 的实例。
- **drain 协同**：实例置 readiness=false 后，Lobby 立即停止向其分配新 Match；既有房间按[服务端通用架构](服务端通用架构专项设计.md#进程并发与排空)排空。
- **版本准入**：Lobby 分配时校验 `protocolVersion`/`simVersion`/`buildHash` 兼容性；协议或 Sim 不兼容的发布采用**版本并存**——旧 Match 继续由旧实例完成，新 Match 只进入新实例。
- 首发大厅建自定义房时，Lobby 按兼容性和容量分配承载实例。选房加入时，客户端提交所选房号，由 Lobby 路由到房间归属实例。房型和入口见[玩法策划](../游戏玩法/玩法策划总设计.md#首发大厅与开局)。
- **Join Ticket 在此签发**：Lobby 完成分配后签发 绑定房间的票据，与 `roomId`/`matchId` 一并下发。
- **Match 状态投影**：Lobby 展示的房间/对局状态是 GameRoom 上报事实的**投影**，不是权威；投影过期即降级显示，不猜状态。

现行接口与分配：

| 接口 | 权限与结果 |
| --- | --- |
| `POST /lobby/instances/register` | 实例密钥鉴权，注册兼作心跳，过期移除，表满拒新。 |
| `GET /lobby/rooms` | 实例密钥鉴权，返回房间投影。 |
| `GET /lobby/rooms/public` | 玩家访问令牌鉴权，返回可见房间与实例投影。 |
| `POST /lobby/join-ticket` | 玩家访问令牌鉴权，分配实例并按其构建身份签发绑定房间的票据。 |
| `POST /lobby/create-room` | 同一签发用例和响应。Meta 分配唯一房号，房间随首入座物化。`mapId`、`expectedPlayers` 写入票据，由 Room 验证。 |

- 实例按玩家占用、房间占用、Ordinal 实例标识排序。声明构建与可用实例不符返回 `lobby.version-mismatch`，没有可用容量返回 `lobby.no-capacity`。
- 房号避让已上报房间和限时保留集，保留窗口覆盖签发至首入座上报。当前注册表驻 Meta 单进程内存，多实例部署共享可重建注册表。

## 数据原则

- MongoDB 使用**副本集模式**。事务范围限于同次账本写入及其关联的 Profile 更新。
- 后续库存使用 `revision CAS`。Loadout 进局前预留，结算时确认或释放。
- **`GameRoom` 不保存永久库存，不接受客户端上报奖励数量**。
- 局外物品、装备、货币的唯一权威是 `ProfileService`；客户端只发 UseCase。

## 结算 Outbox / Inbox

```text
RoomRuntime 冻结 MatchResult
→ GameRoom 本地持久 Outbox
→ 后台组装并提交结算请求
→ Meta 幂等归档并提交逐玩家账本
→ 返回原结果或首次结果
→ Outbox 标记完成
```

- **结算唯一键**为 `operationId` 与 `(playerId, matchId, settlementType)`。超时、重启或网络重试时，同一笔结算只应用一次。
- **幂等裁判在数据库**：唯一索引冲突即判定为重复，返回首次结果而非报错给调用方。
- 持久化归档与逐玩家账本均确认后，才向房间返回结算成功。部分成功后重试时，归档和账本各自按唯一键去重。
- **重启恢复**：进程重启后 Outbox 可恢复并继续提交；已确认的结算不丢、不重。
- **可观测**：`settlement_outbox_pending`、`settlement_retry_total`、`settlement_idempotent_hit_total` 为必备指标——`idempotent_hit_total` 持续增长是上游重试异常的早期信号。

- `POST /matches/result` 使用独立结算实例密钥。Lobby 注册凭据无结算写权限。GameRoom 收到 2xx 确认 Outbox，可恢复错误做有界指数退避。
- 归档 `match_results` 以 `matchId` 唯一，存储端赋完成时间，按 `players.accountId` 建索引。`GET /matches` 只查令牌账号，`limit` 为 1–100。
- 逐玩家经 `ISettlementLedger.ApplyAsync` 追加账本，缺省操作号为 `match:{matchId}:{playerId}`。账户映射沿 `SeatAccountIds` 传递。

## 宿主装配

- 配置依次由默认值、`appsettings.json`、`META_` 环境变量和命令行覆盖，经 `IOptions<T>` 单源持有。配置对象使用可绑定属性。
- `Build()` 与 `StartAsync()` 同在配置校验异常处理范围。无效配置输出脱敏错误并非零退出。SIGTERM 与 Ctrl+C 走同一排空路径。

## 健康检查

| 端点 | 语义 |
| --- | --- |
| `/live` | 进程事件循环仍能响应 |
| `/ready` | 配置、Mongo（及启用的 Redis）、后台服务正常，且实例未处于 drain |
| `/metrics` | 指标出口 |

## 预算与容量

**不虚构数字。** 以下为必须建立的口径与杠杆，具体数值在首次容量测试后写入本节：

| 口径 | 说明 |
| --- | --- |
| 单实例并发连接/请求 | 由容量阶梯测试确定，不按估算写死 |
| 登录/票据签发时延 | 记录 p95/p99 与失败分类 |
| 结算吞吐与积压 | Outbox 待处理量与重试率的上限，超限即告警并降级 |
| 存储 | 索引规模、单账号文档数、Ledger 增长速率与归档策略 |
| 连接池与队列 | Mongo 连接池、后台队列、限流桶**均有显式上限与清理策略** |

设计要求：**任何队列、缓存、票据窗口与重试缓冲都必须有显式容量与清理策略**。

## 测试矩阵

测试分层遵循[测试开发框架总设计](../测试与性能/测试开发框架总设计.md)。

| 层级 | 覆盖 |
| --- | --- |
| L0 | 依赖方向（`Contracts` 不被反向引用；Meta 类型不得进入 `Server/Features/Room/Kernel`）；Secret 与凭据扫描；错误码表与 DTO 生成物一致性；`GetHashCode()` 不用于持久化标识与协议字段 |
| L1 | 错误码与规范化 JSON 稳定性；幂等键语义；revision CAS 冲突路径；票据/令牌的过期、篡改、重放、`audience` 不符、`kid` 未知与**时钟回拨**；配置校验失败拒绝启动 |
| L3 | 真实 HTTP + **Mongo 测试容器**：唯一 Ledger 与事务重试；Outbox 提交前后失败、响应丢失、重复提交；进程重启后 Outbox 恢复；限流分层生效；drain 期间不再分配新 Match |
| L4 | 目标容量下长稳；Mongo 暂停、磁盘受限、Outbox 堆积与恢复；滚动升级与回滚演练；备份恢复演练 |

**必备故障矩阵**：每个持久化确认点**前后**终止进程；票据重放与篡改；Mongo 不可达；Redis 不可达降级；结算重复提交 100 次只生效一次。
