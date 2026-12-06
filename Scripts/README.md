# Scripts/

按职责分类的工程 Python 脚本（可从任意 CWD 运行；CI 入口见 `.github/workflows/ci.yml`）。

## 常用入口

| 领域 | 命令 | 用途 |
|---|---|---|
| 代码生成 | `python Scripts/codegen/toolbox.py luban\|proto\|sync-code\|build-hash\|trig\|refresh-hash` | 双端表、协议、同步码与 BuildHash 生成 |
| 配置投影 | `python Scripts/codegen/gen-config.py [--check]` | 由 `Config/` 投影 `BuildProfiles/` 与 `deploy/` |
| L0 门禁 | `python Scripts/gate/l0-dep-scan.py` | 依赖、许可、密钥与服务端包版本扫描 |
| L1 门禁 | `python Scripts/gate/test.py --suite L1 --profile PullRequest` | 契约单测与纯 C# xUnit（Core / Sim / Net / Meta） |
| L2/L3 门禁 | `python Scripts/gate/test.py --suite L2\|L3` | Unity 门禁 / 真实网络与持久化集成 |
| AOT 边界 | `python Scripts/gate/hot-boundary-check.py` | 校验 AOT 不引用 hot 程序集 |
| 环境复原 | `python Scripts/gate/restore-check.py` | 新机环境与依赖自检 |
| HybridCLR | `python Scripts/build/hybridclr.py` | HybridCLR 安装与热更 DLL 生成 |
| 出包与冒烟 | `python Scripts/build/build-player.py` / `player-smoke.py` / `package-release.py` | 构建 Player、启动冒烟与分发打包 |
| 内容发布 | `python Scripts/content/publish-candidate.py` / `serve-cdn.py` | 候选包签名发布与本地 CDN |
| 本地联测 | `python Scripts/local/local-chain.py <init\|meta\|room\|up\|status\|keys>` | 本地双服一键起停与状态查看 |
| 云侧部署 | `python Scripts/deploy/deploy-room.py` / `deploy-meta.py` / `gm.py` / `wg-peer.py` | 云上房间服/Meta 发布、GM 与隧道 |
| 日志检索 | `python Scripts/diagnostics/query.py` | 结构化日志检索 |
| 脚本自测 | `python -B -m unittest discover -s Scripts/tests -v` | Python 脚本单元测试 |

## 约定

- `Scripts/` 下新脚本统一使用 Python 3.10+（UTF-8 无 BOM，LF 行尾），工程根由 `Scripts/_common.py` 的 `repo_root()` 推导。
- 内部复用库以 `_` 开头（如 `_common.py`、`_codegen.py`），不暴露独立 CLI 入口。
