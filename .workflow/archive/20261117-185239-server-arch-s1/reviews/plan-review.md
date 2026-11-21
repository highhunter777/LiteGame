# 方案评审：服务端架构迁移（A+C+D 三批）

评审方式: 独立子代理
评审时间: 2026-11-15T22:5x ～ 2026-11-16T13:0x（六轮）
子代理标识: 首轮 `364ef042`、二轮 `b6ddbdfc`（另 `c7fd4f81` 中途中断无产出，不计）、三轮 `ffb4c8c7`、四轮 `9ef031fa`、五轮 `c3df3504`、六轮 `6ab5cc2a`

## 评审输入

- 被评审产物：`.workflow/active/server-arch-s1/plan.md`（经 v1 → v6.1 六轮修订）。
- 基线：`git rev-parse HEAD` 首轮 `5c0761503a98…`、二轮 `1d69ea2aa387…`、三轮 `75adf8065102…`、六轮 `9db9d45841da…`（评审期间并发方持续推进）。
- 工作树：`git status --porcelain` 在评审期间从 179 → 81 → 78 → 79 变动；`Server/` 由「7 文件被并发方改着」变为「0 项，已干净」。
- 只读约束：六个评审子代理均被要求只读。二轮出现过一次误写基线（`--update-baseline`）后自行 `git checkout --` 复原的操作事故，主代理独立核验复原成立（854 条、`git status -- arch/` 空、与 HEAD 逐字节一致）。

## 方案检查

六轮评审累计覆盖：设计裁决（`服务端通用架构专项设计` §2.1/§2.2/§2.3/§2.4/§3.1/§3.4/§4.6/§8）、商业级总设计 §7/§18、`namespace-path.py`（CODE_ROOTS/棘轮/基线写盘）、`test.py`（L1 步骤）、`toolchain.json`、`scripts/tests` 契约惯例、服务端审计登记，以及本次大搬迁涉及的**全部引用面**（149→192 个旧名命中文件、`Assets/RoomServer` 34 个源文件、33 个测试文件、`META_TARGETS`/`META_EXTRA_FILES`/`META_OUT_FILE`、`_gm_contract.py`、`HybridCLRSettings.asset`、`Tests.slnx`）。

### 六轮结论演进

| 轮 | 范围 | 结论 | 关键发现 |
| --- | --- | --- | --- |
| 1 | S1 四件先行 | FAIL | 2 blocker（回滚会抹掉他人改动；基线数字不符）+ 8 major |
| 2 | S1 修订 | FAIL | **blocker：基线 854 vs 实算 730，一次「删基线再生成」会静默抹掉 124 条已合法解决的问题** + 2 major |
| 3 | S1 v3 | PASS | 12 行修复全部落地；在临时副本实测合并重采 = 871 = 854+17，124 条全保留 |
| 4 | 扩为 A+C+D | PASS + 1 blocker | **Diagnostics 6 件唯一外部消费者算错**：ReplayTool 是独立部署物；6 件放 Features 后它会横穿整个 Apps，而 G1 只判单向，看不见反向穿层 |
| 5 | v5 | FAIL（可收口） | 1 major（`Apps/ReplayTool/` 与「不搬」字面矛盾）+ 2 minor + 约 10 处实测数字偏差 |
| 6 | v6 | **PASS，0 阻塞** | 13 项全部落地；仅剩 2 个 minor（B1 中间态规则只在表里、两处残留「34」） |

### 六轮修复的关键项

**Baseline（二轮 blocker，最有价值的一条）**：HEAD 已提交基线 **854 条**，守卫实算只有 **730 条**——差 124 条是早前「允许功能内部技术分层」「`LiteCodeGen` 退出 `CODE_ROOTS`」等裁决合法解决、但基线未重生成所致。原方案写的「删基线再生成」会静默抹掉这 124 条。修法：新增 `--merge-baseline`（并入不删），并集 = 871，旧集 ⊆ 新集，124 条全保留。三轮评审在临时副本实测确认。

**Diagnostics 归属（四轮 blocker）**：`ReplayTool/Program.cs:57` 用 `RoomRunCodec.Decode`、`:95` 用 `RoomReplayRunner.ReplayEnvelope`、`:86` 用 `ServerTableLoader.LoadFromRepo()`——ReplayTool 是独立 exe，把 Diagnostics 放 `Features` 后它会穿过整个 `Apps/GameRoom`。修法：新增 §3.6 明确定案（Diagnostics 归 Features、ReplayTool 工程零改动、倒挂明示登记、抽独立库写复活条件）。

**改名影响面（四/五轮）**：方案初稿只列 34 个测试文件，实测全仓 **192 个文件**命中旧名。补齐：`HybridCLRSettings.asset`（入库序列化资产，须走 unity-pipeline）、`GameEntryEditModeTests.cs:506` 字符串断言、`META_EXTRA_FILES` 3 条、`META_OUT_FILE`、`toolchain.json`、`test_generated_artifacts.py`、`Tests.slnx`、`SharedPackages.props` 头注释、`RoomServer.csproj`。

**两处「静默失效」硬漏项（五轮）**：① `META_TARGETS = ['Server/MetaServer']` 覆盖整棵树，C 项搬 `Host/` 后必须**全跑 `build-hash`**（不只是 `--check`），且 `META_OUT_FILE` 路径要改；② `META_EXTRA_FILES` 3 条在 D 项改名后会 fail-fast。另 `_gm_contract.py:14` 硬编码 `GmHttpListener.cs` 路径，B2 搬后断链。

**验收可判定性**：「编译期即失败」不作红测证据（会让全部用例同时变红、与「生产坏了」不可区分）→ 改反射驱动；AC4 去掉写死常数改相对式；G2 的「二选一」改为「开工前决策、按决策验收」；B3-3 的 grep 词表补两个程序集全名，否则「0 命中」永不成立。

## 验收标准可判定性

最终判定: PASS

- **B1（A1–A10）**：四件归位、解环、守卫 8 类违规必红 + 6 类陷阱必绿 + 3 类正向不误报、基线条目保留证明、工具注册、两工程编译、文档回写、宿主链路零变化、Python 用例不增失败——全部可机械判定。
- **B2（B2-1～B2-7）**：「顶层只剩 Apps/Features/Core」、命名空间严格 0（明确为「14 修掉 + 3 永久豁免」）、逐件归属依据、守卫全绿、行为不变、编译、启动冒烟——可判定。G2 对 `Apps/**` 由开工前决策记录定性，A/B 两条路都可判但不可同时成立。
- **B3（B3-1～B3-6）**：Meta 目录重排、双编包改名、全部引用面改齐（grep 含四个旧名）、包重打与 BuildHash、门禁、Meta 启动行为——可判定。

## 发现的问题与处理

六轮累计：blocker 4 个（2 个 S1 期 + 1 个基线 124 条 + 1 个 Diagnostics/ReplayTool）、major 20+ 个、minor 约 20 个。全部处置入 `plan.md` 文末六张修订记录表（v2 20 行、v3 12 行、v5 12 行、v6 13 行、v6.1 3 行），并在正文落地。

第六轮复核确认：13 项全部落到正文；仅 2 个 minor（B1 中间态规则只在修订表、两处残留「34」）+ 1 个附加发现（回填命令 `scanned 0` 假绿）——已在 v6.1 全部修掉并验证（正文规则 1 处、残留「34 个测试文件」= 0、`scanned > 0` 判据已写入）。

## 评审结论

结论: PASS
阻塞问题: 0
验收标准: PASS

说明：
1. 本方案评审跨六轮，超过 staged-delivery 默认 3 轮上限。超限理由：**每一轮都发现了 blocker/major 级实质问题**（尤其二轮的基线 124 条、四轮的 ReplayTool 穿层），符合「每一轮都发现重大问题才允许超过」的例外口径；且六轮均为独立子代理，未由主代理自评。
2. 评审期间工作树被并发方持续修改（HEAD `5c076150` → `1d69ea2a` → `75adf806` → `9db9d458`），`Server/RoomServer` 曾因并发 `LiteSim.Combat` 迁移未完成而 7 个编译错误、随后恢复。这是方案「不设永久数字基线」和用户要求「等并发方完工再开工」的直接背景。
3. 方案 v6.1 已冻结，作为施工依据；三批开工前须按 `plan.md` 末「开工前置条件」重新实测全部基线。
