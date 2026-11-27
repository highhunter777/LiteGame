# 云端GM通道专项设计

> 现行专项。裁决云端测试的 GM 写权限、执行线程与隔离。总体信任边界见[GM 与调试分层](GM与调试工具分层专项设计.md)。

## 1. 形态

房间服进程内新增一个**极小的 HTTP 管理端点**：

| 项 | 值 |
|---|---|
| 端口 | `gm_port`（配置，**缺省 0 = 关闭**）；云上取 `9101` |
| 绑定 | `gm_bind`（配置，缺省 `127.0.0.1`；云上取 `10.8.0.1`）。**装载期拒绝 `0.0.0.0` / `::` / 空**——公网暴露即配置错误，fail-fast |
| 方法 | 仅 `POST`（GET 一律 404，避免被顺手 curl/爬虫探到） |
| 鉴权 | Header `X-GM-Key`，与环境变量 `LITENET_GM_KEY` **恒定时间比较**（复用 `SecureEnvelopeCrypto.FixedTimeEquals`）；**密钥空 ⇒ 拒绝启动本端点**（fail-closed） |
| 载荷 | `application/json`，`{"room":"<roomId>","player":<n>}` 一类最小字段 |
| 响应 | `200 {"ok":true,...}` / `401` 未授权 / `404` 动作或房间不存在 / `409` 房间状态不符 / `503` 宿主暂存满载或关闭 |

密钥**只走环境变量**，不进 `roomserver.json`、不进仓库、不回显。

---

## 2. 线程模型（硬约束）

`SubmitCommandTo` 在 `_mailboxRouting == false` 时会**同步** `ExecuteCommandTo`——若在 HTTP 线程直接调用，等于外部线程改权威状态。故：

- HTTP 写线程鉴权、解析、校验已发布的房态，再向有界 `RoomOperatorQueue` 暂存动作和实例地址。`host_tuning.gm_queue_capacity` 缺省 64，允许 1–1024；已取走但未处理完的批次仍占额度。满载或开始排空后返回 503，不受理，也不驱逐已受理项。
- `200 {"ok":true,"queued":true}` 只确认宿主受理。宿主按 FIFO 转发到地址对应的原控制邮箱，运行态仍由归属 Worker 串行写入。`/gm/settle-flush` 留在宿主处理。失效地址、已关房或无法入控制邮箱的动作不重路由、不自动重试。
- 优雅排空先停止 GM 写入，再处理已受理批次。观察 `roomserver_gm_queue_full_total`、`roomserver_gm_queue_closed_total`、`roomserver_gm_actions_not_forwarded_total` 区分拒绝与受理后未转发；后者不是 Worker 执行回执。
- 读类动作（`/gm/rooms`）读发布的只读投影，不占写队列额度。隐藏标记在房间登记前绑定实例；未指定房号的规则操作只选择唯一在册未关闭隐藏房。踢人预检不读活会话，执行方再核席位。

---

## 3. 动作集

| 动作（HTTP 路径） | 实现路径 | 语义 |
|---|---|---|
| `/gm/rooms` | `ServerHost.RoomSummaries(includeHidden: true)` | 房间号/阶段/在座/期望/地图（近似快照；含隐藏房） |
| `/gm/start` | `RoomCommand.StartEarly(ownerPlayerId)` | 不等满员强制开局。**发起席位必须是 owner**（内核校验），无 owner ⇒ 409 |
| `/gm/abort` | `RoomCommand.Shutdown(ShutdownReason.Operator)` | 与进程排空同口径的运维终止 |
| `/gm/kick` | `RoomCommand.Disconnect(connectionId)` + 传输层断连 | 踢席位（按 `player` 找会话连接） |
| `/gm/rules` | `MatchTestRules` 规则位（见 §6） | 云端测试房判定面开关（1=免死 / 2=无限弹药 / 0=关）；只对隐藏测试房开放 |
| `/gm/settle-flush` | `ServerHost.FlushSettlementOutbox()` | 立即回灌待提交结算（验结算链用） |
| `/gm/diag-list` | `RoomDiagnosticsService.ListFileSummaries()` | 诊断目录文件清单（名/字节/修改时刻）；诊断未启用 ⇒ 404 `{"ok":false,"error":"diagnostics disabled"}` |
| `/gm/diag-fetch` | `RoomDiagnosticsService.ResolveFile(name)` + 文件流 | 请求体 `{"file":"<目录直下文件名>"}`；命中回传 `application/octet-stream`（非 JSON），回传上限 64 MB ⇒ 413。**文件名即能力边界**：分隔符/`..`/非纯文件名 ⇒ 400，不存在 ⇒ 404 |

**诊断下载的安全口径**：读面只暴露诊断目录**直下**文件（`ResolveFile` 拒绝一切路径形态）；GET 依旧 404；响应大小上限独立于存储上限（存储保留策略归 `RoomRunStore`）。

**不做的动作与原因**：

- **转移房主**：新增 `RoomCommandKind` 会改变 `Server/Features/Room/Kernel/RoomCommand.cs` 的权威命令语义，需单独评审授权和席位交接规则。现有操作是 `kick` 当前 owner，由下一席位按规则接任。
- **判定面 GM**（免死/弹药/爆头）：见 §6，单独立批。

### 3.1 契约单源（机器可读）

动作集与请求/响应字段的唯一出处是 [`Server/Apps/GameRoom/gm-contract.json`](../../../Server/Apps/GameRoom/gm-contract.json)（schema v1：`transport` / `status` / `actions[]` / `success`）。消费面：

- **CLI** `scripts/deploy/gm.py`：客户端之外唯一运维调用面；动作表、必填字段、请求体与路径全部从契约派生（`scripts/_gm_contract.py`），不再维护第二份 `ACTIONS`；`--help` 之外的无参用法行也由契约动作名生成。
- **服务端** `Server/Apps/GameRoom/Monitor/GmHttpListener.cs` 持有路由 switch；L0（`l0-dep-scan.py`）静态扫描该文件的 `"/gm/<动作>"` 字面量并与契约对账。
- **客户端与编辑器隔离**：Unity 客户端与编辑器不直连 `/gm/*` 端点、不持有 `LITENET_GM_KEY`；若代码扫描发现未声明或越界的 `/gm/<动作>` 字面量，L0 报漂移。
- **测试** `scripts/tests/test_gm_contract.py`：契约 ↔ 服务端路由 ↔ CLI 一致对账；`tests/test_toolchain_domains.py` 之外不另立动作清单。

新增/修改动作的顺序：改契约 → 改 `GmHttpListener` 路由与字段解析 → CLI 自动跟随 → 跑 L0 与 GM 契约测试。契约只描述协议，不复制服务端实现细节（队列/线程/房间状态机仍在 §2/§3 正文）。

---

## 4. 门禁（四件套，缺一不可）

1. **默认关闭**：`gm_port=0` 不创建监听器（与 `metrics_port` 同形态，行为零变化）。
2. **绑定面**：只绑隧道地址 `10.8.0.1`；装载期拒绝通配地址（§1）。
3. **密钥**：`LITENET_GM_KEY` 空 ⇒ 启动失败/降级并告警；比较用 `FixedTimeEquals`；**不进配置文件**。
4. **审计**：每个动作一行 `Console.WriteLine("[GM] action=… room=… arg=… result=…")`，落到 `C:\litegame\room\out.log`。

调用面：从开发机走 SSH 隧道（`ssh -L 9101:10.8.0.1:9101 litegame-cloud`）再 `curl`；后续可接进 `scripts/deploy/gm.py`。

---

## 5. 结算与战绩口径

- `room/abort` 沿用既有 `Shutdown(Operator)` 语义（与进程排空同源），**不是**"无痕清房"：它按既有路径走完 Finishing/Settling。若要不留战绩地清场，先 `kick` 全部席位（走 `AllPlayersLeft` 路径）。
- `room/start` 提前开局本身不改变结算口径；`sandbox`（不限时/无击杀上限）房间**不会自然结束** ⇒ 不会有结算产出，模板语义见[云侧部署说明](../../说明/12-云侧部署与联机测试.md#43-模板规则集不是地图)。
- 云端测试房（判定面 GM，§6）**必须被结算面标记并排除**（不进战绩/统计）。

---

## 6. 判定面 GM（云端测试房限定形态）

- 形态：服务端侧注入（客户端下发 = 给客户端开挂接口，且《GM与调试工具分层设计》§3 明确判定面覆写"不进摘要、不可重放"）——`/gm/rules` 动作，**只对带模板建的云端测试房**（不进大厅列表的隐藏房）生效，普通房一律 409。
- 范围：免死 + 无限弹药两个规则位（`MatchTestRules.GmFlags`；随快照下发，客户端据此同值预测）。
- 红线：① 仅云端测试房生效（判据与大厅隐藏过滤同源）；② **不进 `CombatConfigDigest` / 联机身份摘要**；③ 该房**结算被拒**（跳过结算入盒，客户端仍收到终局 `MatchEnded`）；④ 不落盘，进程重启即失效。
- 落地路径：宿主 owner 形态在权威循环内直接替换规则引用；**Worker 执行形态经 `RoomInstance` 待办交接**，由归属 Worker 在驱动开头落地（判定与快照读到同一份规则）——不新增 `RoomCommandKind`，BuildHash 与线格式不变。

---

### 9.3 失败语义

| 情况 | 结果 |
|---|---|
| 模板名非法（字符/长度） | `400 invalid-request` |
| 模板名在房间服不存在 | 显式拒绝进房，不回落 `default_template` |
| 未授权客户端请求 `sandbox` | `403`，并按"越权建云端测试房"记审计 |
| 请求空 template | 走 `default_template=standard`（普通房，正常结算） |

### 9.4 授权

| 方案 | 做法 | 强度 | 代价 |
|---|---|---|---|
| A 账号白名单 | Meta 配置 `dev_accounts`，建房/开 GM 前比对 | 强（服务端唯一判定） | 每加开发者改配置并重启 |
| **B 云端测试房口令（推荐）** | Meta `gm_room_key`（进 `deploy/.env`，不入库）；口令恒定时间比对通过才盖章 `gm=true` | 中（口令泄露=可开，限测试期） | 一条配置；开发运行态从本地部署配置读取口令发起建房，不手输 |
| C 票据 dev 标志 | 开发者先经"提权"端点换 dev 票据 | 强 | 多一条状态链 |

红线：**授权判定只在服务端（Meta）**；开发客户端能发起请求不等于已授权，未授权一律 403 并审计。

### 9.6 协议与版本

| 变更 | 共享闭包 | BuildHash | 客户端重打包 |
|---|---|---|---|
| 票据 v3→v4（`Template` 段） | 否（`META_EXTRA_FILES`） | 不变 | 否（票据不透明） |
| `CreateRoomCommand.template/gmKey` | 否（Meta 私有） | 不变 | 否 |
| 开发运行态云端测试房建房入口 + CreateRoom 带参（含地图） | 是（客户端代码） | 变 | 是 |
