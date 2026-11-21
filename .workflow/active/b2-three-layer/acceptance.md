# 验收标准确认：B2 · RoomServer 全量三层化 + Apps Console 收口

> 运行 b2-three-layer · 来源 `plan.md` §验收标准 · 提审人：主代理

## 验收标准

| 编号 | 验收内容（用户可判定语言） | 判定方式 |
| --- | --- | --- |
| B2-1 | `Server/RoomServer/` 顶层只剩 `Apps/`、`Features/`、`Core/`（外加工程文件与 `Properties/`）；`Application/`、`Diagnostics/` 两个过渡目录**已删除** | 目录检查 + 守卫 L1（超纲即红） |
| B2-2 | 41 个源文件全部落在设计指定的域目录，命名空间与路径逐段相等 | `namespace-path.py` 对 RoomServer 的违规数 = B1 基线减去搬走的条目、**无新增**；编译通过 |
| B2-3 | 守卫自洽：`server-arch.py` 退出 0；过渡目录表已清空；`Features` 域表与实际目录一致 | 脚本运行 + 常量表检查 |
| B2-4 | **`Apps/**` 不再有日志类 `Console`**——`Console.WriteLine`/`Write` 计数为 0（6 处控制台基础设施调用如 `OutputEncoding`/`SetOut`/`CancelKeyPress` 允许保留）；41 处已全部改走 `HostLog` | `grep Console\.\w+` 后按 6 成员白名单过滤，残余必须 0 |
| B2-5 | **启动输出逐字不变**——运维抓取的行格式没有任何变化 | `--duration 1500` 冒烟：退出码 0，输出含 `[RoomServer] 配置：`、`[RoomServer] 启动（端口 `、`[RoomServer] buildHash=`、`[RoomServer] 跑满 ` |
| B2-6 | 两个服务端工程照常编译 | `dotnet build` 两工程 0 错误（警告不超 15 / 0） |
| B2-7 | 原有行为不变；结构用例扩充到 9 例全绿 | L1 除 2 条外部失败外全绿；`ServerArchitectureTests` 9/9 |
| B2-8 | 文档与登记按纪律回写 | Doc 套件通过；设计 §8 去掉 Apps 豁免；代码地图改真；施工进度第 9 章；`不统一路径.md` 的 Apps G2 债标结清 |

**范围声明（不做的事）**：八件抽象件实装、`ServerHost`(1951 行) 拆分、MetaServer 重排、双编包改名（均属 B3 或后续）、修那 2 条外部 L1 失败（并发方产物，非本批）。

**已记录的已知耦合（不在本批解）**：
- `Ops`(Features/Metrics) 的构造参数引用 `ServerLoop.LoopStats`(Features/Hosting) —— 同层跨域引用，守卫 G1 不拦。
- `JoinAdmissionGate`(Features/Hosting) 依赖 `RateLimiter`(Features/Access) —— 同层引用，不违反单向依赖。

**测试留存（用户已批准 2026-11-18）**：5 条用例留存（2 条 Python 守卫契约 + 3 条 C# 结构），理由见方案「测试留存说明」表；一次性探针跑完即删。

## 提审记录

- 2026-11-18T13:5x 主代理提审上表 8 条 AC + 范围声明 + 已知耦合 + 测试留存。

## 用户确认

- 确认结论：通过
- 确认人：用户（DSH 会话，2026-11-18「开始施工」）
- 确认时间：2026-11-18T16:3x+08:00

## 变更记录

| 时间 | 变更 | 原因 |
| --- | --- | --- |
| 2026-11-18 | 初版建立（B2-1～B2-8） | 方案评审 PASS 后提审 |
| 2026-11-18 | 补 B2-9（基线处理专项）；B2-2 算式改为「基线 871 / 当前违规 199」；B2-4 判据改为按调用形态正则 | 三轮独立评审：2 个 blocker 修复后同步 AC |
