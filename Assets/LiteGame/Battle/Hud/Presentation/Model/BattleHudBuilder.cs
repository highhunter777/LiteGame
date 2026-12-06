using LiteGame.App.Contracts;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Presentation;
using LiteFramework.Services.Content.Loading;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Hud.Presentation.Crosshair;
using LiteGame.Battle.Hud.Presentation.Drivers;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using LiteFramework.Adapters.Unity;
using LiteGame.HotFramework.UI.Presentation;
using LiteSim.Weapon;
using UnityEngine;

namespace LiteGame.Battle.Hud.Presentation.Model
{
    /// <summary>
    /// 对局 **HUD 族装配器**：将准心 / 光学开镜 / 血条弹药 / 局内排行榜 / 击杀提示 / 网络质量 / 局时 /
    /// 武器选择 / 死亡复活全部作为 <see cref="IPresentationComponent"/> 挂载进 <see cref="PresentationHost"/>，
    /// 并为 HUD 根挂接 <see cref="UIPresentationHost"/> 托管动效与按钮表现组件。
    /// </summary>
    internal sealed class BattleHudBuilder
    {
        private readonly CrosshairFeelProfile _crosshairFeel;   // 准心手感投影（tbcrosshair——可空 = 测试装配回落 Default）
        private readonly BattleStrategyProfile _strategy;      // 策略表投影（排行榜全序）

        private IBattleHudView _view;
        private BattleCrosshairDriver _crosshair;
        private BattleScopeOverlayDriver _scopeOverlay;
        private BattleHudModel _model;
        private GameObject _hudInstance;
        private UIPresentationHost _uiHost;
        private UnityEngine.Events.UnityAction _menuClick;

        public BattleHudBuilder(CrosshairFeelProfile crosshairFeel,
            BattleStrategyProfile? strategy = null)
        {
            _crosshairFeel = crosshairFeel;
            _strategy = strategy ?? BattleStrategyProfile.Default;   // 缺省 = 历史全序（缺表回落）
        }

        public BattleCrosshairDriver Crosshair => _crosshair;
        public BattleScopeOverlayDriver ScopeOverlay => _scopeOverlay;

        /// <summary>HUD 根件（ScreenSpace Canvas 实例）。**仅测试/诊断用**：冒烟用例判"根件在场且在层"。</summary>
        internal GameObject Root => _hudInstance;

        /// <summary>建 HUD 族表现组件并挂载至 <paramref name="host"/>（须在视图建立之后；HUD 件自身缺失时逐项静默降级）。</summary>
        public void Attach(PresentationHost host, BattleEntityView view, InputService input,
            IBattleHudView hudView, GameObject hudInstance, UnityEngine.Events.UnityAction menuClick,
            BattleHudModel model, WeaponCatalog weapons = null,
            Func<int, string> weaponNameOf = null, Func<long, int, int> resolveKillWeaponDefId = null,
            LiteGame.Battle.Combat.Weapons.Presentation.WeaponPresentationCatalog weaponPresentation = null,
            IContentService content = null)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            _view = hudView;
            _hudInstance = hudInstance;
            _menuClick = menuClick;
            _model = model ?? throw new ArgumentNullException(nameof(model));

            if (_hudInstance != null)
            {
                _uiHost = new UIPresentationHost();
                _uiHost.AttachRoot(_hudInstance.transform, new UIPresentationContext(host.Events, locale: null, playAudio: null));
                _uiHost.NotifyShow();
            }

            AttachCrosshair(host, view, input);
            AttachHud(host, view, weapons, weaponNameOf);
            AttachRankboard(host);
            AttachKillFeed(host, resolveKillWeaponDefId);
            AttachNetworkHud(host);
            AttachMatchTimer(host);
            AttachLoadoutPanel(host, input, weaponPresentation, content);
        }

        /// <summary>挂死亡/复活 HUD（中央倒计时 + 归属 + 保护角标）；件不齐 → 静默降级。</summary>
        public void AttachRespawnHud(PresentationHost host)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            if (_view == null) return;                  // HUD 已整体降级（AttachHud/准心处已警告）
            if (!_view.HasRespawnHud)
            {
                Log.Warning("HUD prefab 死亡/复活件不齐（中央面板 3 件）——死亡等待面板静默降级", GameLogTags.Battle);
                return;
            }
            host.Add(new BattleRespawnHudDriver(
                _model.Respawn,
                _view.RespawnRoot, _view.RespawnTitle, _view.RespawnCountdown,
                _view.ProtectionRoot));
            Log.Info("respawn-hud-attached", GameLogTags.Battle);
        }

        /// <summary>HUD 根件销毁 + UI 表现宿主释放 + 菜单钮监听摘除（在 PresentationHost 释放之后、视图根之前调用）。</summary>
        public void DisposeRoot()
        {
            _uiHost?.Dispose();
            _uiHost = null;

            if (_hudInstance != null)                 // ScreenSpace Canvas——随离场销毁
            {
                if (_view != null && _view.SettingsButton != null && _menuClick != null)
                    _view.SettingsButton.onClick.RemoveListener(_menuClick);   // 菜单钮监听随拆（存实例移除）
                _menuClick = null;
                UnityObjects.Destroy(_hudInstance);
                _hudInstance = null;
            }
            _crosshair = null;
            _scopeOverlay = null;
            _model = null;
            _view = null;
        }

        /// <summary>本地阵亡事实（复活读源；未对齐/无源 = 未知 → 不施加阵亡门——如实不猜）。</summary>
        private bool IsLocalDeadNow()
            => _model.Respawn.TryGetLocalRespawn(out BattleRespawnFacts facts) && facts.Dead;

        /// <summary>
        /// 挂对局准心与光学开镜表现组件：<see cref="BattleHudView"/> 缺失时静默降级。
        /// 准心画布无 GraphicRaycaster 且 CanvasGroup 不拦射线——**永不参与输入**；上下文门被拦时由驱动自己藏准心。
        /// </summary>
        private void AttachCrosshair(PresentationHost host, BattleEntityView view, InputService input)
        {
            if (_view == null)
            {
                Log.Warning("HUD prefab 缺失/未实例化——准心静默降级", GameLogTags.Battle);
                return;
            }

            _crosshair = new BattleCrosshairDriver(view, input, (RectTransform)_view.RootTransform, _view.CrosshairRoot,
                hip: _view.HipForm,
                ads: _view.AdsForm,
                feel: _crosshairFeel,                              // 手感投影（null = 测试装配回落 Default）——位置恒屏心（TPS）
                isLocalDead: IsLocalDeadNow,                        // 阵亡门：复活面板占屏心期间不显示准心
                hitmarkerRoot: _view.HitmarkerRoot,
                hitmarkerTicks: _view.HitmarkerTicks);
            host.Add(_crosshair);

            if (_view.SniperScopeRoot != null)
            {
                _scopeOverlay = new BattleScopeOverlayDriver(_view.SniperScopeRoot, _view.SniperScopeZoomText);
                host.Add(_scopeOverlay);
            }
            else
            {
                _scopeOverlay = null;
            }
            Log.Info("crosshair-attached", GameLogTags.Battle);
        }

        /// <summary>挂 HUD 面板（血条/弹药——技能栏静态占位）：驱动读本地**预测态**，值变化才写、未对齐整组隐藏。</summary>
        private void AttachHud(PresentationHost host, BattleEntityView entityView, WeaponCatalog weapons, Func<int, string> weaponNameOf)
        {
            if (_view == null)
            {
                Log.Warning("HUD prefab 缺失/未实例化——HUD 面板静默降级", GameLogTags.Battle);
                return;
            }

            host.Add(new BattleHudDriver(_model.Predicted,
                _view.PanelGroup, _view.HpBar, _view.AmmoText,
                _view.ReloadLabel,                               // 缺标签件=驱动内静默降级（不显示换弹态）
                _view.ReserveAmmoText, _view.SlashSeparator,      // 剩余备弹读出（缺件=静默降级：只显当前弹匣）
                _view.CurrentWeaponIcon, _view.WeaponIcons,
                weaponDefIdOf: () => entityView != null && entityView.LocalEntityId != 0
                    && entityView.TryGetSlot(entityView.LocalEntityId, out int slot)
                    && entityView.TryGetWeaponDefId(slot, out int defId) ? defId : -1,
                currentWeaponName: _view.CurrentWeaponName,
                weaponNameOf: weaponNameOf,
                weapons: weapons));
            if (_view.SettingsButton != null && _menuClick != null)
                _view.SettingsButton.onClick.AddListener(_menuClick);   // 对局菜单钮 → 流程层开设置页（退场链）
            Log.Info("hud-attached", GameLogTags.Battle);
        }

        /// <summary>挂局内排行榜（FFA "比分"＝击杀）：读公共事实（权威镜像优先）；格件不齐 → 静默降级。</summary>
        private void AttachRankboard(PresentationHost host)
        {
            if (_view == null) return;                  // HUD 已整体降级（AttachHud/准心处已警告）
            if (!_view.HasRankboard)
            {
                Log.Warning("HUD prefab 排行榜格不齐（格根/名字/击杀/高亮）×8——排行榜静默降级", GameLogTags.Battle);
                return;
            }
            host.Add(new BattleRankboardDriver(_model.Public,
                _model.LocalEntityId,
                _view.RankCells, _view.RankNames, _view.RankKills, _view.RankHighlights,
                _view.TeamScoreText,                    // 团队比分预留节点（缺 = 驱动内跳过）
                _strategy.Rank));                           // 策略表全序（缺表 = 击杀降序→EntityId 升序）
            Log.Info("rankboard-attached", GameLogTags.Battle);
        }

        /// <summary>挂全局击杀提示：消费会话公共战斗事件面的击杀队列；行件不齐 → 静默降级。</summary>
        private void AttachKillFeed(PresentationHost host, Func<long, int, int> resolveKillWeaponDefId)
        {
            if (_view == null) return;                  // HUD 已整体降级（AttachHud/准心处已警告）
            if (!_view.HasKillFeed)
            {
                Log.Warning("HUD prefab 击杀提示行件不齐（行四组）×4——击杀提示静默降级", GameLogTags.Battle);
                return;
            }
            host.Add(new BattleKillFeedDriver(_model.Predicted,
                _model.Feed,
                _view.WeaponIcons,
                _view.KillFeedRows, _view.KillFeedKillers, _view.KillFeedWeapons, _view.KillFeedVictims,
                resolveKillWeaponDefId));
            Log.Info("kill-feed-attached", GameLogTags.Battle);
        }

        /// <summary>挂网络质量显示（会话探针 RTT/丢包千分比）；件缺失 → 静默降级。</summary>
        private void AttachNetworkHud(PresentationHost host)
        {
            if (_view == null) return;                  // HUD 已整体降级（AttachHud/准心处已警告）
            if (_view.NetStatsRoot == null || _view.NetStatsText == null)
            {
                Log.Warning("HUD prefab 网络质量件缺失——网络质量显示静默降级", GameLogTags.Battle);
                return;
            }
            host.Add(new BattleNetworkHudDriver(_model.Quality,
                _view.NetStatsRoot.gameObject, _view.NetStatsText));
            Log.Info("net-stats-attached", GameLogTags.Battle);
        }

        /// <summary>挂局时倒计时（mm:ss，预测态 Match.Timer）；件缺失 → 静默降级。</summary>
        private void AttachMatchTimer(PresentationHost host)
        {
            if (_view == null) return;                  // HUD 已整体降级（AttachHud/准心处已警告）
            if (_view.MatchTimerRoot == null || _view.MatchTimerText == null)
            {
                Log.Warning("HUD prefab 局时倒计时期件缺失——倒计时静默降级", GameLogTags.Battle);
                return;
            }
            host.Add(new BattleMatchTimerDriver(_model.Predicted, _view.MatchTimerRoot, _view.MatchTimerText));
            Log.Info("match-timer-attached", GameLogTags.Battle);
        }

        /// <summary>挂死斗局内武器选择浮层（B 键开关，热身/死亡/复活 10s 内可换）；件缺失 → 静默降级。</summary>
        private void AttachLoadoutPanel(PresentationHost host, InputService input,
            LiteGame.Battle.Combat.Weapons.Presentation.WeaponPresentationCatalog weaponPresentation,
            IContentService content)
        {
            if (_view == null || _view.LoadoutPanel == null) return;
            host.Add(new BattleLoadoutPanelDriver(_model.Predicted, input, _view.LoadoutPanel, weaponPresentation, content));
            Log.Info("loadout-panel-attached", GameLogTags.Battle);
        }
    }
}
