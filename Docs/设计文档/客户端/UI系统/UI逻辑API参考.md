# UI 逻辑 API 参考

页面代码经原生序列化引用读写控件。生命周期、导航与显示状态见 [UI 系统总设计](UI系统总设计.md#ch-lifecycle)。

| 查询 | 实现 |
| --- | --- |
| 页面上下文、导航和监听清理 | [PageLogicBase](../../../../Assets/LiteGame/App/Pages/PageLogicBase.cs) |
| 必需引用的声明与检查 | [Page_LoginLogic](../../../../Assets/LiteGame/Account/Presentation/Page_LoginLogic.cs) · [UIPageCheck](../../../../Assets/LiteGame/Editor/UI/UIPageCheck.cs) |
| 普通列表 | [PageListSource](../../../../Assets/LiteGame/App/Pages/PageListSource.cs) · [PageListRow](../../../../Assets/LiteGame/App/Pages/PageListRow.cs) |
| 转场、计时与动效 | [UITransitionRunner](../../../../Packages/com.litegame.framework/Runtime/Services/UI/Transition/UITransitionRunner.cs) · [动效源码](../../../../Packages/com.litegame.framework/Runtime/Services/UI/Anim) |

- `RequireContext<TContext>()` 取功能装配提供的端口。使用手写 `PageIds` 和强类型 `IUIData` 导航。打开与关闭失败由调用方处理并给出可见结果。
- `Listen` 与 `OnButtonClick` 将监听纳入页面清理。`SetTextKey` 记住动态文案和格式参数，切换语言时重放。静态节点可由 `LTextKeyRef` 持有。
- 列表用稳定键标识条目。换数据时清理旧回调，条目内部的显示与点击通过原生引用更新。
