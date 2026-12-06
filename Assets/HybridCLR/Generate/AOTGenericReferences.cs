using System.Collections.Generic;
public class AOTGenericReferences : UnityEngine.MonoBehaviour
{

    // {{ AOT assemblies
    public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>
    {
        "Cinemachine.dll",
        "DOTween.dll",
        "Google.Protobuf.dll",
        "LiteFramework.Core.dll",
        "LiteFramework.dll",
        "Luban.Runtime.dll",
        "System.Core.dll",
        "System.dll",
        "UniTask.dll",
        "Unity.Animation.Rigging.dll",
        "Unity.InputSystem.dll",
        "UnityEngine.CoreModule.dll",
        "mscorlib.dll",
    };
    // }}

    // {{ constraint implement type
    // }} 

    // {{ AOT generic types
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Audio.AmbientMusicService.<LoadDefaultPresetAsync>d__17>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.GameApp.<ShutdownAsync>d__69>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.GameApp.<StartAsync>d__67>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.Steps.LoadConfigStep.<ExecuteAsync>d__6>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.Steps.LoadConfigStep.<LoadConfigBytesAsync>d__7,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.Steps.OpenLandingStep.<ExecuteAsync>d__6>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__LoadAtlasAsync|0>d,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.Steps.PrepareContentStep.<BindSpriteAtlasesAsync>d__9>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Boot.Steps.PrepareContentStep.<ExecuteAsync>d__8>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Config.ConfigService.<LoadAsync>d__27>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponIconAsync>d__12,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponPrefabAsync>d__11,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Config.Projections.WeaponCatalogService.<TryAcquireSpriteAsync>d__13,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.BattleFlowController.<EnterCoreAsync>d__26,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.BattleFlowController.<RecoverAndReleaseAsync>d__31>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadAsync>d__9>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadOwnedSceneAsync>d__10>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.BattleSceneGroup.<UnloadAsync>d__11>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.LocalBattleFlow.<RunAsync>d__15>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.ProcedureBattle.<ActivateBattleViewAsync>d__32>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.ProcedureBattle.<RunLocalAsync>d__30>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.ProcedureBattle.<ShowCleanupFailureAsync>d__36,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Battle.RoomFlowOperation.<WaitLeaveAsync>d__96,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Recovery.AccountReentry.<ReturnToLoginAsync>d__9,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Recovery.AppRecoveryActions.<ClearContentCacheAsync>d__5,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Stages.ProcedureError.<RunAsyncCore>d__3>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Stages.StageSignal.<Wait>d__0<object>>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.UI.PageFlow.<BattleBack>d__26,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.UI.PageFlow.<OpenLandingAsync>d__8>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.UI.PageFlow.<RestoreLocalBattlePagesAsync>d__10>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.UI.UIRuntime.<LoadDefaultAudioPresetAsync>d__28>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.App.UI.UIRuntime.<LoadPrefabLeaseAsync>d__31,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<BindIconAsync>d__59>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<TryAcquireSpriteAsync>d__60,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.Session.Online.Logic.BattleSession.<WaitStartedOrEndedAsync>d__40,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAsync>d__74<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAudioClipsAsync>d__83>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireBodyGlowMaterialAsync>d__79>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberAsync>d__80>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberMaterialsAsync>d__81>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireEntityPrefabAsync>d__76>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireHudAsync>d__78>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireLaserSightAsync>d__77>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireWeaponAssetsAsync>d__82>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<LoadAsync>d__70>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireGripCatalogAsync>d__39,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireRootMotionAsync>d__38,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Account.Login.Logic.AccountService.<ExecuteAuthorizedAsync>d__22<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Account.Login.Logic.AccountService.<GuestLoginAsync>d__21,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendOnceAsync>d__7<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Account.Login.Logic.MetaLoginService.<GuestLoginAsync>d__11,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Account.Login.Presentation.LoginPresenter.<LoginAsync>d__8>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<CommitChangeAsync>d__26,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<RefreshAsync>d__23,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<EquipAsync>d__22>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<RefreshFromServerAsync>d__20>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<SetActiveAsync>d__21>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Loadout.Presentation.LobbyWeaponPresenter.<LoadAndAttachAsync>d__18>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Loadout.Presentation.Page_LoadoutView.<LoadCardIconAsync>d__72>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Records.Logic.RecordsQueryService.<ListRecordsAsync>d__3,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Records.Presentation.RecordsPresenter.<LoadAsync>d__5>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<CancelAsync>d__28,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<EnqueueAsync>d__27,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<PollStatusAsync>d__29,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyMetaClient.<RequestJoinTicketAsync>d__4,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<CreateRoomAsync>d__16,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<LeaveRoomAsync>d__20,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<ListRoomsAsync>d__14,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<RefreshRoomAsync>d__19,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<StartRoomAsync>d__21,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CancelMatchmakingAsync>d__49>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CreateRoomAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnqueueQuickMatchAsync>d__48>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnterAsync>d__44>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<PollMatchmakingAsync>d__51>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<RefreshRoomsAsync>d__42>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<LeaveRoomAsync>d__16>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<PollRoomAsync>d__14>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<RequestStartMatchAsync>d__18>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmExitAsync>d__30>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmResetAsync>d__29>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.Audio.AudioService.<FadeAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Anim.TransitionSequenceHelper.<WaitAsync>d__1>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseFormAsync>d__38>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseLoadingAsync>d__37>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseThroughUiAsync>d__36>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Feedback.FeedbackService.<PushToastAsync>d__54>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Feedback.UIBubble.<HideAfterAsync>d__3>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Runtime.UIService.<<BackAsync>b__58_0>d,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Runtime.UIService.<CloseCoreAsync>d__65,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<LiteGame.HotFramework.Vfx.VfxService.<LoadAndMaterializeAsync>d__44>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Audio.AmbientMusicService.<LoadDefaultPresetAsync>d__17>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.GameApp.<ShutdownAsync>d__69>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.GameApp.<StartAsync>d__67>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.Steps.LoadConfigStep.<ExecuteAsync>d__6>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.Steps.LoadConfigStep.<LoadConfigBytesAsync>d__7,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.Steps.OpenLandingStep.<ExecuteAsync>d__6>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__LoadAtlasAsync|0>d,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.Steps.PrepareContentStep.<BindSpriteAtlasesAsync>d__9>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Boot.Steps.PrepareContentStep.<ExecuteAsync>d__8>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Config.ConfigService.<LoadAsync>d__27>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponIconAsync>d__12,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponPrefabAsync>d__11,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Config.Projections.WeaponCatalogService.<TryAcquireSpriteAsync>d__13,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.BattleFlowController.<EnterCoreAsync>d__26,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.BattleFlowController.<RecoverAndReleaseAsync>d__31>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadAsync>d__9>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadOwnedSceneAsync>d__10>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.BattleSceneGroup.<UnloadAsync>d__11>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.LocalBattleFlow.<RunAsync>d__15>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.ProcedureBattle.<ActivateBattleViewAsync>d__32>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.ProcedureBattle.<RunLocalAsync>d__30>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.ProcedureBattle.<ShowCleanupFailureAsync>d__36,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Battle.RoomFlowOperation.<WaitLeaveAsync>d__96,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Recovery.AccountReentry.<ReturnToLoginAsync>d__9,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Recovery.AppRecoveryActions.<ClearContentCacheAsync>d__5,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Stages.ProcedureError.<RunAsyncCore>d__3>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Stages.StageSignal.<Wait>d__0<object>>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.UI.PageFlow.<BattleBack>d__26,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.UI.PageFlow.<OpenLandingAsync>d__8>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.UI.PageFlow.<RestoreLocalBattlePagesAsync>d__10>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.UI.UIRuntime.<LoadDefaultAudioPresetAsync>d__28>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.App.UI.UIRuntime.<LoadPrefabLeaseAsync>d__31,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<BindIconAsync>d__59>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<TryAcquireSpriteAsync>d__60,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.Session.Online.Logic.BattleSession.<WaitStartedOrEndedAsync>d__40,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAsync>d__74<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAudioClipsAsync>d__83>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireBodyGlowMaterialAsync>d__79>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberAsync>d__80>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberMaterialsAsync>d__81>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireEntityPrefabAsync>d__76>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireHudAsync>d__78>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireLaserSightAsync>d__77>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireWeaponAssetsAsync>d__82>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<LoadAsync>d__70>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireGripCatalogAsync>d__39,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireRootMotionAsync>d__38,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Account.Login.Logic.AccountService.<ExecuteAuthorizedAsync>d__22<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Account.Login.Logic.AccountService.<GuestLoginAsync>d__21,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendOnceAsync>d__7<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Account.Login.Logic.MetaLoginService.<GuestLoginAsync>d__11,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Account.Login.Presentation.LoginPresenter.<LoginAsync>d__8>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<CommitChangeAsync>d__26,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<RefreshAsync>d__23,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<EquipAsync>d__22>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<RefreshFromServerAsync>d__20>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<SetActiveAsync>d__21>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Loadout.Presentation.LobbyWeaponPresenter.<LoadAndAttachAsync>d__18>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Loadout.Presentation.Page_LoadoutView.<LoadCardIconAsync>d__72>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Records.Logic.RecordsQueryService.<ListRecordsAsync>d__3,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Records.Presentation.RecordsPresenter.<LoadAsync>d__5>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<CancelAsync>d__28,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<EnqueueAsync>d__27,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<PollStatusAsync>d__29,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyMetaClient.<RequestJoinTicketAsync>d__4,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<CreateRoomAsync>d__16,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<LeaveRoomAsync>d__20,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<ListRoomsAsync>d__14,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<RefreshRoomAsync>d__19,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<StartRoomAsync>d__21,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CancelMatchmakingAsync>d__49>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CreateRoomAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnqueueQuickMatchAsync>d__48>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnterAsync>d__44>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<PollMatchmakingAsync>d__51>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<RefreshRoomsAsync>d__42>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<LeaveRoomAsync>d__16>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<PollRoomAsync>d__14>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<RequestStartMatchAsync>d__18>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmExitAsync>d__30>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmResetAsync>d__29>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.Audio.AudioService.<FadeAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Anim.TransitionSequenceHelper.<WaitAsync>d__1>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseFormAsync>d__38>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseLoadingAsync>d__37>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseThroughUiAsync>d__36>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Feedback.FeedbackService.<PushToastAsync>d__54>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Feedback.UIBubble.<HideAfterAsync>d__3>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Runtime.UIService.<<BackAsync>b__58_0>d,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Runtime.UIService.<CloseCoreAsync>d__65,byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<LiteGame.HotFramework.Vfx.VfxService.<LoadAndMaterializeAsync>d__44>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<int>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskVoid.<>c<LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__ResolveDeferredAsync|2>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskVoid<LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__ResolveDeferredAsync|2>d>
    // Cysharp.Threading.Tasks.CompilerServices.IStateMachineRunnerPromise<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.CompilerServices.IStateMachineRunnerPromise<byte>
    // Cysharp.Threading.Tasks.CompilerServices.IStateMachineRunnerPromise<int>
    // Cysharp.Threading.Tasks.CompilerServices.IStateMachineRunnerPromise<object>
    // Cysharp.Threading.Tasks.ITaskPoolNode<object>
    // Cysharp.Threading.Tasks.IUniTaskSource<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,byte>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,int>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.IUniTaskSource<byte>
    // Cysharp.Threading.Tasks.IUniTaskSource<int>
    // Cysharp.Threading.Tasks.IUniTaskSource<object>
    // Cysharp.Threading.Tasks.Internal.StatePool<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>>
    // Cysharp.Threading.Tasks.Internal.StatePool<Cysharp.Threading.Tasks.UniTask.Awaiter<object>>
    // Cysharp.Threading.Tasks.Internal.StateTuple<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>>
    // Cysharp.Threading.Tasks.Internal.StateTuple<Cysharp.Threading.Tasks.UniTask.Awaiter<object>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,byte>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,int>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<byte>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<int>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<object>
    // Cysharp.Threading.Tasks.UniTask.CanceledResultSource<byte>
    // Cysharp.Threading.Tasks.UniTask.CanceledResultSource<object>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,byte>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,int>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<byte>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<int>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<object>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,byte>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,int>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<byte>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<int>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<object>
    // Cysharp.Threading.Tasks.UniTask<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,byte>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,int>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask<byte>
    // Cysharp.Threading.Tasks.UniTask<int>
    // Cysharp.Threading.Tasks.UniTask<object>
    // Cysharp.Threading.Tasks.UniTaskCompletionSource<byte>
    // Cysharp.Threading.Tasks.UniTaskCompletionSource<object>
    // Cysharp.Threading.Tasks.UniTaskCompletionSourceCore<Cysharp.Threading.Tasks.AsyncUnit>
    // Cysharp.Threading.Tasks.UniTaskCompletionSourceCore<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // Cysharp.Threading.Tasks.UniTaskCompletionSourceCore<byte>
    // Cysharp.Threading.Tasks.UniTaskCompletionSourceCore<object>
    // Cysharp.Threading.Tasks.UniTaskExtensions.<>c__19<byte>
    // Cysharp.Threading.Tasks.UniTaskExtensions.<>c__19<object>
    // Cysharp.Threading.Tasks.UniTaskExtensions.AttachExternalCancellationSource<byte>
    // Cysharp.Threading.Tasks.UniTaskExtensions.AttachExternalCancellationSource<object>
    // DG.Tweening.Core.DOGetter<UnityEngine.Color>
    // DG.Tweening.Core.DOGetter<UnityEngine.Vector2>
    // DG.Tweening.Core.DOGetter<UnityEngine.Vector3>
    // DG.Tweening.Core.DOGetter<float>
    // DG.Tweening.Core.TweenerCore<UnityEngine.Color,UnityEngine.Color,DG.Tweening.Plugins.Options.ColorOptions>
    // DG.Tweening.Core.TweenerCore<UnityEngine.Vector2,UnityEngine.Vector2,DG.Tweening.Plugins.Options.VectorOptions>
    // DG.Tweening.Core.TweenerCore<UnityEngine.Vector3,UnityEngine.Vector3,DG.Tweening.Plugins.Options.VectorOptions>
    // DG.Tweening.Core.TweenerCore<float,float,DG.Tweening.Plugins.Options.FloatOptions>
    // DG.Tweening.Plugins.Core.ABSTweenPlugin<UnityEngine.Color,UnityEngine.Color,DG.Tweening.Plugins.Options.ColorOptions>
    // DG.Tweening.Plugins.Core.ABSTweenPlugin<UnityEngine.Vector2,UnityEngine.Vector2,DG.Tweening.Plugins.Options.VectorOptions>
    // DG.Tweening.Plugins.Core.ABSTweenPlugin<UnityEngine.Vector3,UnityEngine.Vector3,DG.Tweening.Plugins.Options.VectorOptions>
    // DG.Tweening.Plugins.Core.ABSTweenPlugin<float,float,DG.Tweening.Plugins.Options.FloatOptions>
    // Google.Protobuf.Collections.RepeatedField.<GetEnumerator>d__29<int>
    // Google.Protobuf.Collections.RepeatedField.<GetEnumerator>d__29<object>
    // Google.Protobuf.Collections.RepeatedField<int>
    // Google.Protobuf.Collections.RepeatedField<object>
    // Google.Protobuf.FieldCodec.<>c<int>
    // Google.Protobuf.FieldCodec.<>c<object>
    // Google.Protobuf.FieldCodec.<>c__DisplayClass38_0<int>
    // Google.Protobuf.FieldCodec.<>c__DisplayClass38_0<object>
    // Google.Protobuf.FieldCodec.<>c__DisplayClass39_0<int>
    // Google.Protobuf.FieldCodec.<>c__DisplayClass39_0<object>
    // Google.Protobuf.FieldCodec.InputMerger<int>
    // Google.Protobuf.FieldCodec.InputMerger<object>
    // Google.Protobuf.FieldCodec.ValuesMerger<int>
    // Google.Protobuf.FieldCodec.ValuesMerger<object>
    // Google.Protobuf.FieldCodec<int>
    // Google.Protobuf.FieldCodec<object>
    // Google.Protobuf.IDeepCloneable<int>
    // Google.Protobuf.IDeepCloneable<object>
    // Google.Protobuf.IMessage<object>
    // Google.Protobuf.MessageParser.<>c__DisplayClass2_0<object>
    // Google.Protobuf.MessageParser<object>
    // Google.Protobuf.ValueReader<int>
    // Google.Protobuf.ValueReader<object>
    // Google.Protobuf.ValueWriter<int>
    // Google.Protobuf.ValueWriter<object>
    // LiteFramework.Adapters.Unity.TaskObservation.<>c__DisplayClass1_0<byte>
    // LiteFramework.Adapters.Unity.TaskObservation.<>c__DisplayClass1_0<object>
    // LiteFramework.Core.Event.SignalHandler<LiteGame.Battle.Combat.Feedback.Presentation.BattleScopeStateSignal>
    // LiteFramework.Core.Event.SignalHandler<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>
    // LiteFramework.Core.Event.SignalHandler<LiteSim.Combat.Events.FrameEvent>
    // LiteFramework.Core.Fsm.IStage<int,LiteGame.App.Flow.Stages.ProcedureArgs>
    // LiteFramework.Core.Fsm.IStageHost<int,LiteGame.App.Flow.Stages.ProcedureArgs>
    // LiteFramework.Core.Fsm.ProcedureStageBase<int,LiteGame.App.Flow.Stages.ProcedureArgs>
    // LiteFramework.Core.Fsm.StageMachine<int,LiteGame.App.Flow.Stages.ProcedureArgs>
    // LiteFramework.Core.Fsm.StageMachineCore<int,LiteGame.App.Flow.Stages.ProcedureArgs>
    // LiteFramework.Services.Command.CommandBus.<>c__DisplayClass4_0<object>
    // LiteFramework.Services.Command.ICommandHandler<object>
    // LiteFramework.Services.Settings.Setting<byte>
    // LiteFramework.Services.Settings.Setting<float>
    // LiteFramework.Services.Settings.Setting<int>
    // LiteFramework.Services.Settings.Setting<object>
    // System.Action<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Action<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Action<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Action<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Action<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Action<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Action<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Action<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Action<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Action<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Action<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Action<LiteMath.SimVector3>
    // System.Action<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Action<System.ArraySegment<byte>,byte>
    // System.Action<System.ArraySegment<byte>>
    // System.Action<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Action<System.ValueTuple<int,int>>
    // System.Action<System.ValueTuple<long,byte,byte>>
    // System.Action<System.ValueTuple<object,object>>
    // System.Action<UnityEngine.Color>
    // System.Action<UnityEngine.InputSystem.InputAction.CallbackContext>
    // System.Action<UnityEngine.Vector2>
    // System.Action<UnityEngine.Vector3>
    // System.Action<byte,object,byte>
    // System.Action<byte>
    // System.Action<float>
    // System.Action<int,int>
    // System.Action<int,object>
    // System.Action<int>
    // System.Action<long>
    // System.Action<object,LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Action<object,LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Action<object,object>
    // System.Action<object>
    // System.Action<uint>
    // System.ArraySegment.Enumerator<LiteSim.Input.SimInputFrame>
    // System.ArraySegment.Enumerator<byte>
    // System.ArraySegment.Enumerator<int>
    // System.ArraySegment.Enumerator<object>
    // System.ArraySegment<LiteSim.Input.SimInputFrame>
    // System.ArraySegment<byte>
    // System.ArraySegment<int>
    // System.ArraySegment<object>
    // System.ByReference<LiteSim.Input.SimInputFrame>
    // System.ByReference<byte>
    // System.ByReference<int>
    // System.ByReference<object>
    // System.Collections.Concurrent.ConcurrentQueue.<Enumerate>d__28<object>
    // System.Collections.Concurrent.ConcurrentQueue.Segment<object>
    // System.Collections.Concurrent.ConcurrentQueue<object>
    // System.Collections.Generic.ArraySortHelper<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.ArraySortHelper<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.ArraySortHelper<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.ArraySortHelper<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.ArraySortHelper<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<int,int>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<object,object>>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.Color>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.Vector2>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.Vector3>
    // System.Collections.Generic.ArraySortHelper<int>
    // System.Collections.Generic.ArraySortHelper<long>
    // System.Collections.Generic.ArraySortHelper<object>
    // System.Collections.Generic.ArraySortHelper<uint>
    // System.Collections.Generic.Comparer<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.Comparer<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Collections.Generic.Comparer<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.Comparer<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.Comparer<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.Comparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.Comparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.Comparer<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.Comparer<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.Comparer<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.Comparer<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.Comparer<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.Comparer<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,byte>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,int>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.Comparer<System.ValueTuple<int,int>>
    // System.Collections.Generic.Comparer<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.Comparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.Comparer<UnityEngine.Color>
    // System.Collections.Generic.Comparer<UnityEngine.Vector2>
    // System.Collections.Generic.Comparer<UnityEngine.Vector3>
    // System.Collections.Generic.Comparer<byte>
    // System.Collections.Generic.Comparer<float>
    // System.Collections.Generic.Comparer<int>
    // System.Collections.Generic.Comparer<long>
    // System.Collections.Generic.Comparer<object>
    // System.Collections.Generic.Comparer<uint>
    // System.Collections.Generic.Dictionary.Enumerator<System.ValueTuple<int,int>,double>
    // System.Collections.Generic.Dictionary.Enumerator<System.ValueTuple<int,int>,object>
    // System.Collections.Generic.Dictionary.Enumerator<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.Dictionary.Enumerator<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.Dictionary.Enumerator<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.Dictionary.Enumerator<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.Dictionary.Enumerator<int,int>
    // System.Collections.Generic.Dictionary.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.Enumerator<object,LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.Dictionary.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<System.ValueTuple<int,int>,double>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<System.ValueTuple<int,int>,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,int>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection<System.ValueTuple<int,int>,double>
    // System.Collections.Generic.Dictionary.KeyCollection<System.ValueTuple<int,int>,object>
    // System.Collections.Generic.Dictionary.KeyCollection<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.Dictionary.KeyCollection<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.Dictionary.KeyCollection<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.Dictionary.KeyCollection<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.Dictionary.KeyCollection<int,int>
    // System.Collections.Generic.Dictionary.KeyCollection<int,object>
    // System.Collections.Generic.Dictionary.KeyCollection<object,LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.Dictionary.KeyCollection<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<System.ValueTuple<int,int>,double>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<System.ValueTuple<int,int>,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,int>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection<System.ValueTuple<int,int>,double>
    // System.Collections.Generic.Dictionary.ValueCollection<System.ValueTuple<int,int>,object>
    // System.Collections.Generic.Dictionary.ValueCollection<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.Dictionary.ValueCollection<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.Dictionary.ValueCollection<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.Dictionary.ValueCollection<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.Dictionary.ValueCollection<int,int>
    // System.Collections.Generic.Dictionary.ValueCollection<int,object>
    // System.Collections.Generic.Dictionary.ValueCollection<object,LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.Dictionary.ValueCollection<object,object>
    // System.Collections.Generic.Dictionary<System.ValueTuple<int,int>,double>
    // System.Collections.Generic.Dictionary<System.ValueTuple<int,int>,object>
    // System.Collections.Generic.Dictionary<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.Dictionary<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.Dictionary<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.Dictionary<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.Dictionary<int,int>
    // System.Collections.Generic.Dictionary<int,object>
    // System.Collections.Generic.Dictionary<object,LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.Dictionary<object,object>
    // System.Collections.Generic.EqualityComparer<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Collections.Generic.EqualityComparer<LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.EqualityComparer<LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.EqualityComparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.EqualityComparer<LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.EqualityComparer<LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,byte>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,int>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<int,int>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.EqualityComparer<byte>
    // System.Collections.Generic.EqualityComparer<double>
    // System.Collections.Generic.EqualityComparer<float>
    // System.Collections.Generic.EqualityComparer<int>
    // System.Collections.Generic.EqualityComparer<long>
    // System.Collections.Generic.EqualityComparer<object>
    // System.Collections.Generic.EqualityComparer<uint>
    // System.Collections.Generic.HashSet.Enumerator<int>
    // System.Collections.Generic.HashSet.Enumerator<object>
    // System.Collections.Generic.HashSet<int>
    // System.Collections.Generic.HashSet<object>
    // System.Collections.Generic.HashSetEqualityComparer<int>
    // System.Collections.Generic.HashSetEqualityComparer<object>
    // System.Collections.Generic.ICollection<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.ICollection<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.ICollection<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.ICollection<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.ICollection<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.ICollection<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.ICollection<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.ICollection<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.ICollection<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.ICollection<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.ICollection<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.ICollection<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,double>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,int>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,LiteGame.HotFramework.Vfx.VfxDef>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ICollection<System.ValueTuple<int,int>>
    // System.Collections.Generic.ICollection<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.ICollection<System.ValueTuple<object,object>>
    // System.Collections.Generic.ICollection<UnityEngine.Color>
    // System.Collections.Generic.ICollection<UnityEngine.Vector2>
    // System.Collections.Generic.ICollection<UnityEngine.Vector3>
    // System.Collections.Generic.ICollection<int>
    // System.Collections.Generic.ICollection<long>
    // System.Collections.Generic.ICollection<object>
    // System.Collections.Generic.ICollection<uint>
    // System.Collections.Generic.IComparer<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.IComparer<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.IComparer<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.IComparer<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.IComparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.IComparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.IComparer<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.IComparer<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.IComparer<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.IComparer<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.IComparer<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.IComparer<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IComparer<System.ValueTuple<int,int>>
    // System.Collections.Generic.IComparer<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.IComparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.IComparer<UnityEngine.Color>
    // System.Collections.Generic.IComparer<UnityEngine.Vector2>
    // System.Collections.Generic.IComparer<UnityEngine.Vector3>
    // System.Collections.Generic.IComparer<int>
    // System.Collections.Generic.IComparer<long>
    // System.Collections.Generic.IComparer<object>
    // System.Collections.Generic.IComparer<uint>
    // System.Collections.Generic.IEnumerable<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.IEnumerable<LiteFramework.Core.Logging.LogEntry>
    // System.Collections.Generic.IEnumerable<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.IEnumerable<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.IEnumerable<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.IEnumerable<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.IEnumerable<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.IEnumerable<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.IEnumerable<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.IEnumerable<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.IEnumerable<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.IEnumerable<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.IEnumerable<LiteProtocol.Diagnostics.DiagEvent>
    // System.Collections.Generic.IEnumerable<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,double>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,int>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,LiteGame.HotFramework.Vfx.VfxDef>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<int,int>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<object,object>>
    // System.Collections.Generic.IEnumerable<UnityEngine.Color>
    // System.Collections.Generic.IEnumerable<UnityEngine.Vector2>
    // System.Collections.Generic.IEnumerable<UnityEngine.Vector3>
    // System.Collections.Generic.IEnumerable<int>
    // System.Collections.Generic.IEnumerable<long>
    // System.Collections.Generic.IEnumerable<object>
    // System.Collections.Generic.IEnumerable<uint>
    // System.Collections.Generic.IEnumerator<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.IEnumerator<LiteFramework.Core.Logging.LogEntry>
    // System.Collections.Generic.IEnumerator<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.IEnumerator<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.IEnumerator<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.IEnumerator<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.IEnumerator<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.IEnumerator<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.IEnumerator<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.IEnumerator<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.IEnumerator<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.IEnumerator<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.IEnumerator<LiteProtocol.Diagnostics.DiagEvent>
    // System.Collections.Generic.IEnumerator<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,double>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,int>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,LiteGame.HotFramework.Vfx.VfxDef>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<int,int>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<object,object>>
    // System.Collections.Generic.IEnumerator<UnityEngine.Color>
    // System.Collections.Generic.IEnumerator<UnityEngine.Vector2>
    // System.Collections.Generic.IEnumerator<UnityEngine.Vector3>
    // System.Collections.Generic.IEnumerator<int>
    // System.Collections.Generic.IEnumerator<long>
    // System.Collections.Generic.IEnumerator<object>
    // System.Collections.Generic.IEnumerator<uint>
    // System.Collections.Generic.IEqualityComparer<System.ValueTuple<int,int>>
    // System.Collections.Generic.IEqualityComparer<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.IEqualityComparer<int>
    // System.Collections.Generic.IEqualityComparer<object>
    // System.Collections.Generic.IList<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.IList<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.IList<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.IList<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.IList<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.IList<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.IList<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.IList<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.IList<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.IList<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.IList<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.IList<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IList<System.ValueTuple<int,int>>
    // System.Collections.Generic.IList<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.IList<System.ValueTuple<object,object>>
    // System.Collections.Generic.IList<UnityEngine.Color>
    // System.Collections.Generic.IList<UnityEngine.Vector2>
    // System.Collections.Generic.IList<UnityEngine.Vector3>
    // System.Collections.Generic.IList<int>
    // System.Collections.Generic.IList<long>
    // System.Collections.Generic.IList<object>
    // System.Collections.Generic.IList<uint>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Battle.Settlement.Logic.Contracts.MatchSettlementRow>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Business.Lobby.Loadout.Logic.Contracts.LoadoutPreset>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutCategoryViewItem>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutWeaponCardViewItem>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Business.Lobby.Rooms.Logic.Contracts.LobbyMapOption>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.IReadOnlyCollection<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.IReadOnlyCollection<LiteProtocol.Diagnostics.DiagEvent>
    // System.Collections.Generic.IReadOnlyCollection<LiteSim.Combat.Config.CombatConfigDigest.Entry>
    // System.Collections.Generic.IReadOnlyCollection<int>
    // System.Collections.Generic.IReadOnlyCollection<object>
    // System.Collections.Generic.IReadOnlyDictionary<int,object>
    // System.Collections.Generic.IReadOnlyDictionary<object,object>
    // System.Collections.Generic.IReadOnlyList<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.IReadOnlyList<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Battle.Settlement.Logic.Contracts.MatchSettlementRow>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Business.Lobby.Loadout.Logic.Contracts.LoadoutPreset>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutCategoryViewItem>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutWeaponCardViewItem>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Business.Lobby.Rooms.Logic.Contracts.LobbyMapOption>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.IReadOnlyList<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.IReadOnlyList<LiteProtocol.Diagnostics.DiagEvent>
    // System.Collections.Generic.IReadOnlyList<LiteSim.Combat.Config.CombatConfigDigest.Entry>
    // System.Collections.Generic.IReadOnlyList<int>
    // System.Collections.Generic.IReadOnlyList<object>
    // System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,double>
    // System.Collections.Generic.KeyValuePair<System.ValueTuple<int,int>,object>
    // System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.KeyValuePair<System.ValueTuple<long,byte,byte>,LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.KeyValuePair<int,LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.KeyValuePair<int,int>
    // System.Collections.Generic.KeyValuePair<int,object>
    // System.Collections.Generic.KeyValuePair<object,LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.KeyValuePair<object,object>
    // System.Collections.Generic.LinkedList.Enumerator<int>
    // System.Collections.Generic.LinkedList<int>
    // System.Collections.Generic.LinkedListNode<int>
    // System.Collections.Generic.List.Enumerator<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.List.Enumerator<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.List.Enumerator<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.List.Enumerator<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.List.Enumerator<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.List.Enumerator<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.List.Enumerator<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.List.Enumerator<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.List.Enumerator<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.List.Enumerator<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.List.Enumerator<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.List.Enumerator<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<int,int>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<object,object>>
    // System.Collections.Generic.List.Enumerator<UnityEngine.Color>
    // System.Collections.Generic.List.Enumerator<UnityEngine.Vector2>
    // System.Collections.Generic.List.Enumerator<UnityEngine.Vector3>
    // System.Collections.Generic.List.Enumerator<int>
    // System.Collections.Generic.List.Enumerator<long>
    // System.Collections.Generic.List.Enumerator<object>
    // System.Collections.Generic.List.Enumerator<uint>
    // System.Collections.Generic.List<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.List<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.List<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.List<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.List<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.List<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.List<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.List<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.List<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.List<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.List<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.List<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.List<System.ValueTuple<int,int>>
    // System.Collections.Generic.List<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.List<System.ValueTuple<object,object>>
    // System.Collections.Generic.List<UnityEngine.Color>
    // System.Collections.Generic.List<UnityEngine.Vector2>
    // System.Collections.Generic.List<UnityEngine.Vector3>
    // System.Collections.Generic.List<int>
    // System.Collections.Generic.List<long>
    // System.Collections.Generic.List<object>
    // System.Collections.Generic.List<uint>
    // System.Collections.Generic.ObjectComparer<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.Generic.ObjectComparer<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Collections.Generic.ObjectComparer<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.Generic.ObjectComparer<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.Generic.ObjectComparer<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.Generic.ObjectComparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.Generic.ObjectComparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.ObjectComparer<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.Generic.ObjectComparer<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.Generic.ObjectComparer<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.Generic.ObjectComparer<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.Generic.ObjectComparer<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.Generic.ObjectComparer<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,byte>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,int>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<int,int>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Color>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Vector2>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Vector3>
    // System.Collections.Generic.ObjectComparer<byte>
    // System.Collections.Generic.ObjectComparer<float>
    // System.Collections.Generic.ObjectComparer<int>
    // System.Collections.Generic.ObjectComparer<long>
    // System.Collections.Generic.ObjectComparer<object>
    // System.Collections.Generic.ObjectComparer<uint>
    // System.Collections.Generic.ObjectEqualityComparer<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Collections.Generic.ObjectEqualityComparer<LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.BattleDamageNumberDriver.Active>
    // System.Collections.Generic.ObjectEqualityComparer<LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberAggregator.Entry>
    // System.Collections.Generic.ObjectEqualityComparer<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.Generic.ObjectEqualityComparer<LiteGame.Battle.Hud.Presentation.Crosshair.CrosshairFeel>
    // System.Collections.Generic.ObjectEqualityComparer<LiteGame.HotFramework.Vfx.VfxDef>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,byte>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,int>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<int,int>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<long,byte,byte>>
    // System.Collections.Generic.ObjectEqualityComparer<byte>
    // System.Collections.Generic.ObjectEqualityComparer<double>
    // System.Collections.Generic.ObjectEqualityComparer<float>
    // System.Collections.Generic.ObjectEqualityComparer<int>
    // System.Collections.Generic.ObjectEqualityComparer<long>
    // System.Collections.Generic.ObjectEqualityComparer<object>
    // System.Collections.Generic.ObjectEqualityComparer<uint>
    // System.Collections.Generic.Queue.Enumerator<LiteGame.Battle.Combat.Feedback.Logic.PublicCombatFeed.FireEntry>
    // System.Collections.Generic.Queue.Enumerator<LiteGame.Battle.Combat.Feedback.Logic.PublicCombatFeed.HitEntry>
    // System.Collections.Generic.Queue.Enumerator<LiteGame.Battle.Combat.Feedback.Logic.PublicCombatFeed.KillEntry>
    // System.Collections.Generic.Queue.Enumerator<object>
    // System.Collections.Generic.Queue<LiteGame.Battle.Combat.Feedback.Logic.PublicCombatFeed.FireEntry>
    // System.Collections.Generic.Queue<LiteGame.Battle.Combat.Feedback.Logic.PublicCombatFeed.HitEntry>
    // System.Collections.Generic.Queue<LiteGame.Battle.Combat.Feedback.Logic.PublicCombatFeed.KillEntry>
    // System.Collections.Generic.Queue<object>
    // System.Collections.Generic.Stack.Enumerator<object>
    // System.Collections.Generic.Stack<object>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Collections.ObjectModel.ReadOnlyCollection<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<int,int>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<long,byte,byte>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<object,object>>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.Color>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.Vector2>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.Vector3>
    // System.Collections.ObjectModel.ReadOnlyCollection<int>
    // System.Collections.ObjectModel.ReadOnlyCollection<long>
    // System.Collections.ObjectModel.ReadOnlyCollection<object>
    // System.Collections.ObjectModel.ReadOnlyCollection<uint>
    // System.Comparison<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Comparison<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Comparison<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Comparison<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Comparison<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Comparison<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Comparison<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Comparison<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Comparison<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Comparison<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Comparison<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Comparison<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Comparison<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Comparison<System.ValueTuple<int,int>>
    // System.Comparison<System.ValueTuple<long,byte,byte>>
    // System.Comparison<System.ValueTuple<object,object>>
    // System.Comparison<UnityEngine.Color>
    // System.Comparison<UnityEngine.Vector2>
    // System.Comparison<UnityEngine.Vector3>
    // System.Comparison<int>
    // System.Comparison<long>
    // System.Comparison<object>
    // System.Comparison<uint>
    // System.Func<Cysharp.Threading.Tasks.UniTask<byte>>
    // System.Func<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Func<LiteGame.App.Contracts.BattleLifecycle.LocalBattleRequest,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Func<LiteGame.Battle.Combat.Feedback.Presentation.BattleStrategyProfile>
    // System.Func<LiteGame.Battle.Session.Online.Logic.Transport.MatchTransport>
    // System.Func<LiteGame.Battle.Settlement.Ranking.Logic.BattleRankPolicy>
    // System.Func<LiteNet.Quality.NetworkQuality>
    // System.Func<LiteSim.Combat.Config.CombatConfig,LiteSim.Combat.Config.CombatConfig>
    // System.Func<LiteSim.World.EntityState,object>
    // System.Func<System.Nullable<LiteMath.SimVector3>>
    // System.Func<System.Nullable<UnityEngine.Vector3>>
    // System.Func<System.Nullable<byte>>
    // System.Func<System.Nullable<int>>
    // System.Func<System.Nullable<object>>
    // System.Func<System.Threading.CancellationToken,Cysharp.Threading.Tasks.UniTask<byte>>
    // System.Func<System.Threading.CancellationToken,Cysharp.Threading.Tasks.UniTask<object>>
    // System.Func<System.Threading.CancellationToken,Cysharp.Threading.Tasks.UniTask>
    // System.Func<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Func<System.ValueTuple<byte,byte>>
    // System.Func<System.ValueTuple<byte,int>>
    // System.Func<System.ValueTuple<byte,object>>
    // System.Func<System.ValueTuple<object,uint,object>>
    // System.Func<UnityEngine.Rect>
    // System.Func<UnityEngine.Vector2>
    // System.Func<byte,LiteGame.Battle.Session.Online.Logic.Transport.MatchTransport>
    // System.Func<byte,byte>
    // System.Func<byte,object,object>
    // System.Func<byte,object>
    // System.Func<byte>
    // System.Func<float,float>
    // System.Func<float,object>
    // System.Func<float>
    // System.Func<int,Cysharp.Threading.Tasks.UniTask<object>>
    // System.Func<int,Cysharp.Threading.Tasks.UniTask>
    // System.Func<int,byte>
    // System.Func<int,int>
    // System.Func<int,object>
    // System.Func<int>
    // System.Func<long,int,int>
    // System.Func<long>
    // System.Func<object,Cysharp.Threading.Tasks.UniTask>
    // System.Func<object,LiteFramework.Services.Command.CommandResult>
    // System.Func<object,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Func<object,System.Threading.CancellationToken,Cysharp.Threading.Tasks.UniTask<object>>
    // System.Func<object,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Func<object,System.ValueTuple<byte,byte>>
    // System.Func<object,System.ValueTuple<byte,int>>
    // System.Func<object,System.ValueTuple<byte,object>>
    // System.Func<object,System.ValueTuple<object,object>>
    // System.Func<object,byte>
    // System.Func<object,int>
    // System.Func<object,object,object>
    // System.Func<object,object>
    // System.Func<object>
    // System.Func<uint>
    // System.IEquatable<object>
    // System.Nullable<LiteGame.App.Contracts.BattleLifecycle.LocalBattleRequest>
    // System.Nullable<LiteGame.Battle.Combat.Feedback.Presentation.BattleStrategyProfile>
    // System.Nullable<LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers.DamageNumberMotionProfile>
    // System.Nullable<LiteGame.Battle.Combat.Input.Logic.InputBlocker.BlockerKey>
    // System.Nullable<LiteGame.HotFramework.UI.Feedback.FeedbackService.LoadingScope>
    // System.Nullable<LiteMath.SimVector3>
    // System.Nullable<LiteSim.Combat.Config.CombatConfig>
    // System.Nullable<LiteSim.Match.MatchRules>
    // System.Nullable<LiteSim.Movement.MovementConfig>
    // System.Nullable<System.TimeSpan>
    // System.Nullable<UnityEngine.Vector3>
    // System.Nullable<byte>
    // System.Nullable<float>
    // System.Nullable<int>
    // System.Nullable<object>
    // System.Predicate<LiteFramework.Core.Diagnostics.DiagnosticsTextFile>
    // System.Predicate<LiteGame.App.Contracts.Loadout.WeaponCategoryInfo>
    // System.Predicate<LiteGame.App.Contracts.Loadout.WeaponDisplayInfo>
    // System.Predicate<LiteGame.Battle.Combat.Weapons.Presentation.Fx.BattleTracerDriver.TracerBolt>
    // System.Predicate<LiteGame.Battle.Combat.Weapons.Presentation.WeaponCategorySpec>
    // System.Predicate<LiteGame.Battle.Combat.Weapons.Presentation.WeaponVisualSpec>
    // System.Predicate<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.CategoryTabEntry>
    // System.Predicate<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.WeaponCardEntry>
    // System.Predicate<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>
    // System.Predicate<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>
    // System.Predicate<LiteGame.Business.Settings.Preferences.Logic.DisplayResolution>
    // System.Predicate<LiteSync.Diagnostics.WorldDiff.Difference>
    // System.Predicate<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Predicate<System.ValueTuple<int,int>>
    // System.Predicate<System.ValueTuple<long,byte,byte>>
    // System.Predicate<System.ValueTuple<object,object>>
    // System.Predicate<UnityEngine.Color>
    // System.Predicate<UnityEngine.InputSystem.InputControlScheme>
    // System.Predicate<UnityEngine.Vector2>
    // System.Predicate<UnityEngine.Vector3>
    // System.Predicate<int>
    // System.Predicate<long>
    // System.Predicate<object>
    // System.Predicate<uint>
    // System.ReadOnlySpan.Enumerator<LiteSim.Input.SimInputFrame>
    // System.ReadOnlySpan.Enumerator<byte>
    // System.ReadOnlySpan.Enumerator<int>
    // System.ReadOnlySpan.Enumerator<object>
    // System.ReadOnlySpan<LiteSim.Input.SimInputFrame>
    // System.ReadOnlySpan<byte>
    // System.ReadOnlySpan<int>
    // System.ReadOnlySpan<object>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,byte>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,int>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<byte>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<int>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<object>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,byte>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,int>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<byte>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<int>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<object>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,byte>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,int>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<byte>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<int>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<object>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,byte>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,int>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<byte>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<int>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<object>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,byte>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,int>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<byte>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<int>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<object>
    // System.Runtime.CompilerServices.TaskAwaiter<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,byte>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,int>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.TaskAwaiter<byte>
    // System.Runtime.CompilerServices.TaskAwaiter<int>
    // System.Runtime.CompilerServices.TaskAwaiter<object>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,byte>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,int>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<byte>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<int>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<object>
    // System.Span.Enumerator<LiteSim.Input.SimInputFrame>
    // System.Span.Enumerator<byte>
    // System.Span.Enumerator<int>
    // System.Span.Enumerator<object>
    // System.Span<LiteSim.Input.SimInputFrame>
    // System.Span<byte>
    // System.Span<int>
    // System.Span<object>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<byte>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<int>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<object>
    // System.Threading.Tasks.Sources.IValueTaskSource<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.Sources.IValueTaskSource<byte>
    // System.Threading.Tasks.Sources.IValueTaskSource<int>
    // System.Threading.Tasks.Sources.IValueTaskSource<object>
    // System.Threading.Tasks.Task<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.Task<byte>
    // System.Threading.Tasks.Task<int>
    // System.Threading.Tasks.Task<object>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<byte>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<int>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<object>
    // System.Threading.Tasks.TaskFactory<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.TaskFactory<byte>
    // System.Threading.Tasks.TaskFactory<int>
    // System.Threading.Tasks.TaskFactory<object>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<byte>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<int>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<object>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<byte>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<int>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<object>
    // System.Threading.Tasks.ValueTask<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,byte>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,int>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ValueTask<byte>
    // System.Threading.Tasks.ValueTask<int>
    // System.Threading.Tasks.ValueTask<object>
    // System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>
    // System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,byte>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,int>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,byte>>
    // System.ValueTuple<byte,System.ValueTuple<byte,int>>
    // System.ValueTuple<byte,System.ValueTuple<byte,object>>
    // System.ValueTuple<byte,byte>
    // System.ValueTuple<byte,int>
    // System.ValueTuple<byte,object>
    // System.ValueTuple<float,float,float>
    // System.ValueTuple<int,int>
    // System.ValueTuple<int,object>
    // System.ValueTuple<long,byte,byte>
    // System.ValueTuple<object,object>
    // System.ValueTuple<object,uint,object>
    // UnityEngine.Animations.Rigging.AnimationJobBinder<UnityEngine.Animations.Rigging.TwoBoneIKConstraintJob,UnityEngine.Animations.Rigging.TwoBoneIKConstraintData>
    // UnityEngine.Animations.Rigging.RigConstraint<UnityEngine.Animations.Rigging.TwoBoneIKConstraintJob,UnityEngine.Animations.Rigging.TwoBoneIKConstraintData,object>
    // UnityEngine.Events.InvokableCall<UnityEngine.Vector2>
    // UnityEngine.Events.InvokableCall<byte>
    // UnityEngine.Events.InvokableCall<float>
    // UnityEngine.Events.InvokableCall<int>
    // UnityEngine.Events.InvokableCall<object>
    // UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene,int>
    // UnityEngine.Events.UnityAction<UnityEngine.Vector2>
    // UnityEngine.Events.UnityAction<byte>
    // UnityEngine.Events.UnityAction<float>
    // UnityEngine.Events.UnityAction<int>
    // UnityEngine.Events.UnityAction<object>
    // UnityEngine.Events.UnityEvent<UnityEngine.Vector2>
    // UnityEngine.Events.UnityEvent<byte>
    // UnityEngine.Events.UnityEvent<float>
    // UnityEngine.Events.UnityEvent<int>
    // UnityEngine.Events.UnityEvent<object>
    // UnityEngine.InputSystem.InputBindingComposite<UnityEngine.Vector2>
    // UnityEngine.InputSystem.InputControl<UnityEngine.Vector2>
    // UnityEngine.InputSystem.InputProcessor<UnityEngine.Vector2>
    // UnityEngine.InputSystem.Utilities.InlinedArray<object>
    // UnityEngine.InputSystem.Utilities.ReadOnlyArray.Enumerator<UnityEngine.InputSystem.InputControlScheme>
    // UnityEngine.InputSystem.Utilities.ReadOnlyArray<UnityEngine.InputSystem.InputControlScheme>
    // }}

    public void RefMethods()
    {
        // object Cinemachine.CinemachineVirtualCamera.GetCinemachineComponent<object>()
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Boot.GameApp.<ShutdownAsync>d__69>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Boot.GameApp.<ShutdownAsync>d__69&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Boot.GameApp.<StartAsync>d__67>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Boot.GameApp.<StartAsync>d__67&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Boot.Steps.LoadConfigStep.<ExecuteAsync>d__6>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Boot.Steps.LoadConfigStep.<ExecuteAsync>d__6&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Boot.Steps.OpenLandingStep.<ExecuteAsync>d__6>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Boot.Steps.OpenLandingStep.<ExecuteAsync>d__6&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Boot.Steps.PrepareContentStep.<ExecuteAsync>d__8>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Boot.Steps.PrepareContentStep.<ExecuteAsync>d__8&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.BattleFlowController.<RecoverAndReleaseAsync>d__31>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.BattleFlowController.<RecoverAndReleaseAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadAsync>d__9>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadAsync>d__9&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadOwnedSceneAsync>d__10>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadOwnedSceneAsync>d__10&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.BattleSceneGroup.<UnloadAsync>d__11>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.BattleSceneGroup.<UnloadAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.LocalBattleFlow.<RunAsync>d__15>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.LocalBattleFlow.<RunAsync>d__15&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.ProcedureBattle.<ActivateBattleViewAsync>d__32>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.ProcedureBattle.<ActivateBattleViewAsync>d__32&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.ProcedureBattle.<RunLocalAsync>d__30>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.ProcedureBattle.<RunLocalAsync>d__30&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.App.Flow.Stages.StageSignal.<Wait>d__0<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.App.Flow.Stages.StageSignal.<Wait>d__0<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<LoadAsync>d__70>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<LoadAsync>d__70&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.HotFramework.UI.Anim.TransitionSequenceHelper.<WaitAsync>d__1>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.HotFramework.UI.Anim.TransitionSequenceHelper.<WaitAsync>d__1&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseFormAsync>d__38>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseFormAsync>d__38&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseLoadingAsync>d__37>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseLoadingAsync>d__37&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmExitAsync>d__30>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmExitAsync>d__30&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmResetAsync>d__29>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmResetAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseThroughUiAsync>d__36>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseThroughUiAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.HotFramework.UI.Feedback.UIBubble.<HideAfterAsync>d__3>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.HotFramework.UI.Feedback.UIBubble.<HideAfterAsync>d__3&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<int>,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31>(Cysharp.Threading.Tasks.UniTask.Awaiter<int>&,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Audio.AmbientMusicService.<LoadDefaultPresetAsync>d__17>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Audio.AmbientMusicService.<LoadDefaultPresetAsync>d__17&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Boot.Steps.PrepareContentStep.<BindSpriteAtlasesAsync>d__9>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Boot.Steps.PrepareContentStep.<BindSpriteAtlasesAsync>d__9&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Config.ConfigService.<LoadAsync>d__27>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Config.ConfigService.<LoadAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Flow.Stages.ProcedureError.<RunAsyncCore>d__3>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Flow.Stages.ProcedureError.<RunAsyncCore>d__3&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.UI.PageFlow.<OpenLandingAsync>d__8>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.UI.PageFlow.<OpenLandingAsync>d__8&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.UI.PageFlow.<RestoreLocalBattlePagesAsync>d__10>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.UI.PageFlow.<RestoreLocalBattlePagesAsync>d__10&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.UI.UIRuntime.<LoadDefaultAudioPresetAsync>d__28>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.UI.UIRuntime.<LoadDefaultAudioPresetAsync>d__28&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<BindIconAsync>d__59>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<BindIconAsync>d__59&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAudioClipsAsync>d__83>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAudioClipsAsync>d__83&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireBodyGlowMaterialAsync>d__79>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireBodyGlowMaterialAsync>d__79&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberAsync>d__80>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberAsync>d__80&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberMaterialsAsync>d__81>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberMaterialsAsync>d__81&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireEntityPrefabAsync>d__76>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireEntityPrefabAsync>d__76&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireHudAsync>d__78>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireHudAsync>d__78&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireLaserSightAsync>d__77>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireLaserSightAsync>d__77&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireWeaponAssetsAsync>d__82>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireWeaponAssetsAsync>d__82&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Account.Login.Presentation.LoginPresenter.<LoginAsync>d__8>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Account.Login.Presentation.LoginPresenter.<LoginAsync>d__8&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<EquipAsync>d__22>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<EquipAsync>d__22&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<RefreshFromServerAsync>d__20>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<RefreshFromServerAsync>d__20&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<SetActiveAsync>d__21>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<SetActiveAsync>d__21&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Loadout.Presentation.LobbyWeaponPresenter.<LoadAndAttachAsync>d__18>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Loadout.Presentation.LobbyWeaponPresenter.<LoadAndAttachAsync>d__18&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Loadout.Presentation.Page_LoadoutView.<LoadCardIconAsync>d__72>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Loadout.Presentation.Page_LoadoutView.<LoadCardIconAsync>d__72&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Records.Presentation.RecordsPresenter.<LoadAsync>d__5>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Records.Presentation.RecordsPresenter.<LoadAsync>d__5&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CancelMatchmakingAsync>d__49>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CancelMatchmakingAsync>d__49&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CreateRoomAsync>d__46>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CreateRoomAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnqueueQuickMatchAsync>d__48>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnqueueQuickMatchAsync>d__48&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnterAsync>d__44>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnterAsync>d__44&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<PollMatchmakingAsync>d__51>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<PollMatchmakingAsync>d__51&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<RefreshRoomsAsync>d__42>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<RefreshRoomsAsync>d__42&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<LeaveRoomAsync>d__16>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<LeaveRoomAsync>d__16&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<PollRoomAsync>d__14>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<PollRoomAsync>d__14&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<RequestStartMatchAsync>d__18>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<RequestStartMatchAsync>d__18&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.HotFramework.UI.Feedback.FeedbackService.<PushToastAsync>d__54>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<PushToastAsync>d__54&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.HotFramework.Vfx.VfxService.<LoadAndMaterializeAsync>d__44>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.HotFramework.Vfx.VfxService.<LoadAndMaterializeAsync>d__44&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.YieldAwaitable.Awaiter,LiteGame.HotFramework.Audio.AudioService.<FadeAsync>d__46>(Cysharp.Threading.Tasks.YieldAwaitable.Awaiter&,LiteGame.HotFramework.Audio.AudioService.<FadeAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Flow.Battle.BattleFlowController.<EnterCoreAsync>d__26>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Flow.Battle.BattleFlowController.<EnterCoreAsync>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.SwitchToMainThreadAwaitable.Awaiter,LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23>(Cysharp.Threading.Tasks.SwitchToMainThreadAwaitable.Awaiter&,LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.HotFramework.UI.Runtime.UIService.<CloseCoreAsync>d__65>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.HotFramework.UI.Runtime.UIService.<CloseCoreAsync>d__65&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.Flow.Battle.RoomFlowOperation.<WaitLeaveAsync>d__96>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.Flow.Battle.RoomFlowOperation.<WaitLeaveAsync>d__96&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.Flow.Recovery.AccountReentry.<ReturnToLoginAsync>d__9>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.Flow.Recovery.AccountReentry.<ReturnToLoginAsync>d__9&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.Flow.Recovery.AppRecoveryActions.<ClearContentCacheAsync>d__5>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.Flow.Recovery.AppRecoveryActions.<ClearContentCacheAsync>d__5&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.UI.PageFlow.<BattleBack>d__26>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.UI.PageFlow.<BattleBack>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.Battle.Session.Online.Logic.BattleSession.<WaitStartedOrEndedAsync>d__40>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.Battle.Session.Online.Logic.BattleSession.<WaitStartedOrEndedAsync>d__40&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.HotFramework.UI.Runtime.UIService.<<BackAsync>b__58_0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.HotFramework.UI.Runtime.UIService.<<BackAsync>b__58_0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<System.Runtime.CompilerServices.TaskAwaiter,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51>(System.Runtime.CompilerServices.TaskAwaiter&,LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64>(Cysharp.Threading.Tasks.UniTask.Awaiter&,LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17>(Cysharp.Threading.Tasks.UniTask.Awaiter<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>&,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.App.Flow.Battle.ProcedureBattle.<ShowCleanupFailureAsync>d__36>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.App.Flow.Battle.ProcedureBattle.<ShowCleanupFailureAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>,LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>&,LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Boot.Steps.LoadConfigStep.<LoadConfigBytesAsync>d__7>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Boot.Steps.LoadConfigStep.<LoadConfigBytesAsync>d__7&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__LoadAtlasAsync|0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__LoadAtlasAsync|0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponIconAsync>d__12>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponIconAsync>d__12&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponPrefabAsync>d__11>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponPrefabAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Config.Projections.WeaponCatalogService.<TryAcquireSpriteAsync>d__13>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Config.Projections.WeaponCatalogService.<TryAcquireSpriteAsync>d__13&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.UI.UIRuntime.<LoadPrefabLeaseAsync>d__31>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.UI.UIRuntime.<LoadPrefabLeaseAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<TryAcquireSpriteAsync>d__60>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<TryAcquireSpriteAsync>d__60&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAsync>d__74<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAsync>d__74<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireGripCatalogAsync>d__39>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireGripCatalogAsync>d__39&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireRootMotionAsync>d__38>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireRootMotionAsync>d__38&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Account.Login.Logic.AccountService.<ExecuteAuthorizedAsync>d__22<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Account.Login.Logic.AccountService.<ExecuteAuthorizedAsync>d__22<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Account.Login.Logic.AccountService.<GuestLoginAsync>d__21>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Account.Login.Logic.AccountService.<GuestLoginAsync>d__21&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendOnceAsync>d__7<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendOnceAsync>d__7<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Account.Login.Logic.MetaLoginService.<GuestLoginAsync>d__11>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Account.Login.Logic.MetaLoginService.<GuestLoginAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<CommitChangeAsync>d__26>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<CommitChangeAsync>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<RefreshAsync>d__23>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<RefreshAsync>d__23&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Records.Logic.RecordsQueryService.<ListRecordsAsync>d__3>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Records.Logic.RecordsQueryService.<ListRecordsAsync>d__3&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<CancelAsync>d__28>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<CancelAsync>d__28&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<EnqueueAsync>d__27>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<EnqueueAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<PollStatusAsync>d__29>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<PollStatusAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyMetaClient.<RequestJoinTicketAsync>d__4>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyMetaClient.<RequestJoinTicketAsync>d__4&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<CreateRoomAsync>d__16>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<CreateRoomAsync>d__16&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<LeaveRoomAsync>d__20>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<LeaveRoomAsync>d__20&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<ListRoomsAsync>d__14>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<ListRoomsAsync>d__14&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<RefreshRoomAsync>d__19>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<RefreshRoomAsync>d__19&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<StartRoomAsync>d__21>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<StartRoomAsync>d__21&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<System.Runtime.CompilerServices.TaskAwaiter,LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>>(System.Runtime.CompilerServices.TaskAwaiter&,LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Audio.AmbientMusicService.<LoadDefaultPresetAsync>d__17>(LiteGame.App.Audio.AmbientMusicService.<LoadDefaultPresetAsync>d__17&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Boot.GameApp.<ShutdownAsync>d__69>(LiteGame.App.Boot.GameApp.<ShutdownAsync>d__69&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Boot.GameApp.<StartAsync>d__67>(LiteGame.App.Boot.GameApp.<StartAsync>d__67&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Boot.Steps.LoadConfigStep.<ExecuteAsync>d__6>(LiteGame.App.Boot.Steps.LoadConfigStep.<ExecuteAsync>d__6&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Boot.Steps.OpenLandingStep.<ExecuteAsync>d__6>(LiteGame.App.Boot.Steps.OpenLandingStep.<ExecuteAsync>d__6&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Boot.Steps.PrepareContentStep.<BindSpriteAtlasesAsync>d__9>(LiteGame.App.Boot.Steps.PrepareContentStep.<BindSpriteAtlasesAsync>d__9&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Boot.Steps.PrepareContentStep.<ExecuteAsync>d__8>(LiteGame.App.Boot.Steps.PrepareContentStep.<ExecuteAsync>d__8&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Config.ConfigService.<LoadAsync>d__27>(LiteGame.App.Config.ConfigService.<LoadAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.BattleFlowController.<RecoverAndReleaseAsync>d__31>(LiteGame.App.Flow.Battle.BattleFlowController.<RecoverAndReleaseAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadAsync>d__9>(LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadAsync>d__9&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadOwnedSceneAsync>d__10>(LiteGame.App.Flow.Battle.BattleSceneGroup.<LoadOwnedSceneAsync>d__10&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.BattleSceneGroup.<UnloadAsync>d__11>(LiteGame.App.Flow.Battle.BattleSceneGroup.<UnloadAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.LocalBattleFlow.<RunAsync>d__15>(LiteGame.App.Flow.Battle.LocalBattleFlow.<RunAsync>d__15&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.ProcedureBattle.<ActivateBattleViewAsync>d__32>(LiteGame.App.Flow.Battle.ProcedureBattle.<ActivateBattleViewAsync>d__32&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.ProcedureBattle.<RunLocalAsync>d__30>(LiteGame.App.Flow.Battle.ProcedureBattle.<RunLocalAsync>d__30&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31>(LiteGame.App.Flow.Battle.ProcedureBattle.<RunOnlineAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4>(LiteGame.App.Flow.Recovery.RoomRecoveryFlow.<RecoverAsync>d__4&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Stages.ProcedureError.<RunAsyncCore>d__3>(LiteGame.App.Flow.Stages.ProcedureError.<RunAsyncCore>d__3&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.Flow.Stages.StageSignal.<Wait>d__0<object>>(LiteGame.App.Flow.Stages.StageSignal.<Wait>d__0<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.UI.PageFlow.<OpenLandingAsync>d__8>(LiteGame.App.UI.PageFlow.<OpenLandingAsync>d__8&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.UI.PageFlow.<RestoreLocalBattlePagesAsync>d__10>(LiteGame.App.UI.PageFlow.<RestoreLocalBattlePagesAsync>d__10&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.App.UI.UIRuntime.<LoadDefaultAudioPresetAsync>d__28>(LiteGame.App.UI.UIRuntime.<LoadDefaultAudioPresetAsync>d__28&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<BindIconAsync>d__59>(LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<BindIconAsync>d__59&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAudioClipsAsync>d__83>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAudioClipsAsync>d__83&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireBodyGlowMaterialAsync>d__79>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireBodyGlowMaterialAsync>d__79&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberAsync>d__80>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberAsync>d__80&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberMaterialsAsync>d__81>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireDamageNumberMaterialsAsync>d__81&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireEntityPrefabAsync>d__76>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireEntityPrefabAsync>d__76&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireHudAsync>d__78>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireHudAsync>d__78&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireLaserSightAsync>d__77>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireLaserSightAsync>d__77&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireWeaponAssetsAsync>d__82>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireWeaponAssetsAsync>d__82&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<LoadAsync>d__70>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<LoadAsync>d__70&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<LoadAsync>d__37&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Account.Login.Presentation.LoginPresenter.<LoginAsync>d__8>(LiteGame.Business.Account.Login.Presentation.LoginPresenter.<LoginAsync>d__8&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<EquipAsync>d__22>(LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<EquipAsync>d__22&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<RefreshFromServerAsync>d__20>(LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<RefreshFromServerAsync>d__20&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<SetActiveAsync>d__21>(LiteGame.Business.Lobby.Loadout.Presentation.LoadoutPresenter.<SetActiveAsync>d__21&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Loadout.Presentation.LobbyWeaponPresenter.<LoadAndAttachAsync>d__18>(LiteGame.Business.Lobby.Loadout.Presentation.LobbyWeaponPresenter.<LoadAndAttachAsync>d__18&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Loadout.Presentation.Page_LoadoutView.<LoadCardIconAsync>d__72>(LiteGame.Business.Lobby.Loadout.Presentation.Page_LoadoutView.<LoadCardIconAsync>d__72&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Records.Presentation.RecordsPresenter.<LoadAsync>d__5>(LiteGame.Business.Lobby.Records.Presentation.RecordsPresenter.<LoadAsync>d__5&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CancelMatchmakingAsync>d__49>(LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CancelMatchmakingAsync>d__49&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CreateRoomAsync>d__46>(LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<CreateRoomAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnqueueQuickMatchAsync>d__48>(LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnqueueQuickMatchAsync>d__48&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnterAsync>d__44>(LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<EnterAsync>d__44&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<PollMatchmakingAsync>d__51>(LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<PollMatchmakingAsync>d__51&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<RefreshRoomsAsync>d__42>(LiteGame.Business.Lobby.Rooms.Presentation.LobbyPresenter.<RefreshRoomsAsync>d__42&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<LeaveRoomAsync>d__16>(LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<LeaveRoomAsync>d__16&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<PollRoomAsync>d__14>(LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<PollRoomAsync>d__14&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<RequestStartMatchAsync>d__18>(LiteGame.Business.Lobby.Rooms.Presentation.RoomPresenter.<RequestStartMatchAsync>d__18&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmExitAsync>d__30>(LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmExitAsync>d__30&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmResetAsync>d__29>(LiteGame.Business.Settings.Preferences.Presentation.SettingsPresenter.<ConfirmResetAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.Audio.AudioService.<FadeAsync>d__46>(LiteGame.HotFramework.Audio.AudioService.<FadeAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.UI.Anim.TransitionSequenceHelper.<WaitAsync>d__1>(LiteGame.HotFramework.UI.Anim.TransitionSequenceHelper.<WaitAsync>d__1&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseFormAsync>d__38>(LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseFormAsync>d__38&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseLoadingAsync>d__37>(LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseLoadingAsync>d__37&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseThroughUiAsync>d__36>(LiteGame.HotFramework.UI.Feedback.FeedbackService.<CloseThroughUiAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29>(LiteGame.HotFramework.UI.Feedback.FeedbackService.<OpenLoadingAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.UI.Feedback.FeedbackService.<PushToastAsync>d__54>(LiteGame.HotFramework.UI.Feedback.FeedbackService.<PushToastAsync>d__54&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.UI.Feedback.UIBubble.<HideAfterAsync>d__3>(LiteGame.HotFramework.UI.Feedback.UIBubble.<HideAfterAsync>d__3&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<LiteGame.HotFramework.Vfx.VfxService.<LoadAndMaterializeAsync>d__44>(LiteGame.HotFramework.Vfx.VfxService.<LoadAndMaterializeAsync>d__44&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<LiteGame.App.Contracts.BattleLifecycle.BattleLaunchResult>.Start<LiteGame.App.Flow.Battle.BattleFlowController.<EnterCoreAsync>d__26>(LiteGame.App.Flow.Battle.BattleFlowController.<EnterCoreAsync>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23>(LiteGame.App.Flow.Battle.BattleFlowController.<WaitLeaveTerminalAsync>d__23&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.App.Flow.Battle.RoomFlowOperation.<WaitLeaveAsync>d__96>(LiteGame.App.Flow.Battle.RoomFlowOperation.<WaitLeaveAsync>d__96&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.App.Flow.Recovery.AccountReentry.<ReturnToLoginAsync>d__9>(LiteGame.App.Flow.Recovery.AccountReentry.<ReturnToLoginAsync>d__9&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.App.Flow.Recovery.AppRecoveryActions.<ClearContentCacheAsync>d__5>(LiteGame.App.Flow.Recovery.AppRecoveryActions.<ClearContentCacheAsync>d__5&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.App.UI.PageFlow.<BattleBack>d__26>(LiteGame.App.UI.PageFlow.<BattleBack>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.Battle.Session.Online.Logic.BattleSession.<WaitStartedOrEndedAsync>d__40>(LiteGame.Battle.Session.Online.Logic.BattleSession.<WaitStartedOrEndedAsync>d__40&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51>(LiteGame.HotFramework.UI.Feedback.FeedbackService.<ShowDialogAsync>d__51&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.HotFramework.UI.Runtime.UIService.<<BackAsync>b__58_0>d>(LiteGame.HotFramework.UI.Runtime.UIService.<<BackAsync>b__58_0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.HotFramework.UI.Runtime.UIService.<CloseCoreAsync>d__65>(LiteGame.HotFramework.UI.Runtime.UIService.<CloseCoreAsync>d__65&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<byte>.Start<LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<byte>>(LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<byte>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<int>.Start<LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<int>>(LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<int>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.Boot.Steps.LoadConfigStep.<LoadConfigBytesAsync>d__7>(LiteGame.App.Boot.Steps.LoadConfigStep.<LoadConfigBytesAsync>d__7&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__LoadAtlasAsync|0>d>(LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__LoadAtlasAsync|0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponIconAsync>d__12>(LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponIconAsync>d__12&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponPrefabAsync>d__11>(LiteGame.App.Config.Projections.WeaponCatalogService.<LoadWeaponPrefabAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.Config.Projections.WeaponCatalogService.<TryAcquireSpriteAsync>d__13>(LiteGame.App.Config.Projections.WeaponCatalogService.<TryAcquireSpriteAsync>d__13&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.Flow.Battle.ProcedureBattle.<ShowCleanupFailureAsync>d__36>(LiteGame.App.Flow.Battle.ProcedureBattle.<ShowCleanupFailureAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<object>>(LiteGame.App.Flow.Stages.StageSignal.<WaitValue>d__1<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.App.UI.UIRuntime.<LoadPrefabLeaseAsync>d__31>(LiteGame.App.UI.UIRuntime.<LoadPrefabLeaseAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<TryAcquireSpriteAsync>d__60>(LiteGame.Battle.Hud.Presentation.Drivers.BattleLoadoutPanelDriver.<TryAcquireSpriteAsync>d__60&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAsync>d__74<object>>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewAssets.<AcquireAsync>d__74<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireGripCatalogAsync>d__39>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireGripCatalogAsync>d__39&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireRootMotionAsync>d__38>(LiteGame.Battle.World.View.Presentation.Assembly.BattleViewGroup.<AcquireRootMotionAsync>d__38&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Account.Login.Logic.AccountService.<ExecuteAuthorizedAsync>d__22<object>>(LiteGame.Business.Account.Login.Logic.AccountService.<ExecuteAuthorizedAsync>d__22<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Account.Login.Logic.AccountService.<GuestLoginAsync>d__21>(LiteGame.Business.Account.Login.Logic.AccountService.<GuestLoginAsync>d__21&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<byte>>(LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<byte>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>>(LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendAsync>d__5<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendOnceAsync>d__7<object>>(LiteGame.Business.Account.Login.Logic.Http.MetaHttpClient.<SendOnceAsync>d__7<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Account.Login.Logic.MetaLoginService.<GuestLoginAsync>d__11>(LiteGame.Business.Account.Login.Logic.MetaLoginService.<GuestLoginAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<CommitChangeAsync>d__26>(LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<CommitChangeAsync>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<RefreshAsync>d__23>(LiteGame.Business.Lobby.Loadout.Logic.LoadoutService.<RefreshAsync>d__23&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Records.Logic.RecordsQueryService.<ListRecordsAsync>d__3>(LiteGame.Business.Lobby.Records.Logic.RecordsQueryService.<ListRecordsAsync>d__3&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<CancelAsync>d__28>(LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<CancelAsync>d__28&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<EnqueueAsync>d__27>(LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<EnqueueAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<PollStatusAsync>d__29>(LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession.<PollStatusAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyMetaClient.<RequestJoinTicketAsync>d__4>(LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyMetaClient.<RequestJoinTicketAsync>d__4&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<CreateRoomAsync>d__16>(LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<CreateRoomAsync>d__16&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17>(LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<EnterRoomAsync>d__17&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<LeaveRoomAsync>d__20>(LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<LeaveRoomAsync>d__20&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<ListRoomsAsync>d__14>(LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<ListRoomsAsync>d__14&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<RefreshRoomAsync>d__19>(LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<RefreshRoomAsync>d__19&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<StartRoomAsync>d__21>(LiteGame.Business.Lobby.Rooms.Logic.LobbySession.<StartRoomAsync>d__21&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d>(LiteGame.HotFramework.UI.Runtime.UIService.<>c__DisplayClass57_0.<<ReplaceAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>>(LiteGame.HotFramework.UI.Runtime.UIService.<RunSerializedAsync>d__63<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64>(LiteGame.HotFramework.UI.Runtime.UIService.<ShowCoreAsync>d__64&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskVoidMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__ResolveDeferredAsync|2>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__ResolveDeferredAsync|2>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskVoidMethodBuilder.Start<Cysharp.Threading.Tasks.UniTaskExtensions.<ForgetCoreWithCatch>d__21<byte>>(Cysharp.Threading.Tasks.UniTaskExtensions.<ForgetCoreWithCatch>d__21<byte>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskVoidMethodBuilder.Start<Cysharp.Threading.Tasks.UniTaskExtensions.<ForgetCoreWithCatch>d__21<object>>(Cysharp.Threading.Tasks.UniTaskExtensions.<ForgetCoreWithCatch>d__21<object>&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskVoidMethodBuilder.Start<LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__ResolveDeferredAsync|2>d>(LiteGame.App.Boot.Steps.PrepareContentStep.<>c__DisplayClass9_0.<<BindSpriteAtlasesAsync>g__ResolveDeferredAsync|2>d&)
        // Cysharp.Threading.Tasks.Internal.StateTuple<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>> Cysharp.Threading.Tasks.Internal.StateTuple.Create<Cysharp.Threading.Tasks.UniTask.Awaiter<byte>>(Cysharp.Threading.Tasks.UniTask.Awaiter<byte>)
        // Cysharp.Threading.Tasks.Internal.StateTuple<Cysharp.Threading.Tasks.UniTask.Awaiter<object>> Cysharp.Threading.Tasks.Internal.StateTuple.Create<Cysharp.Threading.Tasks.UniTask.Awaiter<object>>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>)
        // Cysharp.Threading.Tasks.UniTask<byte> Cysharp.Threading.Tasks.UniTask.FromCanceled<byte>(System.Threading.CancellationToken)
        // Cysharp.Threading.Tasks.UniTask<object> Cysharp.Threading.Tasks.UniTask.FromCanceled<object>(System.Threading.CancellationToken)
        // Cysharp.Threading.Tasks.UniTask<byte> Cysharp.Threading.Tasks.UniTask.FromResult<byte>(byte)
        // Cysharp.Threading.Tasks.UniTask<object> Cysharp.Threading.Tasks.UniTask.FromResult<object>(object)
        // Cysharp.Threading.Tasks.UniTask<byte> Cysharp.Threading.Tasks.UniTaskExtensions.AttachExternalCancellation<byte>(Cysharp.Threading.Tasks.UniTask<byte>,System.Threading.CancellationToken)
        // Cysharp.Threading.Tasks.UniTask<object> Cysharp.Threading.Tasks.UniTaskExtensions.AttachExternalCancellation<object>(Cysharp.Threading.Tasks.UniTask<object>,System.Threading.CancellationToken)
        // System.Void Cysharp.Threading.Tasks.UniTaskExtensions.Forget<byte>(Cysharp.Threading.Tasks.UniTask<byte>)
        // System.Void Cysharp.Threading.Tasks.UniTaskExtensions.Forget<byte>(Cysharp.Threading.Tasks.UniTask<byte>,System.Action<System.Exception>,bool)
        // System.Void Cysharp.Threading.Tasks.UniTaskExtensions.Forget<object>(Cysharp.Threading.Tasks.UniTask<object>)
        // System.Void Cysharp.Threading.Tasks.UniTaskExtensions.Forget<object>(Cysharp.Threading.Tasks.UniTask<object>,System.Action<System.Exception>,bool)
        // Cysharp.Threading.Tasks.UniTaskVoid Cysharp.Threading.Tasks.UniTaskExtensions.ForgetCoreWithCatch<byte>(Cysharp.Threading.Tasks.UniTask<byte>,System.Action<System.Exception>,bool)
        // Cysharp.Threading.Tasks.UniTaskVoid Cysharp.Threading.Tasks.UniTaskExtensions.ForgetCoreWithCatch<object>(Cysharp.Threading.Tasks.UniTask<object>,System.Action<System.Exception>,bool)
        // DG.Tweening.Core.TweenerCore<UnityEngine.Color,UnityEngine.Color,DG.Tweening.Plugins.Options.ColorOptions> DG.Tweening.TweenSettingsExtensions.From<UnityEngine.Color,UnityEngine.Color,DG.Tweening.Plugins.Options.ColorOptions>(DG.Tweening.Core.TweenerCore<UnityEngine.Color,UnityEngine.Color,DG.Tweening.Plugins.Options.ColorOptions>,UnityEngine.Color,bool,bool)
        // DG.Tweening.Core.TweenerCore<UnityEngine.Vector2,UnityEngine.Vector2,DG.Tweening.Plugins.Options.VectorOptions> DG.Tweening.TweenSettingsExtensions.From<UnityEngine.Vector2,UnityEngine.Vector2,DG.Tweening.Plugins.Options.VectorOptions>(DG.Tweening.Core.TweenerCore<UnityEngine.Vector2,UnityEngine.Vector2,DG.Tweening.Plugins.Options.VectorOptions>,UnityEngine.Vector2,bool,bool)
        // DG.Tweening.Core.TweenerCore<UnityEngine.Vector3,UnityEngine.Vector3,DG.Tweening.Plugins.Options.VectorOptions> DG.Tweening.TweenSettingsExtensions.From<UnityEngine.Vector3,UnityEngine.Vector3,DG.Tweening.Plugins.Options.VectorOptions>(DG.Tweening.Core.TweenerCore<UnityEngine.Vector3,UnityEngine.Vector3,DG.Tweening.Plugins.Options.VectorOptions>,UnityEngine.Vector3,bool,bool)
        // DG.Tweening.Core.TweenerCore<float,float,DG.Tweening.Plugins.Options.FloatOptions> DG.Tweening.TweenSettingsExtensions.From<float,float,DG.Tweening.Plugins.Options.FloatOptions>(DG.Tweening.Core.TweenerCore<float,float,DG.Tweening.Plugins.Options.FloatOptions>,float,bool,bool)
        // object DG.Tweening.TweenSettingsExtensions.From<object>(object,bool)
        // object DG.Tweening.TweenSettingsExtensions.From<object>(object,bool,bool)
        // object DG.Tweening.TweenSettingsExtensions.OnComplete<object>(object,DG.Tweening.TweenCallback)
        // object DG.Tweening.TweenSettingsExtensions.OnKill<object>(object,DG.Tweening.TweenCallback)
        // object DG.Tweening.TweenSettingsExtensions.SetAutoKill<object>(object,bool)
        // object DG.Tweening.TweenSettingsExtensions.SetDelay<object>(object,float)
        // object DG.Tweening.TweenSettingsExtensions.SetEase<object>(object,DG.Tweening.Ease)
        // object DG.Tweening.TweenSettingsExtensions.SetLink<object>(object,UnityEngine.GameObject,DG.Tweening.LinkBehaviour)
        // object DG.Tweening.TweenSettingsExtensions.SetLoops<object>(object,int,DG.Tweening.LoopType)
        // object DG.Tweening.TweenSettingsExtensions.SetRelative<object>(object,bool)
        // object DG.Tweening.TweenSettingsExtensions.SetUpdate<object>(object,DG.Tweening.UpdateType,bool)
        // System.Void LiteFramework.Adapters.Unity.TaskObservation.ForgetLogged<byte>(Cysharp.Threading.Tasks.UniTask<byte>,string)
        // System.Void LiteFramework.Adapters.Unity.TaskObservation.ForgetLogged<object>(Cysharp.Threading.Tasks.UniTask<object>,string)
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Core.Event.EventBusExtensions.SubscribeSignal<LiteGame.Battle.Combat.Feedback.Presentation.BattleScopeStateSignal>(LiteFramework.Core.Event.IEventBus,LiteFramework.Core.Scope.SubscriptionBag,LiteFramework.Core.Event.SignalHandler<LiteGame.Battle.Combat.Feedback.Presentation.BattleScopeStateSignal>)
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Core.Event.EventBusExtensions.SubscribeSignal<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>(LiteFramework.Core.Event.IEventBus,LiteFramework.Core.Scope.SubscriptionBag,LiteFramework.Core.Event.SignalHandler<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>)
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Core.Event.EventBusExtensions.SubscribeSignal<LiteSim.Combat.Events.FrameEvent>(LiteFramework.Core.Event.IEventBus,LiteFramework.Core.Scope.SubscriptionBag,LiteFramework.Core.Event.SignalHandler<LiteSim.Combat.Events.FrameEvent>)
        // System.Void LiteFramework.Core.Event.IEventBus.PublishSignal<LiteGame.Battle.Combat.Feedback.Presentation.BattleScopeStateSignal>(LiteGame.Battle.Combat.Feedback.Presentation.BattleScopeStateSignal& modreq(System.Runtime.InteropServices.InAttribute))
        // System.Void LiteFramework.Core.Event.IEventBus.PublishSignal<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>(LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext& modreq(System.Runtime.InteropServices.InAttribute))
        // System.Void LiteFramework.Core.Event.IEventBus.PublishSignal<LiteSim.Combat.Events.FrameEvent>(LiteSim.Combat.Events.FrameEvent& modreq(System.Runtime.InteropServices.InAttribute))
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Core.Event.IEventBus.SubscribeSignal<LiteGame.Battle.Combat.Feedback.Presentation.BattleScopeStateSignal>(LiteFramework.Core.Event.SignalHandler<LiteGame.Battle.Combat.Feedback.Presentation.BattleScopeStateSignal>)
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Core.Event.IEventBus.SubscribeSignal<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>(LiteFramework.Core.Event.SignalHandler<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>)
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Core.Event.IEventBus.SubscribeSignal<LiteSim.Combat.Events.FrameEvent>(LiteFramework.Core.Event.SignalHandler<LiteSim.Combat.Events.FrameEvent>)
        // object LiteFramework.Core.Scope.ClientScope.Register<object>(object)
        // string LiteFramework.Core.Serialization.IJsonCodec.Serialize<object>(object)
        // System.IDisposable LiteFramework.Services.Command.CommandBus.Register<object>(LiteFramework.Services.Command.ICommandHandler<object>,LiteFramework.Services.Command.CommandOptions)
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Services.Presentation.PresentationComponentBase.SubscribeSignal<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>(LiteFramework.Core.Event.SignalHandler<LiteGame.Battle.Combat.Feedback.Presentation.HitFeedbackContext>)
        // LiteFramework.Core.Event.IEventSubscription LiteFramework.Services.Presentation.PresentationComponentBase.SubscribeSignal<LiteSim.Combat.Events.FrameEvent>(LiteFramework.Core.Event.SignalHandler<LiteSim.Combat.Events.FrameEvent>)
        // string Luban.StringUtil.CollectionToString<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.ObjectModel.ReadOnlyCollection<object> System.Array.AsReadOnly<object>(object[])
        // LiteGame.App.Audio.MapAmbienceOverride[] System.Array.Empty<LiteGame.App.Audio.MapAmbienceOverride>()
        // LiteGame.Battle.Combat.Weapons.Presentation.ArchetypeReloadAudio[] System.Array.Empty<LiteGame.Battle.Combat.Weapons.Presentation.ArchetypeReloadAudio>()
        // LiteGame.Battle.Combat.Weapons.Presentation.ReloadAudioCue[] System.Array.Empty<LiteGame.Battle.Combat.Weapons.Presentation.ReloadAudioCue>()
        // LiteGame.Battle.Settlement.Logic.Contracts.MatchSettlementRow[] System.Array.Empty<LiteGame.Battle.Settlement.Logic.Contracts.MatchSettlementRow>()
        // LiteGame.Battle.Settlement.Presentation.ResultPageData.Row[] System.Array.Empty<LiteGame.Battle.Settlement.Presentation.ResultPageData.Row>()
        // LiteGame.Business.Lobby.Loadout.Presentation.LoadoutCategoryViewItem[] System.Array.Empty<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutCategoryViewItem>()
        // LiteGame.Business.Lobby.Loadout.Presentation.LoadoutWeaponCardViewItem[] System.Array.Empty<LiteGame.Business.Lobby.Loadout.Presentation.LoadoutWeaponCardViewItem>()
        // LiteGame.Business.Lobby.Rooms.Logic.Contracts.LobbyMapOption[] System.Array.Empty<LiteGame.Business.Lobby.Rooms.Logic.Contracts.LobbyMapOption>()
        // LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat[] System.Array.Empty<LiteGame.Business.Lobby.Rooms.Logic.Contracts.RoomWaitingSeat>()
        // object[] System.Array.Empty<object>()
        // int System.Array.FindIndex<object>(object[],System.Predicate<object>)
        // int System.Array.FindIndex<object>(object[],int,int,System.Predicate<object>)
        // int System.Array.IndexOf<int>(int[],int)
        // int System.Array.IndexOf<object>(object[],object)
        // int System.Array.IndexOfImpl<int>(int[],int,int,int)
        // int System.Array.IndexOfImpl<object>(object[],object,int,int)
        // System.Void System.Array.Resize<byte>(byte[]&,int)
        // System.Span<byte> System.MemoryExtensions.AsSpan<byte>(byte[])
        // System.Span<byte> System.MemoryExtensions.AsSpan<byte>(byte[],int,int)
        // System.Threading.Volatile.VolatileObject& System.Runtime.CompilerServices.Unsafe.As<object,System.Threading.Volatile.VolatileObject>(object&)
        // object& System.Runtime.CompilerServices.Unsafe.As<object,object>(object&)
        // System.Void* System.Runtime.CompilerServices.Unsafe.AsPointer<object>(object&)
        // System.Void* Unity.Collections.LowLevel.Unsafe.UnsafeUtility.AddressOf<UnityEngine.Vector2>(UnityEngine.Vector2&)
        // int Unity.Collections.LowLevel.Unsafe.UnsafeUtility.SizeOf<UnityEngine.Vector2>()
        // object UnityEngine.Component.GetComponent<object>()
        // object UnityEngine.Component.GetComponentInChildren<object>(bool)
        // object UnityEngine.Component.GetComponentInParent<object>()
        // object[] UnityEngine.Component.GetComponentsInChildren<object>(bool)
        // bool UnityEngine.Component.TryGetComponent<object>(object&)
        // object UnityEngine.GameObject.AddComponent<object>()
        // object UnityEngine.GameObject.GetComponent<object>()
        // object UnityEngine.GameObject.GetComponentInChildren<object>(bool)
        // object[] UnityEngine.GameObject.GetComponentsInChildren<object>(bool)
        // bool UnityEngine.GameObject.TryGetComponent<object>(object&)
        // UnityEngine.Vector2 UnityEngine.InputSystem.InputAction.ReadValue<UnityEngine.Vector2>()
        // UnityEngine.Vector2 UnityEngine.InputSystem.InputActionState.ApplyProcessors<UnityEngine.Vector2>(int,UnityEngine.Vector2,UnityEngine.InputSystem.InputControl<UnityEngine.Vector2>)
        // UnityEngine.Vector2 UnityEngine.InputSystem.InputActionState.ReadValue<UnityEngine.Vector2>(int,int,bool)
        // object[] UnityEngine.Object.FindObjectsByType<object>(UnityEngine.FindObjectsInactive,UnityEngine.FindObjectsSortMode)
        // object UnityEngine.Object.Instantiate<object>(object)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Transform)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Transform,bool)
        // object[] UnityEngine.Resources.ConvertObjects<object>(UnityEngine.Object[])
        // string string.Join<object>(string,System.Collections.Generic.IEnumerable<object>)
        // string string.JoinCore<object>(System.Char*,int,System.Collections.Generic.IEnumerable<object>)
    }
}
