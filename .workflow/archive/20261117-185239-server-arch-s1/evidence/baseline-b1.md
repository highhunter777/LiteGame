# 开工基线（B1 前置实测）

> 运行 server-arch-s1 · 2026-11-17T17:0x · HEAD `2d0da54bd5d27a5cc704c561960f234f8adc61b9`
> 用途：B1 验收的参照值。方案内所有数字仅作时点参考，以本文件为准。

## 硬前提核对（方案 §10 第 1 行）

| 前提 | 实测 | 结论 |
| --- | --- | --- |
| `Server/` 无未提交改动 | `git status --porcelain -- Server/` = **0 项** | ✅ 满足 |
| `dotnet build Server/RoomServer` | **0 错误 / 15 警告** | ✅ 满足 |
| `dotnet build Server/MetaServer` | **0 错误 / 0 警告** | ✅ 满足 |
| 用户放行 | 2026-11-17「可以开工了，先把基本架构搭好」 | ✅ |

## 各门禁基线

| 项 | 实测值 |
| --- | --- |
| L1 `test.py --suite L1 --profile PullRequest` | **1910 通过 / 1 失败 / 0 跳过**（LiteFramework 679/680、LiteNet 606、LiteSim 426、LiteTesting 7、MetaServer 153） |
| `namespace-path.py` | OK：扫 **1078** 文件，**182** 条基线违规，**无增长** |
| `arch/namespace-path-baseline.json`（HEAD 版） | **854** 条（namespace 803 / no-namespace 15 / dir-name 36） |
| 基线差集 | **已解决 672 条**（namespace 627 / dir-name 36 / no-namespace 9），**新增 0 条** |
| `toolchain.py check` | OK，**3 warning** |
| `Server/RoomServer` 结构 | 46 个 `.cs`：根 27 / `Application` 12 / `Diagnostics` 6 / `Properties` 1 |

## 唯一基线偏差（用户已确认记录并继续）

**`LiteFramework.Core.Tests.DisciplineScannerTests.资产_Assets顶层目录均已登记` 失败**

- 原因：`Assets/Artifacts/` 目录（并发方 2026-11-17 13:17 新建，未被 git 跟踪）未登记在 `AssetsTopLevelDirs` 白名单。
- 归因：**与本批无关**（本批不动 `Assets/**`、不动 `DisciplineScanner`）。
- 处理口径：本批验收用「**除该条之外的 L1 用例全绿 + 本批新增用例全绿**」；终轮如实报告该条仍红及归因，不宣称 L1 全绿。

## 与方案内旧数字的差异（记录以便审计）

| 方案写（11-16 时点） | 本次实测（11-17） | 差异原因 |
| --- | --- | --- |
| L1 1889 | **1910 + 1 失败** | 并发方新增用例 + 新增 `Assets/Artifacts` 破坏 1 条 |
| namespace 基线违规 730 | **182** | 并发方做了大量命名空间清理（672 条已解决） |
| RoomServer 警告 16 | **15** | 并发方代码变动 |
| toolchain warning 6 | **3** | 并发方清理 3 条告警 |

> 这正是方案「不设永久数字基线、开工前当场重测」的实证：一天内所有数字都变了。
