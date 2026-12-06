using System;
using System.Collections.Generic;
using System.IO;
using LiteGame.App.Contracts;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.App.UI
{
    /// <summary>产品与系统 UI 页面单源登记表：统一维护 ID、Prefab 路径、层级、全屏遮挡与缓存策略。</summary>
    public sealed class UIPageDirectory : IPageCatalog
    {
        public static UIPageDirectory Instance { get; } = new UIPageDirectory();

        public IReadOnlyList<PageDefinition> All { get; } = Array.AsReadOnly(new[]
        {
            Page(PageIds.Page_Login, AssetKeys.UI.PageLogin, layer: 0, fullScreen: true, UICachePolicy.Destroy),
            Page(PageIds.Page_Lobby, AssetKeys.UI.PageLobby, layer: 0, fullScreen: true, UICachePolicy.Lru),
            Page(PageIds.Page_Room, AssetKeys.UI.PageRoom, layer: 0, fullScreen: true, UICachePolicy.Destroy),
            Page(PageIds.Page_Result, AssetKeys.UI.PageResult, layer: 0, fullScreen: true, UICachePolicy.Destroy),
            Page(PageIds.Page_Settings, AssetKeys.UI.PageSettings, layer: 1, fullScreen: true, UICachePolicy.Lru),
            Page(PageIds.Page_Records, AssetKeys.UI.PageRecords, layer: 1, fullScreen: true, UICachePolicy.Lru),
            Page(PageIds.Page_Loadout, AssetKeys.UI.PageLoadout, layer: 0, fullScreen: true, UICachePolicy.Lru),
            Page(PageIds.Page_Offline, AssetKeys.UI.PageOffline, layer: 1, fullScreen: true, UICachePolicy.Destroy),
            Page(PageIds.Tmp_Dialog_201, AssetKeys.UI.SharedDialog, layer: 3, fullScreen: false, UICachePolicy.Destroy),
            Page(PageIds.Tmp_Loading, AssetKeys.UI.SharedLoading, layer: 3, fullScreen: false, UICachePolicy.Destroy),
            Page(PageIds.Tmp_Toast, AssetKeys.UI.SharedToast, layer: 3, fullScreen: false, UICachePolicy.Destroy),
            Page(PageIds.Tmp_BaselineB, AssetKeys.UI.SharedDialog, layer: 2, fullScreen: true, UICachePolicy.Destroy),
            Page(PageIds.Tmp_Dialog_206, AssetKeys.UI.SharedDialog, layer: 1, fullScreen: false, UICachePolicy.Destroy),
        });

        private UIPageDirectory() { }

        public PageDefinition Get(int id)
        {
            foreach (PageDefinition page in All)
                if (page.Id == id) return page;
            throw new KeyNotFoundException($"页面未登记：{id}");
        }

        private static PageDefinition Page(int id, string prefab, int layer, bool fullScreen, UICachePolicy cache)
            => new PageDefinition
            {
                Id = id,
                Name = Path.GetFileNameWithoutExtension(prefab),
                Location = prefab,
                Layer = layer,
                FullScreen = fullScreen,
                CachePolicy = cache,
            };
    }
}
