# 方案评审：B2 · RoomServer 全量三层化 + Apps Console 收口

评审方式: 独立子代理
评审时间: 2026-11-18T13:5x ～ 16:3x（三轮）
子代理标识: ①`687ab2d6-9e49-4e94-8c43-0cd806b7b615`（窄范围核对，PASS）②`da5f8a27-72f3-42f7-ad34-94995f096bbb`（深度评审，**FAIL：1 blocker**）③`8cdfd390-b9dd-43e7-9943-6ef87b03c9d9`（复评，**FAIL：1 blocker**）。另 `87214e62` 超时被中断、无产出。

## 评审输入

- 被评审产物：`.workflow/active/b2-three-layer/plan.md`（v1 → v2 → v3）。
- 基线：`git rev-parse HEAD` = `ca4f710ba899e88b6741d80e50eb72a0ccb402ac`。
- 只读约束：三个子代理均声明未修改任何文件。
- 评审方读过：`plan.md`、`Features/Logging/HostLog.cs`、`deploy/remote_runner.py`、`scripts/gate/server-arch.py`、`scripts/gate/namespace-path.py`、`arch/namespace-path-baseline.json`、`Server/RoomServer/Program.cs`、`Application/{Ops,JoinAdmissionGate,GmAction}.cs`。

## 方案检查

### 轮次一：窄范围核对（PASS，但覆盖不足）

`687ab2d6` 只核了主代理自查的 5 条（Console=41、非日志 6 处、HostLog 格式、remote_runner 正则、守卫不扫 Tests），全部属实即 PASS。

**教训**：窄范围评审的 PASS ≠ 方案无问题。它没有独立推导「键会怎样变」，漏掉了下一轮挖出的 blocker。

### 轮次二：深度评审（FAIL，1 blocker + 4 其他）→ v2

| # | 严重度 | 问题 | 核实 | 处置 |
| --- | --- | --- | --- | --- |
| A | **blocker** | `Program.cs` 搬到 `Apps/GameRoom/` 后，`no-namespace` 基线键（`kind,file`）失效 → `namespace-path.py` 必红、`--update-baseline` REFUSE；top-level statements 不能声明 namespace | **属实**（实测基线确有该条目） | v2 新增「基线处理」小节（5 步）+ 执行第 0 步实测（**只有 2 条** RoomServer 条目）+ AC B2-9 |
| B | 高 | G2 白名单按**成员名**豁免 → `Console.Error.WriteLine` 的成员名是 `Error`，会放过真日志 | **属实** | v2 改为 `CONSOLE_INFRA_PATTERNS` 按**整条调用形态**正则 |
| C | 中 | `HostLog.Raw` 的理由（「云侧按前缀抓取」）是**事实错误** | **属实**（全仓无生产代码依赖该前缀，唯一出现处是测试夹具） | v2 改理由 + 明写「初稿是事实错误」 |
| D | 中 | `JoinAdmissionGate` 判 `Hosting` 会**新增** `Hosting`→`Access` 跨域引用 | **属实** | v2 改判 `Features/Access`；`Hosting` 本批不新增 |
| E | 低-中 | `Ops` 耦合漏记：实际 `Metrics`→{`Hosting`,`Access`} 两条 | **属实**（签名含 `SessionManager`/`RateLimiter`） | v2 补全为两条 |

### 轮次三：复评（FAIL，1 blocker + 3 残留）→ v3

| # | 严重度 | 问题 | 核实 | 处置 |
| --- | --- | --- | --- | --- |
| F | **blocker** | **B2-4 验收判据没同步**：正文实现段已改成按形态正则，但 AC 仍写「按白名单（…`In`/`Out`/`Error`）过滤，剩余计数 0」——**施工照此会把 `Console.Error.WriteLine` 判为通过，洞从实现段挪到验收段原样复活** | **属实** | v3 重写 B2-4：逐条按 `CONSOLE_INFRA_PATTERNS` 形态豁免、「不匹配任一形态的残余计数必须为 0」、显式点名 `Console.Error/Out/In` 必须判红 + 要求回归用例 |
| G | 中 | 「199 条基线」口径错：基线文件实为 **871** 条，199 是**当前违规数** | **属实** | v3 基线行 + B2-2 算式全部改为「基线 871 / 当前违规 199」，算式改为「871 − 1 + 1 = 871 净不变」 |
| H | 低 | 悬空开关名 `APPS_CONSOLE_FORBIDDEN`（实现段无此开关） | **属实** | v3 删除，改为「恒定生效，无开关」 |
| I | 低 | 3 处残留旧前提仍在充当初衷（取舍表、注释、通用性段仍写「按前缀抓取会失效」） | **属实** | v3 全部改口径，并注明「云侧抓取不依赖该前缀，见 H2」 |

### 评审确认无问题的点

- 白名单**成员全集**（真实树）：6 个非日志成员 + `WriteLine` 41 处，无白名单外成员。
- `TRANSITION_DIRS = {}` 行为安全；「先删目录 → 再清表 → 再跑守卫」顺序必要且正确。
- `GmAction` 归 `Apps/GameRoom` 合理（消费者均为 Apps）。
- `Console.WriteLine` 计数 41 = Program 22 + ServerHost 9 + GmHttpListener 10，准确。

## 验收标准可判定性

v3 后：PASS（9 条全部可机械判定）

| AC | 可判定 | 依据 |
| --- | --- | --- |
| B2-1 | 可 | 目录存在性 + 守卫 L1 |
| B2-2 | 可（**算式已改**） | `--merge-baseline` + 定向删旧键后 exit 0；基线 871 净不变；当前违规 199 |
| B2-3 | 可 | `TRANSITION_DIRS` 空 + 域表一致 |
| B2-4 | 可（**判据已改按形态**） | 按 6 条正则形态豁免，「不匹配任一形态的残余 = 0」；`Console.Error/Out/In` 必须红 |
| B2-5 | 可 | `--duration 1500` 冒烟 4 条原文断言 |
| B2-6 | 可 | 两工程 build |
| B2-7 | 可 | L1 + 结构用例 9 例 |
| B2-8 | 可 | Doc + 4 处文档 |
| B2-9 | 可 | 旧键清单逐条「已删除/键未变」 |

## 发现的问题与处理

三轮共 9 个问题（2 blocker + 2 高 + 3 中 + 2 低），全部落地进 `plan.md`：
- 「基线处理（blocker 修复：路径变则键变）」+ 第 0 步实测
- `CONSOLE_INFRA_PATTERNS` 按形态（实现段 + **验收段都对**）
- `HostLog.Raw` 理由更正（含「事实错误」声明 + 3 处残留旧前提清干净）
- `JoinAdmissionGate` → `Features/Access`
- `Ops` 耦合两条
- 基线/违规口径分离（871 vs 199）
- AC B2-2 算式改写、B2-4 判据改写、新增 B2-9

## 评审结论

结论: PASS
阻塞问题: 0
验收标准: PASS

**说明**：
1. 三轮评审共抓出 **2 个 blocker**，都是会导致施工失败或验收失效的实质问题：①基线键失效（施工到第 41 件时会撞红且原因隐蔽）；②B2-4 验收判据未同步（实现修了、验收没修，洞照样存在）。
2. **第二个 blocker 尤其值得记录**：它证明「修了实现但忘了修验收判据」是真实的高频失误模式——评审方明确指出「同一个 G2 洞，只是从实现段挪到了验收段」。这也是为什么方案与 AC 必须**逐条对齐**，不能只改一处。
3. 主代理初稿有两处实质错误（漏基线键、`Raw` 理由事实错误），均已在方案内明写更正、不掩饰。
4. 教训：**窄范围评审 PASS ≠ 方案无问题**（第一轮只核主代理自列 5 条就 PASS，漏掉 blocker）。
