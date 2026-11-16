using System;
using System.IO;

namespace LiteGame.Editor.Core
{
    /// <summary>产品与开发页面资产的真实根；扫描、起页和登记共用。</summary>
    public static class UIAssetPaths
    {
        public const string WidgetsDir = "Assets/ShareResource/UI/Widgets";
        public const string HudDir = "Assets/LiteGame/Battle/Content/Hud";
        public const string DraftScreensDir = "Assets/LiteGame/Dev/UI/Content";

        public static string[] GetPageRoots() => new[]
        {
            "Assets/LiteGame/Account/Content",
            "Assets/LiteGame/Lobby/Content",
            "Assets/LiteGame/Battle/Settlement/Content",
            "Assets/LiteGame/Settings/Content",
            "Assets/ShareResource/UI/Screens",
            DraftScreensDir,
        };

        public static string[] GetStyleScanRoots(bool includeHud = false)
        {
            string[] pages = GetPageRoots();
            string[] roots = new string[pages.Length + (includeHud ? 2 : 1)];
            roots[0] = WidgetsDir;
            Array.Copy(pages, 0, roots, 1, pages.Length);
            if (includeHud) roots[roots.Length - 1] = HudDir;
            return roots;
        }

        /// <summary>现有页面必须唯一；新草稿默认开发目录，可显式选择所属功能根。</summary>
        public static string PagePath(string pageName, string targetRoot = null)
        {
            string[] roots = GetPageRoots();
            if (!string.IsNullOrEmpty(targetRoot))
            {
                if (Array.IndexOf(roots, targetRoot) < 0) throw new ArgumentException("页面目录不在已登记功能根内", nameof(targetRoot));
                return targetRoot + "/" + pageName + ".prefab";
            }
            string found = null;
            foreach (string root in roots)
            {
                string path = root + "/" + pageName + ".prefab";
                if (!File.Exists(path)) continue;
                if (found != null) throw new InvalidOperationException("页面名不唯一：" + pageName);
                found = path;
            }
            return found ?? DraftScreensDir + "/" + pageName + ".prefab";
        }
    }
}
