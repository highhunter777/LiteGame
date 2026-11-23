using UnityEngine;
using System;
using System.Collections.Generic;

namespace LiteGame.HotFramework.UI.Pages
{
    /// <summary>
    /// HUD 驱动统一拍点：只描述“每渲染帧推进”，不含任何 HUD 数据；
    /// 各 HUD 族的驱动实现本接口，装配器按列表顺序派发。
    /// </summary>
    public interface IHudDriver
    {
        /// <summary>每渲染帧推进（同帧顺序由装配顺序决定）。</summary>
        void Tick(float deltaSeconds);
    }

    /// <summary>
    /// HUD 视图最小契约：只约定装配器需要的根件；各 HUD 族的强类型视图接口继承本接口。
    /// </summary>
    public interface IHudView
    {
        /// <summary>HUD 根件（Canvas 实例根；准心/布局坐标系基准）。</summary>
        Transform RootTransform { get; }
    }

    /// <summary>
    /// HUD 装配器基类：只收“视图根绑定 + 驱动列表 + 同帧派发”三件事；
    /// 各 HUD 族的组装/接线/具体 Dispose 顺序留在派生装配器，基类不认任何具体驱动。
    /// </summary>
    public abstract class HudAssemblerBase<TView> where TView : class, IHudView
    {
        private readonly List<IHudDriver> _drivers = new List<IHudDriver>(8);

        /// <summary>当前 HUD 视图（未 Attach = null；各 Attach 子步骤按此判空降级）。</summary>
        protected TView View { get; private set; }

        /// <summary>绑定视图（各 HUD 族的 Attach 首步调用）。</summary>
        protected void Bind(TView view) => View = view;

        /// <summary>解绑视图（HUD 根件销毁后调用；不自动 Dispose 驱动）。</summary>
        protected void Unbind() => View = null;

        /// <summary>登记一个驱动（顺序即 Tick 顺序）。</summary>
        protected void Add(IHudDriver driver)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            _drivers.Add(driver);
        }

        /// <summary>移除一个驱动（各 HUD 族 Dispose* 件时调用）。</summary>
        protected void Remove(IHudDriver driver) => _drivers.Remove(driver);

        /// <summary>每渲染帧按装配顺序派发（基类唯一驱动入口）。</summary>
        public void Tick(float deltaSeconds)
        {
            for (int i = 0; i < _drivers.Count; i++)
                _drivers[i].Tick(deltaSeconds);
        }
    }
}
