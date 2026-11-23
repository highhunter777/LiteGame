using System;
using LiteFramework;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Runtime
{
    /// <summary>按页面 ID 读取登记的定义。</summary>
    public interface IPageCatalog
    {
        PageDefinition Get(int id);
    }

    /// <summary>
    /// 界面数据契约：ShowAsync / OnInit / OnShow 的传参统一收口到此接口——
    /// 生命周期不裸传 object（编译期类型安全；调用方定义数据记录实现本接口即可）。
    /// </summary>
    public interface IUIData
    {
    }

    /// <summary>
    /// 界面逻辑契约：C# 页面逻辑（prefab 根组件）实现。
    /// </summary>
    public interface IUIFormLogic
    {
        void OnInit(UIForm form, IUIData data);  // 实例化后一次（首次加载；池化复用不重复调）
        void OnShow(IUIData data);               // 激活（Loading→Active）/恢复（Paused→Active）
        void OnUpdate(float deltaTime);          // 仅 Active 态（UIService.Tick 驱动）
        void OnPause();                          // 手动暂停
        void OnCover();                          // 被更高层级组全屏界面遮盖（批量语义）
        void OnReveal();                         // 遮盖解除
        void OnHide();                           // 关闭（进入 Closing→Recycled 前）

        /// <summary>
        /// 外壳要丢弃本逻辑实例时的收尾钩子（<see cref="UIForm.DropLogic"/>、逻辑替换、 打开失败回滚三处都走它）。
        /// </summary>
        void Release()
        {
            // 默认空实现：C# 界面逻辑通常不持有需归还的外部引用。
            // 持有外部引用的逻辑覆写它，在此归还（外壳不再解释具体逻辑类型）。
        }
    }

    /// <summary>
    /// UI prefab 租约（《UI框架总设计》§5.2 资源租约与缓存——Unity 对象引用不能代替包引用计数）： UI loader 返回**可释放句柄**。
    /// </summary>
    public interface IUIPrefabLease
    {
        /// <summary>prefab 资产（租约存续期内有效）。</summary>
        GameObject Prefab { get; }

        /// <summary>释放底层引用（引用计数递减；最后一个依赖实例销毁后调用）。</summary>
        void Release();
    }

    public sealed class PageDefinition
    {
        public int Id;
        public string Name;
        public string Location;
        public int Layer;
        public bool FullScreen;
    }
}
