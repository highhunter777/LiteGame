# UI 编辑器工具链专项设计

> 现行专项设计 · v1.6 · 2026-11-20。裁定页面 Prefab 到产品目录的接缝与检查范围。运行时见 [UI 系统总设计](UI系统总设计.md)。制作步骤与验收见 [UI 制作与交接](../../../规范/04-UI制作与交接.md)。

## 页面接口

<a id="ch-contract"></a>

- 手写 `PageIds` 提供整数 ID，`UIPageDirectory` 登记已保存 Prefab 的项目路径、层和全屏标志。`PageDefinition.Name` 从 Prefab 文件名取得。同一 Prefab 可用不同 ID 登记到不同层，例如系统错误面与确认面。
- Prefab 保存根结构、页面逻辑组件和原生序列化控件引用。逻辑组件的 `ValidateBindings` 声明必需字段。功能服务由产品组合根注入页面上下文。目录与 Prefab 构成页面交付接口。

## 绑定生成

- 编辑态选择 Project 中一个已保存的普通页面 Prefab，运行 `LiteGame → UI → 生成 UI 绑定`。命令只补写空的原生序列化字段。常用 Button、Text、Dropdown、Slider、Toggle、Image 按 `<Role>_<Semantic>` 匹配，例如 `_closeButton` 对应 `Btn_Close`。跳过嵌套 Prefab 子树。匹配歧义时不保存，未匹配项可手工绑定。

## 页面检查

<a id="ch-validation"></a>

- Unity Editor 的 `LiteGame → UI → 检查 UI 页面` 与工具链 `ui.validate` 共用 `UIPageCheck`，只读手写目录和 Project 资产。检查空条目、非法或重复 ID、缺路径、同 Prefab 同层重复登记、缺失 Prefab、根 Canvas 和 CanvasGroup、丢失脚本，以及逻辑组件数量与必需引用。
- 用原生 Game View 逐档检查布局、安全区、语言和长文本。工程另核对资源收集与布局规范。Play 或真机验证实际射线命中、输入和业务结果。

## 已否决路线

| 路线 | 理由 | 重新考虑的条件 |
| --- | --- | --- |
| 专用起页、控件装配、清单校验和预览工厂 | 原生 Prefab 编辑与逐档 Game View 已覆盖制作，已保存资产可直接检查 | 出现原生工具无法完成的高频跨页流程，且可测得节省的维护和验收成本 |
| 页面表、清单、目录和控件/API 生成桥 | 手写目录及 Prefab 序列化引用表达产品页面接口。额外清单和生成代码会引入多份投影 | 出现多个独立生产消费者须共享可复现契约，并可集中在单一权威来源 |
