# LiteFramework

轻量自研游戏框架：确定性 Sim ＋ 服务器权威状态同步 ＋ 客户端框架（生命周期/作用域/内容事务/UI/热更）＋ 联机射击 Demo 与云侧服务端。

## 文档入口

| 目的 | 去 |
|---|---|
| 动代码前红线与流程 | [AGENTS.md](AGENTS.md) · [规范索引](Docs/规范/README.md) |
| 现状、代码地图、联测、部署与排障 | [说明索引](Docs/说明/README.md) |
| 目标设计、G2–G6 关口与待办 | [设计文档索引](Docs/设计文档/README.md) · [待办总览](Docs/待办总览.md) |
| 活跃进度、质量债与历史归档 | [施工进度](Docs/施工进度/README.md) · [审计台账](Docs/审计/README.md) · [归档](Docs/归档/README.md) |

## 目录结构

| 目录 | 说明 |
| --- | --- |
| `Assets/LiteFramework` | AOT 客户端基础框架（`Core` 纯 C# 与 `Hosting`/`Services`/`Adapters` 宿主） |
| `Packages/com.litegame.shared/Runtime` | 双端同源共编的 `LiteNet`（AOT）、`LiteSim`、`LiteProtocol` 与 `LiteCodec`（hot） |
| `Assets/LiteGame/Bootstrap` | AOT 启动层、候选校验与热更装载 |
| `Assets/LiteGame/HotFramework` | hot 公共运行机制（UI 导航/动效、反馈、弹窗、音频、VFX、本地化） |
| `Assets/LiteGame/App` | 产品入口、`GameApp` 组合根、主流程与跨域交接契约（`App/Contracts`） |
| `Assets/LiteGame/{Business,Battle}` | 业务域（账号/大厅/战绩/设置）与战斗域（会话/预测/世界/战斗/HUD/结算/靶场） |
| `Assets/LiteGame/{Dev,Editor}` | 开发运行内调试投影（F1/F2、弱网、作弊，不进发布包）与离线编辑器工具 |
| `Assets/ShareResource` | 跨功能共享收集目录（UI 控件/模板/动效预设、字体、音效） |
| `Assets/Tests` | Unity EditMode / PlayMode 用例 |
| `Server/{Core,Features,Apps,ReplayTool}` | .NET 服务端（`GameRoom`、`Meta`、`LocalDev`、`Features/Room`、`ReplayTool`） |
| `Tests` | dotnet xUnit 测试工程（`Tests.slnx`） |
| `scripts` | 门禁、生成、构建、本地联测与云端部署脚本（Python） |
| `Docs` | 文档中心：`规范/`、`说明/`、`设计文档/`、`施工进度/`、`审计/`、`归档/` |

## 运行测试

```powershell
# 依赖与边界门禁（秒级，无需 Unity）
python scripts/gate/l0-dep-scan.py
python scripts/gate/hot-boundary-check.py

# 纯逻辑（秒级，无需 Unity）
python scripts/gate/test.py --suite L1 --profile PullRequest

# 网络与无头集成
python scripts/gate/test.py --suite L3 --profile PullRequest

# Unity 编译 + EditMode 门禁（需运行中的编辑器/CI 机器）
python scripts/gate/l2-unity-gate.py
```
