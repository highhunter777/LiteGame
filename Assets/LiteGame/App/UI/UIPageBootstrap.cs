using LiteGame.App.Audio;
using System;
using System.Collections.Generic;
using LiteFramework.Core.Event;
using LiteFramework.Core.Fsm;
using LiteFramework.Services.Presentation;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Settings;
using LiteGame.App.Config;
using LiteGame.App.Config.Projections;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Contracts.Loadout;
using LiteGame.App.Flow.Battle;
using LiteGame.App.Flow.Stages;
using LiteGame.Battle.Settlement.Presentation;
using LiteGame.Battle.ShootingRange.Presentation;
using LiteGame.Battle.World.Map.Logic;
using LiteGame.Battle.World.Map.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using LiteGame.Business.Account.Login.Presentation;
using LiteGame.Business.Lobby.Loadout.Logic.Contracts;
using LiteGame.Business.Lobby.Loadout.Presentation;
using LiteGame.Business.Lobby.Records.Logic;
using LiteGame.Business.Lobby.Records.Presentation;
using LiteGame.Business.Lobby.Rooms.Logic;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Http;
using LiteGame.Business.Lobby.Rooms.Presentation;
using LiteGame.Business.Settings.Preferences.Logic;
using LiteGame.Business.Settings.Preferences.Presentation;
using LiteGame.HotFramework.Audio;
using LiteSim.Config;

namespace LiteGame.App.UI
{
    /// <summary>产品页面模块注册与全局表现宿主（音乐/设置应用/阶段事件转发）。</summary>
    internal sealed class UIPageBootstrap : IDisposable
    {
        private readonly AudioSettingsApplier _audioApplier;
        private readonly PresentationHost _presentationHost;
        private readonly StageMachine<ProcedureId, ProcedureArgs> _machine;
        private readonly Action _publishStageChanged;
        private bool _disposed;

        internal UIPageBootstrap(
            UIRuntime ui,
            AudioService audio,
            IContentService content,
            IConfigService config,
            SettingService settingsService,
            GameSettings gameSettings,
            LookPreferences look,
            EventBus events,
            IMapProvider map,
            AccountService accounts,
            IAccountLogin accountLogin,
            LobbyAccountSession lobbyAccount,
            ILoadoutService loadout,
            IWeaponCatalogService weaponCatalog,
            BattleFlowController procedureFlow,
            PageFlow pageFlow,
            StageMachine<ProcedureId, ProcedureArgs> machine,
            ProcedureBattle procedureBattle)
        {
            _machine = machine;
            _audioApplier = new AudioSettingsApplier(audio, events);
            _audioApplier.Apply(gameSettings);

            _publishStageChanged = () =>
            {
                if (!events.IsDisposed)
                    events.Publish(new ProcedureStageChangedEvent((int)machine.Current, machine.Current.ToString()));
            };
            _machine.StageChanged += _publishStageChanged;

            _presentationHost = new PresentationHost(events);
            _presentationHost.Add(new AmbientMusicService(audio, content,
                machine.Current, procedureBattle?.ActiveMapId ?? 0));

            var presenters = ui.Presenters;
            var settings = new ProductSettings(gameSettings, settingsService, events, look);
            var lobby = new LobbySession(accounts, lobbyAccount,
                procedureFlow, id => config.Tables.TbMap?.GetOrDefault(id)?.Name);

            bool TryStartOfflineTraining()
            {
                int primary = loadout != null && loadout.IsConfigured ? loadout.ActivePreset.PrimaryWeaponId : -1;
                int secondary = loadout != null && loadout.IsConfigured ? loadout.ActivePreset.SecondaryWeaponId : -1;
                return procedureFlow.StartLocal(new LocalBattleRequest(MapTableProjection.TrainingMapId,
                    LocalBattleRule.ShootingRange, seed: 1,
                    initialPrimaryWeaponId: primary, initialSecondaryWeaponId: secondary)).Ok;
            }

            IReadOnlyList<LobbyMapOption> GetLobbyMaps()
            {
                var options = map.Options;
                var maps = new LobbyMapOption[options.Count];
                for (int i = 0; i < maps.Length; i++)
                    maps[i] = new LobbyMapOption(options[i].Id, options[i].Name);
                return maps;
            }

            presenters.Register<ILoginPageView>(PageIds.Page_Login, _ => new LoginPresenter(accountLogin));
            presenters.Register<IOfflinePageView>(PageIds.Page_Offline, _ => new OfflinePresenter(accountLogin.IsConfigured, TryStartOfflineTraining));
            presenters.Register<ILobbyPageView>(PageIds.Page_Lobby,
                _ => new LobbyPresenter(lobby, GetLobbyMaps, lobbyAccount, TryStartOfflineTraining, loadout, weaponCatalog));
            presenters.Register<IRoomPageView>(PageIds.Page_Room, _ => new RoomPresenter(lobby));
            presenters.Register<ILoadoutPageView>(PageIds.Page_Loadout, _ => new LoadoutPresenter(loadout, weaponCatalog));
            var recordsQuery = RecordsModule.CreateQuery(lobbyAccount);
            presenters.Register<IRecordsPageView>(PageIds.Page_Records, _ => new RecordsPresenter(recordsQuery));
            presenters.Register<ISettingsPageView>(PageIds.Page_Settings,
                _ => new SettingsPresenter(settings, accountLogin, ui.Feedback, procedureFlow));
            ui.UI.RegisterModal(PageIds.Page_Settings);
            presenters.Register<IResultPageView>(PageIds.Page_Result, _ => new ResultPresenter(pageFlow.ReturnToLobbyFromSettlement));
        }

        internal void Tick(float realDelta) => _presentationHost.Tick(realDelta);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _machine.StageChanged -= _publishStageChanged;
            _presentationHost.Dispose();
            _audioApplier.Dispose();
        }
    }
}
