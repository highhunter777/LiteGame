using LiteGame.App.Contracts.Navigation;
using System;
using System.Collections.Generic;
using System.IO;
using LiteGame.HotFramework.UI.Form;
using LiteGame.HotFramework.UI.Layer;

namespace LiteGame.App.Pages
{
    public sealed class UIPageDirectory : IPageCatalog
    {
        private const string SharedDialogPrefab = "Assets/ShareResource/UI/Screens/Tmp_Dialog.prefab";

        public static UIPageDirectory Instance { get; } = new UIPageDirectory();

        public IReadOnlyList<PageDefinition> All { get; } = Array.AsReadOnly(new[]
        {
            Page(PageIds.Page_Login, "Assets/LiteGame/Business/Account/Login/Content/Page_Login.prefab", 0, true),
            Page(PageIds.Page_Lobby, "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Lobby.prefab", 0, true),
            Page(PageIds.Page_Room, "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Room.prefab", 0, true),
            Page(PageIds.Page_Result, "Assets/LiteGame/Battle/Settlement/Content/Page_Result.prefab", 0, true),
            Page(PageIds.Page_Settings, "Assets/LiteGame/Business/Settings/Preferences/Content/Page_Settings.prefab", 1, true),
            Page(PageIds.Page_Records, "Assets/LiteGame/Business/Lobby/Records/Content/Page_Records.prefab", 1, true),
            Page(PageIds.Page_Offline, "Assets/LiteGame/Battle/ShootingRange/Content/Page_Offline.prefab", 1, true),
            Page(PageIds.Tmp_Dialog_201, SharedDialogPrefab, 3, false),
            Page(PageIds.Tmp_Loading, "Assets/ShareResource/UI/Screens/Tmp_Loading.prefab", 3, false),
            Page(PageIds.Tmp_Toast, "Assets/ShareResource/UI/Screens/Tmp_Toast.prefab", 3, false),
            Page(PageIds.Tmp_BaselineB, SharedDialogPrefab, 2, true),
            Page(PageIds.Tmp_Dialog_206, SharedDialogPrefab, 1, false),
        });

        private UIPageDirectory() { }

        public PageDefinition Get(int id)
        {
            foreach (PageDefinition page in All)
                if (page.Id == id) return page;
            throw new KeyNotFoundException($"页面未登记：{id}");
        }

        private static PageDefinition Page(int id, string prefab, int layer, bool fullScreen) => new PageDefinition
        {
            Id = id,
            Name = Path.GetFileNameWithoutExtension(prefab),
            Location = prefab,
            Layer = layer,
            FullScreen = fullScreen,
        };
    }
}
