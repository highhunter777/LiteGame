# 03 服务端、Sim与联机同步

> **定位**：说明服务端架构、确定性 Sim、TPS 瞄准判定、状态同步协议与全栈数据流排查。

## 1. 服务端架构与进程模型

服务端根为 `Server/`，依赖严格单向 `Apps → Features → Core`（由 `.csproj` 引用边界约束）：

- **`Server/Core`**：单调时钟、配置校验、有界队列等无回调纯机制。
- **`Server/Features`**：`Actor`（固定路由表与有界串行邮箱）、`Contracts`（注册与结算契约）、`Hosting`（统一宿主启停与优雅排空）、`Logging`/`Diagnostics`、以及 `Room/{Kernel,Hosting,Tables}`（权威房间内核与编排，被 `GameRoom` 与 `ReplayTool` 共用）。
- **`Server/Apps/GameRoom`**：独立 KCP 权威房间服。`RoomControlRouter` 按房间号和实例身份将控制/GM 消息投递到归属控制邮箱；`RoomLifecycle` 管理登记、预留回滚与终态摘路由；`RoomOutputApplier` 在宿主线程按显式房间应用回传并把普通房结算写入持久化 `FileSettlementOutbox`（`ISettlementOutbox`）；`RoomSeatBindings` 维护连接会话与账号映射。
- **`Server/Apps/Meta`**：ASP.NET Core 模块化单体，分 `Auth`（`/auth/guest` 访问令牌与 Mongo `ux_account_device`）、`Lobby`（`/lobby/*` 实例注册心跳、房间列表投影、建房与 Join Ticket 签发）和 `Profile`（`/matches/result` 幂等归档 `match_results` 与账本写入、`/matches` 账号战绩查询）。
- **`Server/Apps/LocalDev`**：单进程本地开发组合入口，进程内 `Actor` 邮箱直通（`route=local-mailbox`）替代 HTTP 往返，仅供本地联测。

## 2. 确定性 Sim、TPS 瞄准与地图数据

双端从 `Packages/com.litegame.shared/Runtime/Sim` 编译同一套确定性判定（禁用 `Console`、系统时钟、文件 IO、协议类型及静态可变状态）：

- **状态与步进**：`EntitySlot` + `AliveBitmap` + 平行定长数组构成世界状态（`WorldState`），新增同步字段需标注 `[StateLayer]` 并同步生成/维护 `CopyTo`、checksum 与快照编解码。`SimStep` 固定顺序：`Respawn → Input → Movement → Weapon → Shooting → FlushCommands → Cleanup → Frame++ → Match`。
- **TPS 单口径 `AimPoint`**：客户端 `NewInputIntentSource` 从屏幕中心 `ViewportPointToRay(0.5, 0.5)` 依次经 `SimRaycast` 对预测实体多胶囊、地图障碍、地面或射程球面求交，生成世界坐标 `AimPoint`（`(0,0,0)` 为无点）；开火/ADS 期间向 `AimPoint` 朝向并开启 `FireStanceFrames` 限速，`Alt` 自由观察冻结 `AimPoint` 与移动基准，`Q` 切换左右肩视角（纯视图侧）。
- **多胶囊 hitscan 与回溯**：命中射线从逻辑枪口 `MuzzleOrigin`（由 `MuzzleOffsetBaker` 烘焙自角色预设 `Muzzle` 锚点）射向 `AimPoint`；近处静态障碍截停射线。`SimRaycast.RaycastEntities` 先做 Broad-Phase 外包圆柱粗筛，再旋入目标局部系做 Narrow-Phase 多胶囊精测（`HumanoidHitboxProfile` / `tbhitbox.bytes`，同距按 `Head > Torso > Limb` 优先）；命中头部触发 `Crit`，伤害为 `基础伤害 × 距离线性衰减 × 部位倍率`。服务端在 `[当前帧-LagCompHistory, 当前帧]`（16 帧）回溯目标历史位置而保留射手当前权威位（同帧互杀时若射手当前已死则保留其历史生命与武器账本）。
- **地图烘焙与选图**：每张地图场景（首图 `arena01` 为 56×56 m、52 件代理）以 `MapCollision` + `spawn_*` + `MapBoundsMarker` 经 `SimMapBaker` 导出 `Luban/Data/Map/map_<图>.json` 并编译进双端 `tbmap.bytes`，携带 `content_digest`。开局 `JoinAck.map_id` 对齐视觉与判定选行。

## 3. 联机协议、预测同步与残差收敛

| 阶段 | 协议与机制 | 核对关键点 |
|---|---|---|
| 进房 | 可靠 `Join` → `JoinAck` | 校验 Join Ticket、安全信封密钥、`BuildHash`；`JoinAck.local_entity_id` 指明本机实体 Id |
| 开局 | 可靠 `StartGame` | 下发 `MatchRules` 与 `ConfigHash`；客户端复算 `CombatConfigDigest`，不符拒局 |
| 上行输入 | 不可靠 `Input`（携带最近未确认帧冗余） | 携带 `Move`/`AimPoint`/`Buttons`/`action_seq` 与已确认快照锚点；服务端 `InputGate` 校帧、限幅并覆盖 `EntityId` |
| 下行快照 | 不可靠 `StateSnapshot`（全量或相对基线差分） | 分公共槽位 `PublicStateSnapshot`、赛局 `MatchStateSnapshot`、本人私有 `PrivateStateSnapshot`；以公共状态校验 `checksum` |
| 战斗事件 | 独立包 `PacketType.CombatEvents` | `CombatEventWindow`（1s 老化、有界聚合）在预算内重发；客户端 `PublicCombatFeed` 按 `(kind, 双方, 帧)` 去重，重连不回播历史 |
| 预测与表现 | 本地预测 + 远端插值 + AOI 冻结 | 本机预测移动/开火窗（不预测命中/伤害/死亡），`ReconcileEventFilter` 抑制重演重复音效/特效；`LifeStartFrame` 变更触发无条件瞬移硬切；远端超 `AoiStaleFrames` 未收快照冻结位置并将移速置 0 |
| 重连 | `ReconnectRequest` → `ReconnectResponse` → `RestoreComplete` | 仅原席位可重连；恢复公共全量、比赛状态、本人私有状态与输入历史 |

## 4. 全栈数据流与校验值排障

| 症状 | 排查链路与工具 |
|---|---|
| 登录后大厅无房 / Join 无回应 | 查 Room → Meta `/lobby/instances/register` 心跳与通告地址；查客户端 UDP 17777 出入站、安全信封密钥、Join Ticket 与 `BuildHash` |
| 已进房但无法开局 | 查房间阶段、房主 `StartMatchRequest` 及双端 `CombatConfigDigest` 是否一致 |
| 本机能动，远端不动或卡顿拉回 | 比对同一房间/席位/逻辑帧：上行输入帧 vs Room 已处理帧、`InputGate` 丢弃原因、快照确认基线与下行队列积压 |
| 判定分叉或和解误差 | 相同初始条件与权威输入下对比全量 world checksum；部分实体偏差查 `ComputeVisibleChecksum` / `ComputeEntityPublicChecksum`；用 `Server/ReplayTool` 回放取首个分歧帧 |
| 命中数值正确但无反馈 | 查 `BattleEntityView.Events` → `CombatFeedbackEventBridge` 与 `PublicCombatFeed` 订阅寿命及 `ReconcileEventFilter` |
| 结算完战绩页为空 | 确认是否为普通房（`sandbox` 测试房跳过结算）；查 Room Outbox 重试、独立结算密钥及 Meta `/matches/result` 落库日志 |
