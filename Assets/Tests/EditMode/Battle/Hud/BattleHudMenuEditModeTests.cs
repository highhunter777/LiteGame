using LiteGame.Battle.Hud.Presentation.Drivers;
using LiteGame.Battle.Hud.Presentation.Model;
using LiteGame;
using LiteTesting.Unity;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;


namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// 结构守卫（构建器产物钉住——防"顺手改坏/接线漂移"）： ① Hud_Battle——菜单角组"单独开射线"不变量（§0 事件隔离：根组不拦射线、全树唯一 GraphicRaycaster 在 Cot_Settings。）。
    /// </summary>
    public sealed class BattleHudMenuEditModeTests : UnityTestBase
    {
        private const string HudPath = "Assets/LiteGame/Battle/Content/Hud/Hud_Battle.prefab";
        private const string SettingsPath = "Assets/LiteGame/Business/Settings/Preferences/Content/Page_Settings.prefab";
        private const string RoomPath = "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Room.prefab";
        private const string LobbyPath = "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Lobby.prefab";

        [Test]
        public void HUD_菜单角组_单独开射线_其余零射线()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.IsNotNull(root, "Hud_Battle.prefab 在库");

            var rootGroup = root.GetComponent<CanvasGroup>();
            Assert.IsNotNull(rootGroup, "根组在位");
            Assert.IsFalse(rootGroup.blocksRaycasts, "根组不拦射线（§0 事件隔离——HUD 不进事件系统）");

            Transform menu = root.transform.Find("Cot_Settings");
            Assert.IsNotNull(menu, "菜单角组在位");

            var raycasters = root.GetComponentsInChildren<GraphicRaycaster>(true);
            Assert.AreEqual(1, raycasters.Length, "全树仅菜单角组持 GraphicRaycaster（单独开射线——不给根开）");
            Assert.AreSame(menu, raycasters[0].transform, "GraphicRaycaster 挂在 Cot_Settings");

            var group = menu.GetComponent<CanvasGroup>();
            Assert.IsNotNull(group, "菜单组 CanvasGroup 在位");
            Assert.IsTrue(group.ignoreParentGroups, "菜单组须忽略父组（根组 blocksRaycasts=false 下本子树仍可命中——单独开射线机制）");
            Assert.IsTrue(group.blocksRaycasts, "菜单组自身拦射线");
            Assert.IsTrue(group.interactable, "菜单组可交互");

            Transform button = menu.Find("Button_Settings");
            Assert.IsNotNull(button, "设置入口钮在位");
            var image = button.GetComponent<Image>();
            Assert.IsNotNull(image, "钮底图在位");
            Assert.IsTrue(image.raycastTarget, "菜单钮是 HUD 的射线命中面");
            Assert.IsNotNull(button.GetComponent<Button>(), "Button 组件在位");

            Transform icon = button.Find("Image_SettingsIcon");
            Assert.IsNotNull(icon, "钮图标在位（图标化入口——无文字标签）");
            var iconImage = icon.GetComponent<Image>();
            Assert.IsNotNull(iconImage, "图标为 Image");
            Assert.IsNotNull(iconImage.sprite, "图标有 sprite（不得为空图占位）");
            Assert.IsFalse(iconImage.raycastTarget, "图标不参与射线（命中面只归钮底图）");

            var buttonRect = (RectTransform)button;
            Assert.GreaterOrEqual(buttonRect.sizeDelta.x, 44f, "钮热区宽 ≥44");
            Assert.GreaterOrEqual(buttonRect.sizeDelta.y, 44f, "钮热区高 ≥44");

            int raycastTargets = 0;
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
                if (graphic.raycastTarget) raycastTargets++;
            Assert.AreEqual(1, raycastTargets, "全 HUD 恰 1 个 raycastTarget=true（菜单钮）——§0 双保险（历史违规面由构建器归零，本守卫钉住）");

            var view = root.GetComponent<BattleHudView>();
            Assert.IsNotNull(view, "引用件在位（序列化引用即契约）");
            Assert.AreSame(button.GetComponent<Button>(), view.SettingsButton, "BattleHudView._settingsButton 已接线（零 Find）");
        }

        [Test]
        public void 设置页_退场钮在位_缺省隐藏()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPath);
            Assert.IsNotNull(root, "Page_Settings.prefab 在库");

            Transform exit = FindDeep(root.transform, "Btn_ExitMatch");
            Assert.IsNotNull(exit, "退场钮在位");
            Assert.IsFalse(exit.gameObject.activeSelf, "缺省隐藏（显隐归页面逻辑门控——非对局入口不闪现）");
            Assert.IsNotNull(exit.GetComponent<Button>(), "Button 组件在位（克隆 Button_Close 形态）");

            var label = exit.GetComponentInChildren<TMP_Text>(true);
            Assert.IsNotNull(label, "退场钮标签在位");
            Assert.AreEqual("Txt_ExitMatch", label.gameObject.name, "标签名随克隆同文改名");
        }

        [Test]
        public void 房间页_开局钮在位()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath);
            Assert.IsNotNull(root, "Page_Room.prefab 在库");

            Transform start = FindDeep(root.transform, "Btn_StartMatch");
            Assert.IsNotNull(start, "房主开局钮在位（克隆 Button_Leave 形态）");
            Assert.IsNotNull(start.GetComponent<Button>(), "Button 组件在位");

            var label = start.GetComponentInChildren<TMP_Text>(true);
            Assert.IsNotNull(label, "开局钮标签在位");
            Assert.AreEqual("Txt_StartMatch", label.gameObject.name, "标签名随克隆同文改名");
        }

        [Test]
        public void 大厅页_创房钮在位_四入口不重叠()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyPath);
            Assert.IsNotNull(root, "Page_Lobby.prefab 在库");

            Transform create = FindDeep(root.transform, "Btn_CreateRoom");
            Assert.IsNotNull(create, "创房钮在位");
            Assert.IsTrue(create.gameObject.activeSelf, "创房钮缺省可见（大厅常驻入口——无房主式门控）");
            Assert.IsNotNull(create.GetComponent<Button>(), "Button 组件在位");

            var label = create.GetComponentInChildren<TMP_Text>(true);
            Assert.IsNotNull(label, "创房钮标签在位");
            Assert.AreEqual("Txt_CreateRoom", label.gameObject.name, "标签名随克隆同文改名");

            var entrances = new[] { "Btn_QuickEnter", "Btn_Rooms", "Btn_CreateRoom", "Btn_Records" };
            var rects = new Rect[entrances.Length];
            var corners = new Vector3[4];
            for (int i = 0; i < entrances.Length; i++)
            {
                string name = entrances[i];
                var current = (RectTransform)FindDeep(root.transform, name);
                Assert.IsNotNull(current, name + " 入口在位");
                Assert.IsTrue(current.gameObject.activeSelf, name + " 缺省可见");
                Assert.IsNotNull(current.GetComponent<Button>(), name + " 可操作");
                current.GetWorldCorners(corners);
                float minX = Mathf.Min(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
                float maxX = Mathf.Max(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
                float minY = Mathf.Min(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
                float maxY = Mathf.Max(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
                rects[i] = Rect.MinMaxRect(minX, minY, maxX, maxY);
                Assert.Greater(rects[i].width, 32f, name + " 宽度达标");
                Assert.Greater(rects[i].height, 32f, name + " 高度达标");
            }

            for (int i = 0; i < rects.Length; i++)
            {
                for (int j = i + 1; j < rects.Length; j++)
                {
                    Assert.IsFalse(rects[i].Overlaps(rects[j]),
                        $"大厅入口 {entrances[i]}({rects[i]}) 与 {entrances[j]}({rects[j]}) 不得重叠");
                }
            }
        }

        [Test]
        public void 大厅页_开房参数控件在位()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyPath);
            Assert.IsNotNull(root, "Page_Lobby.prefab 在库");

            Transform row = FindDeep(root.transform, "Cot_CreateParams");
            Assert.IsNotNull(row, "开房参数行在位（选图/选人数）");

            foreach (string name in new[] { "Txt_MapLabel", "Txt_PlayersLabel" })
                Assert.IsNotNull(FindDeep(row, name)?.GetComponent<TMP_Text>(), $"{name} 标签在位");

            foreach (string name in new[] { "Ddl_Map", "Ddl_Players" })
                Assert.IsNotNull(FindDeep(row, name)?.GetComponent<Dropdown>(), $"{name} 下拉在位");
        }

        [Test]
        public void HUD_排行榜_八格预置_引用件已接_零新射线()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.IsNotNull(root, "Hud_Battle.prefab 在库");

            Transform board = FindDeep(root.transform, "Cot_Rankboard");
            Assert.IsNotNull(board, "排行榜容器在位（FFA 比分＝击杀）");

            var view = root.GetComponent<BattleHudView>();
            Assert.IsNotNull(view, "BattleHudView 引用件在位");
            Assert.IsTrue(view.HasRankboard, "8 格根/名字/击杀/高亮引用齐备（缺件则装配期静默降级）");
            Assert.IsNotNull(view.RankboardRoot, "排行榜容器引用已接");
            Assert.IsNotNull(view.TeamScoreText, "Txt_Score（团队比分预留）引用已接");
            Assert.IsFalse(view.TeamScoreText.gameObject.activeSelf, "团队比分预留节点缺省隐藏（FFA 不显示假 0）");

            for (int i = 1; i <= BattleRankboardDriver.CellCount; i++)
            {
                Transform cell = FindDeep(board, "Cot_RankCell" + i);
                Assert.IsNotNull(cell, $"第 {i} 格在位（**预置**——运行时代码禁建视觉元素）");
                // 单元级显隐口径：**隐藏关格根，格内子件保持激活**（编辑器里可直接读/调，不必逐个点亮）
                Assert.IsFalse(cell.gameObject.activeSelf, $"第 {i} 格格根缺省非激活（驱动按人数开关；缺省不显示占位）");
                Assert.AreSame(cell.gameObject, view.RankCells[i - 1], $"第 {i} 格格根已接（BattleHudView._rankCells）");
                Transform name = FindDeep(cell, "Txt_Name");
                Transform kills = FindDeep(cell, "Txt_Kills");
                Assert.IsNotNull(name, $"第 {i} 格名字件");
                Assert.IsNotNull(kills, $"第 {i} 格击杀件");
                Assert.IsTrue(name.gameObject.activeSelf, $"第 {i} 格名字件保持激活（隐藏只关格根）");
                Assert.IsTrue(kills.gameObject.activeSelf, $"第 {i} 格击杀件保持激活（隐藏只关格根）");
                Transform plate = FindDeep(cell, "Image_Highlight");
                Assert.IsNotNull(plate, $"第 {i} 格高亮件");
                Assert.IsTrue(plate.gameObject.activeSelf, $"第 {i} 格高亮件保持激活（按位开关归驱动）");
                var graphic = plate.GetComponent<Graphic>();
                Assert.IsNotNull(graphic, $"第 {i} 格高亮件是 Graphic");
                Assert.IsFalse(graphic.raycastTarget, $"第 {i} 格高亮不拦射线（HUD 唯一射线件仍是菜单钮）");
            }
        }

        [Test]
        public void HUD_死亡复活面_预置_引用件已接_缺省非激活()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.IsNotNull(root, "Hud_Battle.prefab 在库");
            var view = root.GetComponent<BattleHudView>();
            Assert.IsNotNull(view, "BattleHudView 引用件在位");

            Assert.IsTrue(view.HasRespawnHud, "死亡/复活件齐备（中央面板 3 件）");
            Assert.IsFalse(view.RespawnRoot.gameObject.activeSelf, "中央面板缺省非激活（驱动按事实开关——避免加载闪一下）");
            Assert.IsNotNull(FindDeep(root.transform, "Txt_RespawnTitle"), "阵亡标题件在位");
            Assert.IsNotNull(FindDeep(root.transform, "Txt_RespawnCountdown"), "复活倒计物件在位");
            Assert.IsNotNull(view.ProtectionRoot, "保护角标引用已接");
            Assert.IsFalse(view.ProtectionRoot.gameObject.activeSelf, "保护角标缺省非激活");
            Assert.IsNotNull(FindDeep(root.transform, "Txt_Protection"), "保护角标文案件在位");
        }

        [Test]
        public void HUD_击杀提示面_预置行_引用件已接_缺省非激活()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.IsNotNull(root, "Hud_Battle.prefab 在库");
            var view = root.GetComponent<BattleHudView>();
            Assert.IsNotNull(view, "BattleHudView 引用件在位");

            Assert.IsTrue(view.HasKillFeed, "击杀提示行四组引用齐备（缺件则装配期静默降级）");
            Assert.IsNotNull(view.KillFeedRoot, "击杀提示容器引用已接");
            Assert.IsNotNull(view.WeaponIcons, "武器图标数组已接");
            Assert.AreEqual(BattleKillFeedDriver.SlotCount, view.WeaponIcons.Length, "图标数 = 装备槽数（下标域）");
            for (int i = 0; i < BattleKillFeedDriver.SlotCount; i++)
                Assert.IsNotNull(view.WeaponIcons[i], $"槽 {i} 武器图标在册（收集目录复制件）");

            for (int i = 1; i <= BattleKillFeedDriver.RowCount; i++)
            {
                Transform row = FindDeep(root.transform, "Cot_KillFeedRow" + i);
                Assert.IsNotNull(row, $"第 {i} 行预置（**运行时代码禁建视觉元素**）");
                Assert.IsFalse(row.gameObject.activeSelf, $"第 {i} 行缺省非激活（驱动按待展示队列开关）");
                Assert.IsFalse(row.gameObject.activeInHierarchy, $"第 {i} 行不参与渲染");

                Transform killer = FindDeep(row, "Txt_KillFeedKiller");
                Assert.IsNotNull(killer, $"第 {i} 行击杀者件");
                Transform victim = FindDeep(row, "Txt_KillFeedVictim");
                Assert.IsNotNull(victim, $"第 {i} 行死者件");
                Transform weapon = FindDeep(row, "Image_KillFeedWeapon");
                Assert.IsNotNull(weapon, $"第 {i} 行武器图标件");

                foreach (Transform t in new[] { killer, victim, weapon })
                {
                    var graphic = t.GetComponent<Graphic>();
                    Assert.IsNotNull(graphic, $"{t.name} 是 Graphic");
                    Assert.IsFalse(graphic.raycastTarget, $"{t.name} 不拦射线（HUD 唯一射线件仍是菜单钮）");
                    Assert.IsTrue(t.gameObject.activeSelf, $"{t.name} 保持激活（行的隐藏只关行根，子件可直接读/调）");
                }
            }
        }

        [Test]
        public void HUD_网络质量件_在位_引用已接_缺省非激活()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.IsNotNull(root, "Hud_Battle.prefab 在库");
            var view = root.GetComponent<BattleHudView>();
            Assert.IsNotNull(view, "BattleHudView 引用件在位");

            Assert.IsNotNull(FindDeep(root.transform, "Cot_NetStats"), "网络质量容器在位");
            Assert.IsNotNull(FindDeep(root.transform, "Txt_NetStats"), "网络质量文案件在位");
            Assert.IsNotNull(view.NetStatsRoot, "容器引用已接");
            Assert.IsNotNull(view.NetStatsText, "文本引用已接");
            Assert.IsFalse(view.NetStatsRoot.gameObject.activeSelf, "缺省非激活（驱动按探针样本开关）");

            var graphic = view.NetStatsText.GetComponent<Graphic>();
            Assert.IsNotNull(graphic, "文本是 Graphic");
            Assert.IsFalse(graphic.raycastTarget, "网络质量文本不拦射线（HUD 唯一射线件仍是菜单钮）");
        }

        [Test]
        public void HUD_弹药读出_当前弹匣与备弹_引用件已接_缺省在显()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.IsNotNull(root, "Hud_Battle.prefab 在库");
            var view = root.GetComponent<BattleHudView>();
            Assert.IsNotNull(view, "BattleHudView 引用件在位");

            Transform box = FindDeep(root.transform, "Cot_Ammo");
            Assert.IsNotNull(box, "弹药读出容器在位");
            Transform ammo = FindDeep(box, "Txt_Ammo");
            Transform slash = FindDeep(box, "Txt_Slash");
            Transform reserve = FindDeep(box, "Txt_ReserveAmmo");
            Assert.IsNotNull(ammo, "当前弹匣件在位");
            Assert.IsNotNull(slash, "「/」分隔符件在位");
            Assert.IsNotNull(reserve, "剩余备弹件在位");

            Assert.AreSame(ammo.GetComponent<TextMeshProUGUI>(), view.AmmoText, "BattleHudView._ammoText 已接线（零 Find）");
            Assert.AreSame(reserve.GetComponent<TextMeshProUGUI>(), view.ReserveAmmoText,
                "BattleHudView._reserveAmmoText 已接线（备弹＝本人私有面 ReserveAmmo）");
            Assert.AreSame(slash.gameObject, view.SlashSeparator,
                "BattleHudView._slashSeparator 已接线（与备弹件同显隐——收起时读出只剩占位）");
            Assert.IsTrue(reserve.gameObject.activeSelf, "备弹件缺省激活（装备即显；未装备由驱动随占位收起）");
            Assert.IsTrue(slash.gameObject.activeSelf, "分隔符缺省激活（同上）");

            foreach (Transform t in new[] { ammo, slash, reserve })
            {
                var graphic = t.GetComponent<Graphic>();
                Assert.IsNotNull(graphic, $"{t.name} 是 Graphic");
                Assert.IsFalse(graphic.raycastTarget, $"{t.name} 不拦射线（HUD 唯一射线件仍是菜单钮）");
            }
        }

        [Test]
        public void HUD_局时倒计时段_在位_引用已接_缺省非激活()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.IsNotNull(root, "Hud_Battle.prefab 在库");
            var view = root.GetComponent<BattleHudView>();
            Assert.IsNotNull(view, "BattleHudView 引用件在位");

            Transform timer = FindDeep(root.transform, "Cot_MatchTimer");
            Assert.IsNotNull(timer, "倒计时容器在位");
            Transform txt = FindDeep(timer, "Txt_MatchTimer");
            Assert.IsNotNull(txt, "倒计时文案件在位");

            Assert.AreSame(timer, view.MatchTimerRoot, "容器引用已接");
            Assert.AreSame(txt.GetComponent<TextMeshProUGUI>(), view.MatchTimerText, "文本引用已接");
            Assert.IsFalse(view.MatchTimerRoot.gameObject.activeSelf, "缺省非激活（驱动按对局阶段开关）");

            var graphic = txt.GetComponent<Graphic>();
            Assert.IsNotNull(graphic, "倒计时文本是 Graphic");
            Assert.IsFalse(graphic.raycastTarget, "倒计时不拦射线（HUD 唯一射线件仍是菜单钮）");
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var hit = FindDeep(child, name);
                if (hit != null) return hit;
            }
            return null;
        }
    }
}
