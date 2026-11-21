# 测试计划：B1 守卫与地基

> 运行 server-arch-s1 · 阶段 6「子代理先写测试」· 2026-11-17

## 测试策略

三层并行，全部**先红后绿**：

| 层 | 载体 | 覆盖 | 为什么这一层 |
| --- | --- | --- | --- |
| Python 守卫契约 | `scripts/tests/test_server_arch.py` | `server-arch.py` 的 8 类违规 + 6 类误报陷阱 + 3 类正向不误报 | 守卫是文本扫描，唯一可靠的验证方式是**在临时树上注入违规**看它是否红。不能让守卫「写出来就信」——本仓库已有过扫描脚本静默失效的先例 |
| Python 基线契约 | `scripts/tests/test_namespace_baseline_merge.py` | `--merge-baseline` 的并集语义（并入不删） | HEAD 基线 854 条 / 实算 182 条，差 672 条是合法解决的；并入不删是本批最容易被写错、且错了会**静默丢历史条目**的地方 |
| C# 结构用例 | `Tests/LiteNet.Tests/ServerArchitectureTests.cs` | 四件归位 + 解环（反射驱动） | 「搬迁是否真到位」「环是否真解开」必须有用例钉住，否则下次有人搬回去没人知道 |

**关键约束（评审确定）**：C# 用例必须**反射驱动**——类型名只出现在字符串字面量里（`Type.GetType("RoomServer.Core.Clock.StopwatchClock, RoomServer")`），不写 `using` 新命名空间、不引用新类型。否则搬迁前整包编译失败，1900+ 既有用例同时变红，与「生产代码坏了」不可区分，不构成有效的红测证据。

**不新增 trait**：`ServerArchitectureTests` 不得打 `Category=Integration/EndToEnd/Performance`，否则不进 L1 默认过滤，AC4 的计数判据失效。

## 用例清单

### A. `scripts/tests/test_server_arch.py`（10 例）

| # | 用例 | 期望 |
| --- | --- | --- |
| 1 | 合法三层布局（`Core/Clock`、`Features/{Hosting,Logging,Metrics}`、`Apps` 缺省） | exit 0 |
| 2 | `Core/**` 出现 `RoomServer.Features.Hosting` 类型名 | exit 1，报 **G1** |
| 3 | `Features/**` 出现 `RoomServer.Apps.GameRoom` | exit 1，报 **G1** |
| 4 | `Core/**` 出现 `Console.WriteLine` | exit 1，报 **G2** |
| 5 | `Features/Realtime/x.cs` 出现 `Console.` | exit 1，报 **G2**（非 Logging/Metrics 域） |
| 6 | `Features/Utils/x.cs` | exit 1，报 **G3** |
| 7 | `Apps/` / `Features/` / `Core/` 之外的第四个顶层目录 | exit 1，报 **L1** |
| 8 | `Application/` 超过登记上限（13 个 `.cs`） | exit 1，报 **L1b** |
| 8b | `Application/` 减到 5 个 `.cs`（少于上限） | exit 0（只减不增，不误报） |
| 8c | `Features/Misc/x.cs`（未登记域） | exit 1，报 **L1c** |
| 9 | **6 类误报陷阱**全 exit 0：① `// Console.Write` 行注释；② `/* RoomServer.Features */` 块注释；③ 字符串 `"/*"` 与 `"//"`；④ verbatim `@"Console."`；⑤ interpolated `$"{x}"`；⑥ raw string 内含 `ServerHost` | exit 0 |
| 10 | `--help` exit 0；未知参数 exit 2；`Server/MetaServer` 现状不被 L1 报错；`Apps/` 不存在不报错 | 按项 |

> 合计 12 个断言组（编号 8/8b/8c 为同一规则的三个方向），实现为 10 个 test method。

### B. `scripts/tests/test_namespace_baseline_merge.py`（3 例）

| # | 用例 | 期望 |
| --- | --- | --- |
| 1 | 旧基线有 3 条、新扫描有 2 条（1 条重叠、1 条新）：`--merge-baseline` 后 = 4 条（旧全留 + 新增） | 并集成立 |
| 2 | 已解决条目（旧有、新无）**不得删除** | 仍在文件中 |
| 3 | 合并后 `旧集 ⊆ 新集` 且新增条目逐条可见；且 `--update-baseline` 的「只缩小」语义未变（对新集跑仍接受） | 两条都成立 |

### C. `Tests/LiteNet.Tests/ServerArchitectureTests.cs`（6 例，反射驱动）

| # | 用例 | 现状（红） | 搬迁后（绿） |
| --- | --- | --- | --- |
| 1 | `Type.GetType("RoomServer.Core.Clock.StopwatchClock, RoomServer")` 非 null | null | 非 null |
| 2 | `RoomServer.Features.{Logging.HostLog, Metrics.MetricsHttpListener, Hosting.ServerLoop}` 三个类型均非 null | 全 null | 非 null |
| 3 | `Type.GetType("RoomServer.Application.ServerLoop, RoomServer")` 为 **null** | 非 null | null |
| 4 | `ServerLoop` 的构造函数参数集合**不含** `ServerHost` | 含 | 不含 |
| 5 | `typeof(ServerHost).GetProperty("LoopStats").SetMethod.IsPublic == false` | true | false |
| 6 | 四个旧路径 `File.Exists` = false；四个新目录 `Directory.Exists` = true；`namespace-path.py` 源码含 `Server/RoomServer` | 旧路径存在 | 全部成立 |

## 预期失败证据

- **A/B 两组**：脚本/文件**不存在** → `unittest discover` 找不到用例 → 断言失败，属「预期原因失败」（红测成立）。
- **C 组**：文件不存在 → `dotnet test --filter ServerArchitecture` 选中 0 个用例 → 需**先创建空用例文件**让编译通过、断言跑红。**这是本组的关键技术要求**：施工时必须先写测试文件（含 6 个 `[Fact]`，反射断言），此时编译能过（无新类型引用）、6 条全红；等搬迁完成才转绿。
- 记录方式：`wf verify --red` 落 `evidence/red.json`，主代理核验失败原因是否为断言失败而非环境故障。

## 运行方式

```powershell
# 红测（先写测试后立即跑）
python -m unittest discover -s scripts/tests -p "test_server_arch.py" -t scripts/tests
python -m unittest discover -s scripts/tests -p "test_namespace_baseline_merge.py" -t scripts/tests
dotnet test Tests/LiteNet.Tests/LiteNet.Tests.csproj --filter FullyQualifiedName~ServerArchitecture --nologo

# 绿测（施工后）
python scripts/gate/server-arch.py
python scripts/gate/test.py --suite L1 --profile PullRequest
python scripts/gate/test.py --suite Doc
python scripts/toolchain.py check
dotnet build Server/RoomServer/RoomServer.csproj
dotnet build Server/MetaServer/MetaServer.csproj
```

## 开工前基线（2026-11-17T17:0x 实测，HEAD `2d0da54b`）

| 项 | 值 |
| --- | --- |
| RoomServer build | 0 错误 / 15 警告 |
| MetaServer build | 0 错误 / 0 警告 |
| L1 | **1910 通过 / 1 失败 / 0 跳过**（失败＝`资产_Assets顶层目录均已登记`，因并发方今日新建 `Assets/Artifacts/` 未登记；**与本批无关，用户已确认记录为基线偏差继续开工**） |
| `namespace-path` | OK：扫 1078 文件，182 条基线违规，无增长（HEAD 基线 854 条 → 已解决 672 条、新增 0 条） |
| `toolchain.py check` | OK，3 warning |
| `Server/` 未提交改动 | **0 项**（干净，满足开工硬前提） |

**该基线偏差的处理口径**：本批验收用「**除 `资产_Assets顶层目录均已登记` 之外的 L1 用例全绿 + 本批新增用例全绿**」，并在终轮如实报告该条仍红、归因于 `Assets/Artifacts/`（非本批范围）。
