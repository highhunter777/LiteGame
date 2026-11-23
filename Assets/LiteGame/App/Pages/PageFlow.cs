using LiteGame.App.Flow.Battle;
using LiteGame.Battle.Settlement.Logic.Contracts;
using LiteGame.App.Contracts.Navigation;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity.Async;
using LiteFramework.Core.Logging;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using LiteGame.Battle.Settlement.Presentation;
using LiteGame.Business.Settings.Preferences.Presentation;

namespace LiteGame.App.Pages
{
    /// <summary>编排启动落点、对局页面与房间恢复后的导航。</summary>
    public sealed class PageFlow : ILoginSurface, IBattlePresentationFlow
    {
        private readonly UINavigationController _nav;
        private readonly UIService _ui;
        private readonly ISettlementSummary _settlement;     // 结算摘要端口（行表全序/名次口径归 Battle）

        private Landing _landing;                            // 启动落点（对局失败回大厅的语境判据：dev 直入不强行开大厅）
        private Landing? _localBattleReturn;
        private Func<UniTask<bool>> _savedPlatformBack;      // 对局菜单 Back 策略启用前的原装订（还原用）
        private long _recoveryGeneration;                    // 实例恢复代次：登录/宿主退出使旧恢复失效（不跨实例）

        public PageFlow(UINavigationController nav, UIService ui, ISettlementSummary settlement)
        {
            _nav = nav ?? throw new ArgumentNullException(nameof(nav));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _settlement = settlement ?? throw new ArgumentNullException(nameof(settlement));
        }

        public enum Landing
        {
            None,
            Login,
            Lobby,
            Offline,
        }

        /// <summary>冷启动打开首屏。返回时导航已提交。</summary>
        public async UniTask OpenLandingAsync(Landing landing, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            switch (landing)
            {
                case Landing.None: break;
                case Landing.Login: await _nav.GoAsync(PageIds.Page_Login, ct: ct); break;
                case Landing.Lobby: await _nav.GoAsync(PageIds.Page_Lobby, ct: ct); break;
                case Landing.Offline: await _nav.GoAsync(PageIds.Page_Offline, ct: ct); break;
                default: throw new ArgumentOutOfRangeException(nameof(landing));
            }
            ct.ThrowIfCancellationRequested();
            _landing = landing;
        }

        public UniTask PrepareLocalBattlePagesAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _localBattleReturn = IsOpen(PageIds.Page_Offline) || _landing is Landing.None or Landing.Offline
                ? Landing.Offline
                : IsLoginOpen ? Landing.Login : Landing.Lobby;
            return _nav.CloseAllAsync(ct);
        }

        internal async UniTask RestoreLocalBattlePagesAsync(CancellationToken ct)
        {
            Landing? target = _localBattleReturn;
            _localBattleReturn = null;
            int? page = target switch
            {
                Landing.Offline => PageIds.Page_Offline,
                Landing.Login => PageIds.Page_Login,
                Landing.Lobby => PageIds.Page_Lobby,
                _ => null
            };
            if (page.HasValue) await _nav.ReplaceAsync(page.Value, ct: ct);
        }

        /// <summary>登录页是否已在场（账号重入的幂等判据）。</summary>
        public bool IsLoginOpen => IsOpen(PageIds.Page_Login);

        /// <summary>账号重入使旧恢复失效，并把当前页面替换为登录页。</summary>
        public void ShowLogin(string reason)
        {
            _landing = Landing.Login;
            InvalidateRecovery();                                // 旧房间清理随后完成也不得覆盖登录页
            Log.Info($"账号重入：回登录页（{reason}）", LogTag.UI);
            Replace(PageIds.Page_Login, null);
        }

        /// <summary>当前入口代次（操作开始时签发；恢复完成时比对）。</summary>
        public long RecoveryGeneration => _recoveryGeneration;

        /// <summary>入口是否仍是签发代次（未登记代次 = 不按代次拦截，仍受登录页在场保护）。</summary>
        internal bool IsRecoveryGenerationCurrent(long generation)
            => generation == long.MinValue || generation == _recoveryGeneration;

        /// <summary>使所有在途恢复失效（登录/宿主退出）；不触发导航。</summary>
        internal void InvalidateRecovery()
        {
            _localBattleReturn = null;
            unchecked { _recoveryGeneration++; }
        }

        /// <summary>进对局前关掉在开的页面（**dev 测试入口**路径用：从大厅/开发控制台直接进局时，
        /// 页面会盖住对局 HUD——产品路径由"房间页→开局"自然收口，此处补 dev 入口的同一语义）。
        /// 幂等：无页面 = no-op。</summary>
        public void CloseOpenPagesForBattle() => _nav.CloseAllAsync().ForgetLogged("PageFlow");

        /// <summary>对局开局（StartGame 已到）关房间页——对局场景接管画面（房间页若在），
        /// 页面栈随之清空（结算页压栈即新根）。</summary>
        public void CloseRoomIfOpen() => CloseIfOpen(PageIds.Page_Room);

        /// <summary>
        /// 对局结束（对局运行端口 Ended）：正常结束（Completed + 冻结结果在）→ 结算页（带本局结果）。
        /// </summary>
        public void OnMatchEnded(bool completed, LiteProtocol.Proto.MatchEnded result, int localPlayerId,
            long recoveryGeneration = long.MinValue)
        {
            // 登录页是账号重入的更高优先落点：旧房间清理/旧代次完成一律不得覆盖。
            if (IsLoginOpen) return;
            if (!IsRecoveryGenerationCurrent(recoveryGeneration)) return;

            // 对局菜单随对局结束收口：菜单开着时自然结束/离场——结算页/大厅须直接可见，不被设置页压着。
            CloseIfOpen(PageIds.Page_Settings);
            if (completed && result != null)
            {
                Go(PageIds.Page_Result, ResultPageData.FromMatchEnd(_settlement, result, localPlayerId));
                return;
            }

            ReturnToLobby();
        }

        /// <summary>从结算返回大厅，替换结算页，不受启动落点限制。</summary>
        internal void ReturnToLobbyFromSettlement() => Replace(PageIds.Page_Lobby, null);

        /// <summary>在线房间失败或离场回大厅。离线入口与开发直入由各自会话处理。</summary>
        private void ReturnToLobby()
        {
            if (_landing is Landing.None or Landing.Offline || IsOpen(PageIds.Page_Lobby)) return;
            Replace(PageIds.Page_Lobby, null);
        }

        /// <summary>对局中打开设置页（HUD 菜单钮与空栈 Back 共用入口）：导航数据带 <c>battleExit</c>——
        /// 设置页按它门控"退出对局"按钮（登录/大厅/结算的设置入口不带数据，不显退场钮）。</summary>
        public void OpenBattleSettings()
            => Go(PageIds.Page_Settings, new SettingsPageData(true));

        /// <summary>启用对局菜单 Back 策略（对局视图建立后启用、离场收尾停用）：平台返回先走原 Back 链
        /// （Loading 拦截/最顶弹窗/设置页照常关闭），空栈（无可返回目标）时打开设置页——对局中
        /// "ESC＝菜单"语义。替换 <see cref="UIService"/> 的平台返回装订并保存原值；停用时还原
        /// （若期间被外部改写则不覆盖——只认自己的包装）。</summary>
        public void EnableBattleMenuBack()
        {
            if (_ui.Focus.PlatformBack == BattleBack) return;        // 幂等（重复启用不叠加包装）
            _savedPlatformBack = _ui.Focus.PlatformBack;
            _ui.Focus.PlatformBack = BattleBack;
        }

        /// <summary>停用对局菜单 Back 策略并还原原装订（对局收尾必调——ESC 不得在对局外开设置页）。</summary>
        public void DisableBattleMenuBack()
        {
            if (_ui.Focus.PlatformBack == BattleBack)
                _ui.Focus.PlatformBack = _savedPlatformBack;
            _savedPlatformBack = null;
        }

        /// <summary>对局菜单平台返回：先走原 Back 链，无可返回目标（false / 未装订）才开设置页——
        /// 两条路径都消费本次返回。</summary>
        private async UniTask<bool> BattleBack()
        {
            Func<UniTask<bool>> original = _savedPlatformBack;
            if (original != null && await original()) return true;
            OpenBattleSettings();
            return true;
        }

        private void Go(int formId, IUIData data)
            => _nav.GoAsync(formId, data).ForgetLogged($"PageFlow.Go[{formId}]");

        private void Replace(int formId, IUIData data)
            => _nav.ReplaceAsync(formId, data).ForgetLogged($"PageFlow.Replace[{formId}]");

        private void CloseIfOpen(int formId)
            => _nav.CloseIfOpenAsync(formId).ForgetLogged("PageFlow");

        private bool IsOpen(int formId) => _ui.IsOpen(formId);

    }
}
