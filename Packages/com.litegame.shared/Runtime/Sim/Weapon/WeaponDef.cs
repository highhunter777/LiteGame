using LiteSim.Pipeline;
namespace LiteSim.Weapon
{
    /// <summary>武器定义（表驱——《游戏业务系统总设计》§5.2 tb_weapon 的 Sim 侧投影；纯 primitives）。</summary>
    public readonly struct WeaponDef
    {
        public readonly int Id;
        /// <summary>单发伤害（爆头 ×2 在命中判定处应用；±浮动走装载实例的 DamageSpread）。</summary>
        public readonly int Damage;
        public readonly int Rpm;
        public readonly int MagazineSize;
        public readonly int ReserveAmmo;
        /// <summary>备弹上限（tb_weapon <c>max_reserve_ammo</c>；0 = 无限）。装填只把备弹补到本上限
        /// （<see cref="ReserveAmmo"/> 是**初始值**、非上限）——P3 局内背包接弹药补给时按它封顶。</summary>
        public readonly int MaxReserveAmmo;
        public readonly int ReloadFrames;
        public readonly float Range;
        /// <summary>散布（度）＝**瞄准态最大偏转角**（腰射 = 表值 × <see cref="CombatConfigPort.HipSpreadFactor"/>）；
        /// 偏转几何单源 <see cref="SimSpread"/>，随机消费在 <see cref="ShootingSystem"/>（每弹丸 2 笔）。</summary>
        public readonly float Spread;
        /// <summary>单次击发弹丸数（霰弹枪 &gt;1；步枪 =1）。</summary>
        public readonly int Pellets;
        public readonly int SwitchFrames;
        /// <summary>击发节拍（帧，@TickRate）：<c>ceil(TickRate × 60 / rpm)</c>——整数帧，禁浮点倒计时。
        /// （rpm = 发/分 ⇒ 每发间隔 = 60/rpm 秒 ⇒ ×TickRate 帧；480rpm @60Hz ⇒ 8 帧。）</summary>
        public readonly int FireIntervalFrames;

        /// <summary>自动击发（按住连发）；false = 半自动（按住只发一发——击发沿门
        /// <see cref="EntityState.SemiFireArmed"/>：松开帧重臂、击发消费即解除、冷却内按压同样消费）。</summary>
        public readonly bool Automatic;

        /// <summary>栓动大狙：开火后强制退出瞄准/开镜，并在拉栓节拍冷却期间禁止重新开镜连射。</summary>
        public readonly bool BoltAction;

        /// <summary>近战武器（无弹药/不换弹；左键轻挥连击、右键重击突刺，持刀移速小幅加成）。</summary>
        public readonly bool IsMelee;

        /// <summary>归属武器槽（0=主武器，1=副武器，2=近战；权威选枪按此校验槽位合法性）。</summary>
        public readonly int Slot;

        /// <summary>伤害衰减起始距离 (m；0 = 不衰减)。</summary>
        public readonly float FalloffStart;

        /// <summary>伤害衰减终点距离 (m；&lt;= FalloffStart = 不衰减)。</summary>
        public readonly float FalloffEnd;

        /// <summary>满衰减最低伤害比例（0..1）。</summary>
        public readonly float MinDamageRatio;

        /// <summary>持枪常态移速倍率（基于 <c>CombatConfig.MoveSpeed</c>）。</summary>
        public readonly float MoveSpeedScale;

        /// <summary>瞄准/开火态移速倍率（基于 <c>CombatConfig.AimMoveSpeed</c>）。</summary>
        public readonly float AimMoveSpeedScale;

        /// <summary>开火降速驻留窗（帧@60Hz；0 = 回落 <c>CombatConfig.FireStanceFrames</c>）。</summary>
        public readonly int FireStanceFrames;

        /// <summary>爆头伤害倍率。</summary>
        public readonly float HeadMult;

        /// <summary>四肢命中伤害倍率。</summary>
        public readonly float LimbMult;

        /// <summary>独立腰射最大散布角（度；&lt;= 0 时回落 <c>Spread * HipSpreadFactor</c>）。</summary>
        public readonly float HipSpread;

        /// <summary>静止瞄准首发散布角（度；0 = 必中）。</summary>
        public readonly float FirstShotSpread;

        /// <summary>静止腰射保底散布角（度；0 = 静止腰射首发必中）。</summary>
        public readonly float HipMinSpread;

        /// <summary>移动底噪占最大散布比重（0..1；0 = 回落默认 0.45）。</summary>
        public readonly float MoveSpreadWeight;

        /// <summary>每发连射热度增量（0..255；0 = 回落默认 56）。</summary>
        public readonly int BloomPerShot;

        /// <summary>每逻辑帧热度回正量（0..255；0 = 回落默认 7）。</summary>
        public readonly int BloomDecayPerFrame;

        /// <summary>霰弹中心收束弹丸数（0..Pellets）。</summary>
        public readonly int PelletCenterCount;

        /// <summary>中心收束弹丸散布缩放比（0..1]）。</summary>
        public readonly float PelletCenterSpreadRatio;

        /// <summary>逐发装填模式（true = 单发装填且可被开火打断；false = 整匣装填）。</summary>
        public readonly bool ShellReload;

        /// <summary>开镜过渡帧数（帧@60Hz；0 = 瞬时开镜）。</summary>
        public readonly int AdsFrames;

        public WeaponDef(int id, int damage, int rpm, int magazineSize, int reserveAmmo, int maxReserveAmmo,
            int reloadFrames, float range, float spread, int pellets, int switchFrames, bool automatic,
            bool boltAction = false, bool isMelee = false, int slot = 0,
            float falloffStart = 0f, float falloffEnd = 0f, float minDamageRatio = 1f,
            float moveSpeedScale = 1f, float aimMoveSpeedScale = 1f, int fireStanceFrames = 0,
            float headMult = 2f, float limbMult = 1f,
            float hipSpread = 0f, float firstShotSpread = 0f, float hipMinSpread = 0f,
            float moveSpreadWeight = 0f, int bloomPerShot = 0, int bloomDecayPerFrame = 0,
            int pelletCenterCount = 0, float pelletCenterSpreadRatio = 0.35f, bool shellReload = false,
            int adsFrames = 0)
        {
            Id = id;
            Damage = damage;
            Rpm = rpm;
            MagazineSize = magazineSize;
            ReserveAmmo = reserveAmmo;
            MaxReserveAmmo = maxReserveAmmo;
            ReloadFrames = reloadFrames;
            Range = range;
            Spread = spread;
            Pellets = pellets;
            SwitchFrames = switchFrames;
            FireIntervalFrames = (SimConstants.TickRate * 60 + rpm - 1) / rpm;   // ceil(TickRate×60/rpm)：480rpm @60Hz → 8 帧
            Automatic = automatic;
            BoltAction = boltAction;
            IsMelee = isMelee;
            Slot = slot;
            FalloffStart = falloffStart;
            FalloffEnd = falloffEnd;
            MinDamageRatio = minDamageRatio;
            MoveSpeedScale = moveSpeedScale;
            AimMoveSpeedScale = aimMoveSpeedScale;
            FireStanceFrames = fireStanceFrames;
            HeadMult = headMult;
            LimbMult = limbMult;
            HipSpread = hipSpread;
            FirstShotSpread = firstShotSpread;
            HipMinSpread = hipMinSpread;
            MoveSpreadWeight = moveSpreadWeight;
            BloomPerShot = bloomPerShot;
            BloomDecayPerFrame = bloomDecayPerFrame;
            PelletCenterCount = pelletCenterCount;
            PelletCenterSpreadRatio = pelletCenterSpreadRatio;
            ShellReload = shellReload;
            AdsFrames = adsFrames;
        }

        /// <summary>计算当前开镜过渡进度（[0,1]；AdsFrames &lt;= 0 时恒为 1）。</summary>
        public float ResolveAdsProgress(byte remainingFrames)
        {
            if (AdsFrames <= 0 || remainingFrames == 0) return 1f;
            if (remainingFrames >= AdsFrames) return 0f;
            return (float)(AdsFrames - remainingFrames) / AdsFrames;
        }

        /// <summary>解析开火驻留窗帧数（优先武器定制值，0 回落全局表值，钳入 byte）。</summary>
        public byte ResolveFireStanceFrames(int fallbackFrames)
        {
            int frames = FireStanceFrames > 0 ? FireStanceFrames : fallbackFrames;
            if (frames < 1) return 1;
            return frames > byte.MaxValue ? byte.MaxValue : (byte)frames;
        }
    }

    /// <summary>
    /// 武器常量与读口（技术债 #1 家族收尾——静态可变装载面已拆除）。
    /// </summary>
    public static class WeaponCatalogPort
    {
        /// <summary>默认步枪 id（懒装备与兜底用——**编译期常量，机制可读**）。</summary>
        public const int DefaultRifleId = 0;

        /// <summary>击发模式表值：自动（按住连发——节拍门内逐发消费）。</summary>
        public const string FireModeAuto = "auto";

        /// <summary>击发模式表值：半自动（按住只发一发——扳机松开重臂，<see cref="WeaponDef.Automatic"/> = false）。
        /// 合法集即 <see cref="FireModeAuto"/>/<see cref="FireModeSemi"/>——装载链据此映射 bool，越界值 fail-fast 拒装载。</summary>
        public const string FireModeSemi = "semi";

        /// <summary>装填模式表值：整匣装填。</summary>
        public const string ReloadModeMag = "mag";

        /// <summary>装填模式表值：逐发装填（可被开火/切枪打断）。</summary>
        public const string ReloadModeShell = "shell";

        /// <summary>近战武器种类表值（<c>tb_weapon.archetype</c>）。</summary>
        public const string ArchetypeMelee = "melee";

        /// <summary>内置默认步枪定义（= tb_weapon.xlsx 步枪行；未装载兜底，L1 守卫卡漂移。**不可变常量面**）。</summary>
        public static readonly WeaponDef DefaultRifle =
            new WeaponDef(id: 0, damage: 16, rpm: 480, magazineSize: 30, reserveAmmo: 90, maxReserveAmmo: 90,
                reloadFrames: 132, range: 100f, spread: 1.2f, pellets: 1, switchFrames: 30, automatic: true,
                falloffStart: 35f, falloffEnd: 70f, minDamageRatio: 0.75f,
                moveSpeedScale: 0.96f, aimMoveSpeedScale: 1f, fireStanceFrames: 36,
                headMult: 2f, limbMult: 0.85f,
                hipSpread: 4.8f, firstShotSpread: 0f, hipMinSpread: 0f,
                moveSpreadWeight: 0.4f, bloomPerShot: 48, bloomDecayPerFrame: 8,
                pelletCenterCount: 0, pelletCenterSpreadRatio: 0.35f, shellReload: false, adsFrames: 15);

        /// <summary>双端共用的武器表行合法性校验（返回 null 表示合法）。</summary>
        public static string ValidateRowValues(
            int id, string fireMode, int slot, int pellets, int reserveAmmo, int maxReserveAmmo,
            float falloffStart, float falloffEnd, float minDamageRatio,
            float moveSpeedScale, float aimMoveSpeedScale, int fireStanceFrames,
            float headMult, float limbMult, float hipSpread, float firstShotSpread, float hipMinSpread,
            float moveSpreadWeight, int bloomPerShot, int bloomDecayPerFrame,
            int pelletCenterCount, float pelletCenterSpreadRatio, string reloadMode, int scopeMaxZoom,
            int adsFrames = 0)
        {
            if (!string.Equals(fireMode, FireModeAuto, System.StringComparison.Ordinal)
                && !string.Equals(fireMode, FireModeSemi, System.StringComparison.Ordinal))
                return $"tbweapon id={id} 非法 fire_mode：'{fireMode}'（合法集 auto/semi）";
            if (slot < 0 || slot >= SimConstants.WeaponSlotsPerEntity)
                return $"tbweapon id={id} slot 越界：{slot}（槽数 {SimConstants.WeaponSlotsPerEntity}）";
            if (pellets < 1)
                return $"tbweapon id={id} pellets 非法：{pellets}（≥1——零弹丸＝哑枪，错表必两端分叉）";
            if (maxReserveAmmo != 0 && maxReserveAmmo < reserveAmmo)
                return $"tbweapon id={id} max_reserve_ammo 非法：{maxReserveAmmo}（0=无限；否则 ≥ reserve_ammo {reserveAmmo}）";
            if (!Finite(falloffStart) || falloffStart < 0f || !Finite(falloffEnd) || falloffEnd < 0f)
                return $"tbweapon id={id} falloff_start/end 必须为非负有限数值";
            if (falloffEnd > 0f && falloffEnd < falloffStart)
                return $"tbweapon id={id} falloff_end={falloffEnd} 小于 falloff_start={falloffStart}";
            if (!Finite(minDamageRatio) || minDamageRatio <= 0f || minDamageRatio > 1f)
                return $"tbweapon id={id} min_damage_ratio={minDamageRatio} 必须落在 (0,1]";
            if (!Finite(moveSpeedScale) || moveSpeedScale <= 0f || !Finite(aimMoveSpeedScale) || aimMoveSpeedScale < 0f)
                return $"tbweapon id={id} move_speed_scale/aim_move_speed_scale 非法";
            if (fireStanceFrames < 0 || fireStanceFrames > byte.MaxValue)
                return $"tbweapon id={id} fire_stance_frames={fireStanceFrames} 必须落在 0..255";
            if (!Finite(headMult) || headMult < 0f || !Finite(limbMult) || limbMult < 0f)
                return $"tbweapon id={id} head_mult/limb_mult 必须为非负有限数值";
            if (!Finite(hipSpread) || hipSpread < 0f || !Finite(firstShotSpread) || firstShotSpread < 0f
                || !Finite(hipMinSpread) || hipMinSpread < 0f)
                return $"tbweapon id={id} hip_spread/first_shot_spread/hip_min_spread 必须为非负有限数值";
            if (!Finite(moveSpreadWeight) || moveSpreadWeight < 0f || moveSpreadWeight > 1f)
                return $"tbweapon id={id} move_spread_weight={moveSpreadWeight} 必须落在 [0,1]";
            if (bloomPerShot < 0 || bloomPerShot > 255 || bloomDecayPerFrame < 0 || bloomDecayPerFrame > 255)
                return $"tbweapon id={id} bloom_per_shot/bloom_decay_per_frame 必须落在 0..255";
            if (pelletCenterCount < 0 || pelletCenterCount > pellets)
                return $"tbweapon id={id} pellet_center_count={pelletCenterCount} 必须落在 0..{pellets}";
            if (!Finite(pelletCenterSpreadRatio) || pelletCenterSpreadRatio <= 0f || pelletCenterSpreadRatio > 1f)
                return $"tbweapon id={id} pellet_center_spread_ratio={pelletCenterSpreadRatio} 必须落在 (0,1]";
            if (!string.Equals(reloadMode, ReloadModeMag, System.StringComparison.Ordinal)
                && !string.Equals(reloadMode, ReloadModeShell, System.StringComparison.Ordinal))
                return $"tbweapon id={id} 非法 reload_mode：'{reloadMode}'（合法集 mag/shell）";
            if (scopeMaxZoom != 0 && scopeMaxZoom != 2 && scopeMaxZoom != 4 && scopeMaxZoom != 8)
                return $"tbweapon id={id} scope_max_zoom 非法：{scopeMaxZoom}（合法集 0/2/4/8）";
            if (adsFrames < 0 || adsFrames > byte.MaxValue)
                return $"tbweapon id={id} ads_frames={adsFrames} 必须落在 0..255";
            return null;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static WeaponCatalog _loaded = WeaponCatalog.Default;

        /// <summary>发布装载表（**客户端单世界读口**的原子替换；服务端**不经本槽**——
        /// 装载产物经 `HostAssembly.Inputs` 显式传入）。</summary>
        public static void Publish(WeaponCatalog table) { _loaded = table; }

        /// <summary>当前装载表（表现/工具读口；**机制消费禁读**——经 <see cref="WeaponCatalog"/> 参数接收）。</summary>
        public static WeaponCatalog Loaded => _loaded;

        /// <summary>默认步枪定义（表现面/工具读口；未在册回落内置默认，同值）。</summary>
        public static WeaponDef Default => _loaded.TryGet(DefaultRifleId, out WeaponDef d) ? d : DefaultRifle;

    }
}
