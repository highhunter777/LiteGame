# Shared 基座与同步架构专项设计

> 现行专项 · v1.1 · 2026-12-01。裁定 `Packages/com.litegame.shared` 的六程序集职责分离、内存热冷粗粒度 SoA 布局、LiteSim 无状态扩展基座、单源声明式代码生成管线、热路径快照字段差分与全包统一命名宪法。

## 1. 架构定位与四条铁律

`Packages/com.litegame.shared` 定位为 **确定性数学与几何（`LiteMath`）+ 确定性规则内核（`LiteSim`）+ 单源声明式同步与编解码管线（`LiteSim` → `LiteProtocol` → `LiteCodec` / `LiteSync`）+ 传输封装（`LiteNet`）**，不承载通用业务框架（DI、ECS、EventBus、日志实现或运行期反射）。

1. **六程序集单向无环**：按职责分离为 `LiteNet`、`LiteMath`、`LiteSim`、`LiteProtocol`、`LiteCodec`、`LiteSync` 六个程序集与根命名空间；`LiteNet`、`LiteMath`、`LiteProtocol` 独立无内部依赖，`LiteSim → LiteMath`，`LiteCodec → {LiteProtocol, LiteMath, LiteSim}`，`LiteSync → {LiteProtocol, LiteMath, LiteSim}`（`LiteCodec` 与 `LiteSync` 互不依赖），全包 `noEngineReferences: true`。
   - `LiteMath`：纯确定性数学底层（`SimMath`/`SimVector3`/`SimTrig`/`SimTrigTables`/`BitMath`/`SimRng`/`IeeeProbe`）与通用几何射线原语（`Geometry/SimCapsuleRaycast`/`SimGeometryRaycast`）。
   - `LiteSync`：热路径二进制缓冲与快照差分重建（`Binary/`、`Snapshot/`）、帧驱动与预测回滚基建（`Pipeline/FrameDriver`/`FramePump`、`Input/InputPrediction`、`Replay/`、`Aoi/`、`Diagnostics/WorldDiff`）。
   - `LiteCodec`：控制面封包路由与输入/事件编解码（`PacketCodec`/`PacketWriter`/`InputPacker`/`CombatEventCodec`）。
2. **数据与行为彻底分离**：一切可恢复状态存于 `WorldState` 的定长值类型数组中；一切玩法扩展逻辑必须是无状态纯函数，禁止持有实例字段或读写 `public static` 可变状态。
3. **单一真相源驱动同步**：同步层次、粘滞/差分语义、线字段映射只在 `LiteSim` 结构体（`[StateLayer]`）与 `packets.json` 声明一次，Checksum、快照摘要、脏位掩码、编解码与表清零全由生成器产出。
4. **运行期零分配、零反射**：扩展分派走静态数组下标查表（O(1)）；热路径快照编解码走复用缓冲与值类型读写，严禁热路径逐帧 `new` 消息对象。

## 2. 内存热冷粗粒度 SoA 布局

坚持 **粗粒度 SoA（按访问域与热冷分表）+ 表内 AoS**，不做全量每字段一数组的细粒度纯 SoA：

| 平行表（定容 `MaxEntities`） | 同步层次 | 核心字段与访问边界 |
|---|---|---|
| `EntityState[]`（纯公共热表） | 全字段 `Public` | `Id`、`Pos`、`Vel`、`Yaw`、`Hp`、`Flags`、`Shield`、`Kills`、`Deaths`、`SelectedWeapon`、`ActiveWeaponDefId`、`FireStanceFrames`、`CorpseFrames`、`SpawnPointIndex`、`RespawnFrame`、`InvulnerableUntilFrame`、`LifeStartFrame`（约 88B，高频扫描与快照零冷字段污染） |
| `EntityInternalState[]` | 全字段 `Internal` | `JumpArmed`、`CoyoteFrames`、`ClimbFramesLeft`、`ClimbTotalFrames`、`ClimbStartX/Y/Z`、`ClimbTargetX/Y/Z`、`FaceExitTurning`、`SemiFireArmed`（仅移动/输入/武器内部判定与全量回滚访问） |
| `EntityLoadoutState[]` | 全字段 `Private` | `PrimaryWeaponId`、`SecondaryWeaponId`（仅复活/选枪与本人私有快照同步访问） |
| 子表与分型表 | 按字段 `[StateLayer]` | `Weapons[]`（`WeaponState`）、`Actions[]`（`ActionState`）、`Status[]`（`StatusState`）、`MatchBag[]`（`BagSlotState`）、`Resources[]`、`SpreadBloom[]`、`Items[]`（`ItemState`）、`Projectiles[]`（`ProjectileState`）、`Zones[]`（`ZoneState`）、`Match`（`MatchState`） |

表级生命周期原语（`CopyTablesTo`、`ClearAllTables`、`ClearEntitySlot`、`ResetCombatRuntimeTables`）统一由 `WorldState.Tables.g.cs` 生成，禁止在各系统或重建器中手写零散 `Array.Clear`。

## 3. LiteSim 无状态玩法与技能扩展基座

- **帧上下文 `ref struct SimStepContext`**：栈上零分配聚合当帧只读配置与输入（`MapData`、`CombatConfig`、`WeaponCatalog`、`SimInputFrame[]`、`ModePolicy`、`MatchTestRules`、`ResolveCombat`、`AdvanceMatch`，后续扩 `ActionCatalog`/`StatusCatalog` 不改任何 System 签名）。所有系统统一签名 `Run(WorldState s, in SimStepContext ctx)`。
- **冻结固定管线顺序**：`Respawn → Input → Action → Movement → Weapon → Shooting → Projectile → Zone → Item → Status → FlushCommands(≤3 轮) → Cleanup → Frame++ → Match`。未启用阶段以活跃计数/位图 O(1) 跳过。
- **通用静态分派器 `StaticTable<TKey, THandler>`**：面向封闭枚举，底层为枚举整数值下标的只读定长数组；构造期强制校验全枚举覆盖（缺项即抛异常），运行期 O(1) 零分配、零虚调用。
- **模式规则策略 `ModePolicy`**：挂载于 `GameModeCatalog` 的 `GameModeDef`，封装 `OnMatchStart`、`OnWarmupEnd`、`CanDamage`、`OnKill`、`CheckEndCondition`、`SelectWinner`、`PickSpawnPoint`。新增 TDM 等模式仅注册新策略，不改主循环与伤害/计分系统。
- **动作/状态/效果三件套（随玩法排期落地）**：`ActionSystem` 唯一管 60Hz 整数帧窗口状态机（`None → Windup → Active → Recovery → None`）、打断优先级、`CastToken` 去重与 CD/充能账本；`EffectPipeline` 将伤害/治疗/挂状态/生投掷物/生区域/位移收口为有界 `EffectOp` 统一进 `CommandBuffer`；`StatusSystem` 采用每帧从基值派生重算修饰属性，免疫回滚漂移。

## 4. 单源同步管线与热路径字段差分快照

- **协议分层**：控制面低频可靠消息（`Join`、`StartGame`、`Reconnect*`、`RoomSeats`、`MatchEnded`、`OwnerChanged`、`StartMatch*`、`Leave`、`MismatchReport`、`Heartbeat`）保留 Protobuf；热路径高频快照（`PacketType.StateSnapshot`）升级为 **Ack-Baseline + 生成式 `uint32` Field-Mask Delta + 紧凑二进制流**，8 人移动帧压至 `< 400 B`（远低于 KCP 不可靠 1194B 上限）且解码零托管对象分配；首期保留 IEEE 754 `float` 精确编码以兼容现有逐位 checksum 和解。
- **Ack-Baseline 防丢包与 AOI 完整初始化**：服务端每房维护 32 帧轻量化快照摘要环（`SnapshotBaselineRing`）及每席位最近已确认可见位图，按 `InputMessage.ack_snapshot` 选择基线帧 `B` 逐字段计算 `FieldMask`。基线缺失或槽位新入 AOI 时自动 `FieldMask = AllBits` 全槽初始化；未确认的字段变化自动持续携带直至客户端 ack，彻底取代 1s 猜测式粘滞窗。客户端维护对称的 32 帧摘要环按 `BaseFrame + FieldMask` 原地重建，仍保留逐槽公共 `Checksum`、`VisibleChecksum` 与 `MatchChecksum` 和解机制；重连复用同一全量二进制快照格式，不留新旧双路径。
- **单源代码生成与门禁**：`scripts/codegen/gen_sync_code.py` 从 `[StateLayer]` 统一生成 `*.Sync.g.cs`、`WorldState.Tables.g.cs`、`EntitySnapshot.g.cs` 与快照编解码生成物，并在 `--check` 门禁中与 `battle.proto` 双向对账；`Packages/com.litegame.shared/Runtime/Protocol/packets.json` 作为唯一信封清单生成 `PacketType.g.cs` 与 O(1) `MessageParser[256]` 路由表 `PacketCodec.g.cs`。

## 5. 统一命名宪法

| 角色 | 统一后缀 / 规则 | 典型收敛示例 |
|---|---|---|
| 编译期锁定常量 | `*Constants` | `SimConfig` → `SimConstants` |
| 世界/实体状态 struct | `*State`（弃用 `*Slot`/`*Runtime`/`*SlotData`/`*StateData`） | `SimWorldState` → `WorldState`；`EntitySlot` → `EntityState`；`WeaponRuntime` → `WeaponState`；`ActionRuntime` → `ActionState`；`StatusSlotData` → `StatusState`；`MatchBagSlot` → `BagSlotState`；`MatchStateData` → `MatchState` |
| 状态机/阶段 enum | `*Phase` / `*Kind`（枚举永不叫 `*State`） | `WeaponSlotState` → `WeaponPhase`；`SimMatchPhase` → `MatchPhase` |
| 单条定义 / 数值包 / 集合 | `*Def` / `*Config`（消灭 `*Values`） / `*Catalog`（替代 `*Table`） | `GameModeDefinition` → `GameModeDef`；`CombatValues`+`CombatConfig` → `CombatConfig`；`MovementValues`+`MovementConfig` → `MovementConfig`；`EntityValues` → `EntityConfig`；`AoiSettings` → `AoiConfig`；`WeaponTable` → `WeaponCatalog` |
| `Sim*` 前缀白名单 | 仅防冲突基础类型保留，其余一律去前缀 | 保留 `SimConstants`/`SimMath`/`SimVector3`/`SimRng`/`SimTrig`/`SimRaycast`/`SimSpread`/`SimStep`/`SimStepContext`/`SimChecksum`/`SimInputFrame`；其余去前缀（`MapData`、`WorldCommand`、`WorldDiff`、`ReplaySession`） |
| 目录与 Codec 对称 | 单数领域名；编解对称 | `Simulation/` → `Pipeline/`、`Actions/` → `Action/`、`Weapons/` → `Weapon/`；`SimWorldStateSnapshot` → `WorldSnapshot`、`EntitySnapshotEntry` → `EntitySnapshot`、`SnapshotReassembler` → `SnapshotApplier`、`AuthoritativeFrameInfo` → `ReconcileFrameInfo` |

## 6. 路线取舍

| 否决路线 | 否决理由 | 重新考虑的条件 |
|---|---|---|
| 全量细粒度纯 SoA（35 个标量数组） | 256 实体热表仅 ~22KB，细粒度拆分破坏单实体局部性并令回滚 `CopyTo` 裂成 35 次小拷贝 | 实体上限扩至数千且引入 Burst/SIMD 批量管线 |
| 线侧列式压缩（Wire SoA）+ 浮点定点量化 | 8–16 人规模下相对 Field-Mask 额外收益有限，浮点量化会破坏现有 IEEE 754 逐位 checksum 和解 | 单房人数扩至 32+ 且实测 Field-Mask 后仍逼近 1194B 上限 |
| 保留 Protobuf 与二进制快照双路径 | 违反不留新旧双路径红线；双端由 `BuildHash` 强绑定，无混房兼容需求 | 不保留双路径；若需跨语言解析则从同一单源生成 Schema |
| 在 Shared 内引入 ECS / DI / 日志实现 | 污染 S0 源闭包并破坏整块拷贝、零分配与双端独立宿主架构 | 仅当双端生命周期与确定性边界彻底重构时重议 |
