# 玩法数值与Luban配置专项设计

> 现行专项 · v1.5 · 2026-11-19。定义玩法数值单源、生成和双端装载。发布与回退由[热更与内容发布](../客户端/内容/热更与内容发布专项设计.md)裁决。

## 数值归属

| 类别 | 权威 |
| --- | --- |
| 帧率、容量、回滚深度、协议旋钮 | `SimConfig` |
| 伤害、移动、冷却、状态时长、道具上限 | Luban 玩法表 |
| 动画、Prefab、VFX、SFX、UI 表单 | 内容配置与资源 |
| 库存、装备、货币与结算流水 | Profile 存储 |

- `tbmovementconfig.gravity` 和 `tbentityconfig.initial_hp` 分别是重力与出生生命的唯一表源。默认角色行 id 为 1。投影进入 `CombatValues`，逐对局冻结。
- `tbweapon` 持武器槽、射击方式、弹药、换弹、切换及散布。首发增加连发散布增长、上限和恢复参数，语义见[权威散布与准心](第三人称越肩射击方案专项设计.md#ch-burst-spread)。判定参数进入 `CombatConfigDigest`。
- `tbitemconfig` 持刷新、拾取、携带、使用及效果。表名、字段与类型以 `Luban/Data` 表源及生成读码为准。
- 动作时间轴、动作数值及状态定义为后续表候选。判定时间统一为整数帧。需导出 Timeline 时按逻辑帧率取整并校验误差小于 `1e-4`。

## 生成与装载

- `python scripts/codegen/toolbox.py luban` 由同一表源更新 C# 读码与 binary。临时目录生成成功后再发布文件，未变内容跳过，文本保留行尾，binary 使用原始字节。改表源后复算 BuildHash，闭包按实际源码变化决定构建身份。
- `TableLayout` 登记文件和判定域。共享 `SimConfigMapper` 校验并投影同一表源；服务端经 `ServerTableLoader` 交付宿主装配，客户端 `ConfigService` 先验证再原子发布。Sim 经实例参数读取 `CombatValues`、`MovementValues`、`WeaponTable`。
- 缺必需表或行、空道具表、无默认步枪、非法射击方式或武器槽、弹丸数小于 1、非有限重力或非正出生生命时拒绝候选。已有确认版本继续使用，首次启动无可用版本进入恢复。

## 双端一致与验收

- BuildHash 覆盖共享代码及生成读码。文件完整性使用原始字节摘要。`CombatConfigDigest` 绑定判定表字节与本局规则，客户端对 `StartGame.ConfigHash` 复算，不符拒局。
- 现有 schema 可双端发布表值，新房间采用新快照。进行中对局、重连与回放固定原身份。算法、协议语义及不兼容 schema 随代码升级。
- 验证同源生成、正负装载、默认行和边界、两端摘要一致、表值不符拒局，以及发布后新旧对局各自使用固定版本。
