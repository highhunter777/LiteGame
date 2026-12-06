namespace LiteGame.App.Contracts
{
    /// <summary>
    /// 产品运行时资源加载键单源（按域分组；值均为 YooAsset location 完整工程路径）。
    /// 仅收口静态已知资产与目录前缀；表驱动路径归 Luban（TbMap / TbWeapon），AOT 与 HotFramework 各自独立。
    /// </summary>
    public static class AssetKeys
    {
        public static class Scenes
        {
            public const string BattleRig = "Assets/Scenes/BattleRig.unity";
        }

        public static class RuntimeData
        {
            public const string RootMotion = "Assets/GameData/Config/runtime/rootmotion.bytes";
            public const string WeaponGrip = "Assets/GameData/Config/runtime/grip.bytes";
        }

        public static class UI
        {
            public const string SharedDialog = "Assets/ShareResource/UI/Screens/Tmp_Dialog.prefab";
            public const string SharedLoading = "Assets/ShareResource/UI/Screens/Tmp_Loading.prefab";
            public const string SharedToast = "Assets/ShareResource/UI/Screens/Tmp_Toast.prefab";

            public const string PageLogin = "Assets/LiteGame/Business/Account/Login/Content/Page_Login.prefab";
            public const string PageLobby = "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Lobby.prefab";
            public const string PageRoom = "Assets/LiteGame/Business/Lobby/Rooms/Content/Page_Room.prefab";
            public const string PageResult = "Assets/LiteGame/Battle/Settlement/Content/Page_Result.prefab";
            public const string PageSettings = "Assets/LiteGame/Business/Settings/Preferences/Content/Page_Settings.prefab";
            public const string PageRecords = "Assets/LiteGame/Business/Lobby/Records/Content/Page_Records.prefab";
            public const string PageLoadout = "Assets/LiteGame/Business/Lobby/Loadout/Content/Page_Loadout.prefab";
            public const string PageOffline = "Assets/LiteGame/Battle/ShootingRange/Content/Page_Offline.prefab";

            public const string HudBattle = "Assets/LiteGame/Battle/Content/Hud/Hud_Battle.prefab";
            public const string HudLoadoutPanel = "Assets/LiteGame/Battle/Content/Hud/Hud_LoadoutPanel.prefab";
            public const string HudShootingRangePanel = "Assets/LiteGame/Battle/Content/Hud/Hud_ShootingRangePanel.prefab";

            public const string WeaponIconDir = "Assets/ShareResource/UI/Icons/Weapons/Gun";
        }

        public static class Battle
        {
            public const string DefaultEntityPrefab = "Assets/LiteGame/Battle/Content/Characters/Player(Rifle).prefab";
            public const string WeaponsContentDir = "Assets/LiteGame/Battle/Content/Weapons";

            public const string FxRoot = "Assets/LiteGame/Battle/Content/FX/";
            public const string LaserSightPrefab = FxRoot + "fx_lazer_sight.prefab";
            public const string DamageNumberPrefab = FxRoot + "fx_damage_number.prefab";
            public const string BodyGlowMaterial = FxRoot + "fx_bodyglow.mat";
            public const string DamageNumberMatCaused = FxRoot + "fx_damage_number_caused.mat";
            public const string DamageNumberMatCausedCrit = FxRoot + "fx_damage_number_caused_crit.mat";
            public const string DamageNumberMatReceived = FxRoot + "fx_damage_number_received.mat";
            public const string DamageNumberMatReceivedCrit = FxRoot + "fx_damage_number_received_crit.mat";
        }

        public static class Characters
        {
            private const string Root = "Assets/LiteGame/Battle/Content/Characters/";

            public const string AnimatorController = Root + "CombatGirls.controller";
            public const string ShotgunOverride = Root + "CombatGirls_Shotgun.overrideController";
            public const string MeleeOverride = Root + "CombatGirls_Melee.overrideController";
            public const string PistolOverride = Root + "CombatGirls_Pistol.overrideController";
            public const string UpperBodyMask = Root + "ReloadUpper.mask";
            public const string EquipArmsMask = Root + "EquipArms.mask";
            public const string ClipsRoot = Root + "Fbx";
            public const string AvatarModel = Root + "Fbx/Model/Humanoid_F.fbx";
        }

        public static class Audio
        {
            public const string AmbientMusicPreset = "Assets/ShareResource/Sound/DefaultAmbientMusicPreset.asset";
            public const string CharacterMovementPreset = "Assets/ShareResource/Sound/Character/DefaultCharacterMovementAudioPreset.asset";
            public const string WeaponReloadPreset = "Assets/ShareResource/Sound/Weapon/Reload/DefaultWeaponReloadAudioPreset.asset";

            public const string FireSfxDir = "Assets/ShareResource/Sound/Weapon/Fire";
            public const string EquipSfxDir = "Assets/ShareResource/Sound/Weapon/Mechanical";

            public const string DefaultFireClip = FireSfxDir + "/sfx_gun_fire_rifle_01.wav";
            public const string DefaultHitClip = "Assets/ShareResource/Sound/Impact/Hit/sfx_hit_marker_01.wav";
            public const string DefaultCritClip = "Assets/ShareResource/Sound/Impact/Hit/sfx_hit_crit_01.wav";
            public const string DefaultDeathClip = "Assets/ShareResource/Sound/Character/Vocal/sfx_char_death_01.wav";
        }
    }
}
