using LiteSim.Action;
using LiteSim.Input;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteSim.Weapon
{
    /// <summary>
    /// 武器系统（《游戏业务系统总设计》§4.2 顺序：Input → Movement → **Weapon** → Shooting； 本系统在 ShootingSystem 之前跑）。
    /// </summary>
    public static class WeaponSystem
    {
        /// <summary><paramref name="rules"/> = 本局测试规则（null = 无规则——无限子弹关闭）。</summary>
        public static void Run(WorldState s, SimInputFrame[] inputs, WeaponCatalog table, MatchTestRules rules = null)
        {
            int frame = s.Frame;

            // ① 懒装备（先于输入/换弹——本帧装备、本帧即可开火，省一帧延迟）
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((s.AliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;
                ref EntityState e = ref s.Entities[i];
                if (e.Hp <= 0) continue;                                  // 尸体不装备
                ref WeaponState w = ref s.Weapons[i * SimConstants.WeaponSlotsPerEntity];
                if (w.State != WeaponPhase.Unequipped) continue;      // 已装备形态不动（含换弹/切枪中） // lint-allow R3（枚举判等，非浮点精度比较）
                EquipDefault(ref e, ref s.Internals[i], in s.Loadouts[i], ref w, table);
            }

            // ② 到帧推进（全槽位——与输入无关，整数帧确定性）：换弹转移弹药回 Ready；切枪解除锁定回 Ready
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((s.AliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;
                int wi = i * SimConstants.WeaponSlotsPerEntity;
                for (int wSlot = 0; wSlot < SimConstants.WeaponSlotsPerEntity; wSlot++, wi++)
                {
                    ref WeaponState w = ref s.Weapons[wi];
                    if (w.State == WeaponPhase.Reloading)                // lint-allow R3（枚举判等，非浮点精度比较）
                    {
                        if (frame < w.ReloadEndFrame) continue;
                        if (CompleteReload(ref w, table, frame))
                            ClearActionSummary(s, i);                        // 换弹结束：清理公共动作摘要（远端换弹表现载体）
                    }
                    else if (w.State == WeaponPhase.Switching)          // lint-allow R3（枚举判等，非浮点精度比较）
                    {
                        if (frame < w.EquipEndFrame) continue;
                        CompleteSwitch(ref w);
                        ClearActionSummaryIf(s, i, ActionIds.SwitchWeapon);  // 切枪完成：清理公共切枪摘要
                    }
                }

                // 近战挥刀动作窗到期自动清理公共动作摘要
                ref ActionState act = ref s.Actions[i * SimConstants.ActionSlotsPerEntity];
                if (ActionIds.IsMeleeAttack(act.ActionId)
                    && IsEquipped(s, i, table, out WeaponDef curDef, out int curWi)
                    && (!curDef.IsMelee || frame >= s.Weapons[curWi].NextFireFrame))
                {
                    ClearActionSummary(s, i);
                }
            }

            // ③ 离散输入（同帧重复请求自然被 State 条件吸收）
            for (int i = 0; i < inputs.Length; i++)
            {
                if (!s.TryResolve(inputs[i].EntityId, out int slot)) continue;
                ref EntityState e = ref s.Entities[slot];
                uint buttons = inputs[i].Buttons;

                // 局内选枪（死亡等待期也允许预选，复活自动生效；热身期不限时，正式期仅复活后 LoadoutWindowFrames 内允许）
                if ((buttons & SimInputFrame.ButtonSelectLoadout) != 0u)
                    TrySelectLoadout(s, slot, inputs[i].SelectedWeaponSlot, inputs[i].SelectedWeaponDefId, table, frame);

                if (e.Hp <= 0) continue;
                if ((e.Flags & EntityFlags.Climbing) != 0u) continue;

                // 切枪（先于换弹——切枪打断换弹，换弹请求随之落在切枪后的新选中槽上）
                if ((buttons & SimInputFrame.ButtonSwitchWeapon) != 0u)
                    TryStartSwitch(s, slot, inputs[i].SelectedWeaponSlot, table, frame);

                // 换弹
                if ((buttons & SimInputFrame.ButtonReload) != 0u
                    && IsEquipped(s, slot, table, out WeaponDef def, out int wi))
                {
                    ref WeaponState w = ref s.Weapons[wi];
                    if (TryStartReload(ref w, in def, frame))
                        SetActionSummary(s, slot, frame);                 // 换弹开始：写公共动作摘要（远端换弹表现载体）
                }

                // 半自动重臂：未按住开火的帧武装扳机（"松开重臂"——击发沿由 TryConsumeShot 消费）；
                // 持近战武器时用 bit 1 (0x02) 独立武装右键重击沿（禁止长按右键连续重击）。
                bool isMeleeEquipped = IsEquipped(s, slot, table, out WeaponDef armedDef, out _) && armedDef.IsMelee;
                ref EntityInternalState st = ref s.Internals[slot];
                if (isMeleeEquipped)
                {
                    if ((buttons & SimInputFrame.ButtonFire) == 0u) st.SemiFireArmed |= 1;
                    if ((buttons & SimInputFrame.ButtonAim) == 0u) st.SemiFireArmed |= 2;
                }
                else
                {
                    if ((buttons & SimInputFrame.ButtonFire) == 0u) st.SemiFireArmed = 1;
                }
            }

            // ④ 栓动大狙拉栓冷却期间强制退出瞄准态（阻止按住/点按开镜连射）
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if ((s.AliveBitmap[i >> 5] & (1u << (i & 31))) == 0u) continue;
                if ((s.Entities[i].Flags & EntityFlags.Aiming) == 0u) continue;
                if (IsEquipped(s, i, table, out WeaponDef activeDef, out int activeWi)
                    && activeDef.BoltAction && frame < s.Weapons[activeWi].NextFireFrame)
                {
                    s.Entities[i].Flags &= ~EntityFlags.Aiming;
                }
            }
        }

        /// <summary>当前对局是否处于不限时自由配装态（单人靶场无时长/击杀上限、未托管或热身期）。</summary>
        private static bool IsUnlimitedLoadoutMatch(WorldState s)
            => s.Match.Phase == MatchPhase.Unmanaged
               || s.Match.Phase == MatchPhase.Warmup
               || (s.Match.Phase == MatchPhase.Running && s.Match.DurationFrames == 0 && s.Match.KillLimit == 0); // lint-allow R3（整数阶段与零上限判等）

        /// <summary>该玩家当前是否处于允许局内选枪的权威窗口（Sim 与客户端 UI 共用单源判据）。</summary>
        public static bool CanChangeLoadout(WorldState s, int slotIndex)
        {
            if (s == null || slotIndex < 0 || slotIndex >= SimConstants.MaxEntities || !s.IsAlive(slotIndex)) return false;
            if (IsUnlimitedLoadoutMatch(s)) return true;
            if (s.Match.Phase != MatchPhase.Running) return false; // lint-allow R3（整数阶段）
            ref EntityState e = ref s.Entities[slotIndex];
            if (e.Hp <= 0) return true; // 死亡等待期可提前选装，复活自动生效
            return s.Match.LoadoutWindowFrames > 0 && s.Frame < e.LifeStartFrame + s.Match.LoadoutWindowFrames;
        }

        /// <summary>剩余选枪窗口帧数（0 = 不可换；-1 = 靶场/热身或死亡等待期不限时；正数 = 复活后剩余可换帧数）。</summary>
        public static int RemainingLoadoutFrames(WorldState s, int slotIndex)
        {
            if (!CanChangeLoadout(s, slotIndex)) return 0;
            if (IsUnlimitedLoadoutMatch(s)) return -1;
            ref EntityState e = ref s.Entities[slotIndex];
            if (e.Hp <= 0) return -1;
            int rem = e.LifeStartFrame + s.Match.LoadoutWindowFrames - s.Frame;
            return rem > 0 ? rem : 0;
        }

        private static void TrySelectLoadout(WorldState s, int slotIndex, int targetSlot, int weaponDefId, WeaponCatalog table, int frame)
        {
            if (targetSlot < 0 || targetSlot > 1) return; // 仅主武器(0)/副武器(1)可选，近战槽(2)固定
            if (!CanChangeLoadout(s, slotIndex)) return;
            if (!table.TryGet(weaponDefId, out WeaponDef def) || def.Slot != targetSlot) return; // lint-allow R3（整型槽位）

            ref EntityState e = ref s.Entities[slotIndex];
            s.Loadouts[slotIndex].SetWeaponId(targetSlot, def.Id);
            if (e.Hp <= 0) return;

            int wi = slotIndex * SimConstants.WeaponSlotsPerEntity + targetSlot;
            ref WeaponState w = ref s.Weapons[wi];
            w.WeaponDefId = def.Id;
            w.MagAmmo = def.MagazineSize;
            w.ReserveAmmo = def.ReserveAmmo;
            w.NextFireFrame = 0;
            w.ReloadEndFrame = 0;
            w.EquipEndFrame = 0;
            w.ShotSeq = 0;
            w.State = WeaponPhase.Ready;
            if (e.SelectedWeapon == targetSlot) // lint-allow R3（整型槽位）
            {
                e.ActiveWeaponDefId = def.Id;
                s.Internals[slotIndex].SemiFireArmed = 1;
                ClearActionSummary(s, slotIndex);
            }
        }

        private static bool ResolveSlotWeapon(in EntityLoadoutState loadout, int targetSlot, WeaponCatalog table, out WeaponDef def)
        {
            if (loadout.TryGetWeaponId(targetSlot, out int chosenId)
                && table.TryGet(chosenId, out def) && def.Slot == targetSlot) // lint-allow R3（整型槽位）
                return true;
            if (table.TryGetSlotDefault(targetSlot, out int defaultId) && table.TryGet(defaultId, out def))
                return true;
            def = default;
            return false;
        }

        /// <summary>槽 0 默认武器满弹装备（懒装备单点；优先取本局记忆配装，否则走表槽位默认，防御性回落内置默认）。</summary>
        private static void EquipDefault(ref EntityState e, ref EntityInternalState st, in EntityLoadoutState loadout, ref WeaponState w, WeaponCatalog table)
        {
            if (!ResolveSlotWeapon(in loadout, 0, table, out WeaponDef def))
                def = WeaponCatalogPort.DefaultRifle;
            e.SelectedWeapon = 0;
            e.ActiveWeaponDefId = def.Id;
            w.WeaponDefId = def.Id;
            w.MagAmmo = def.MagazineSize;
            w.ReserveAmmo = def.ReserveAmmo;
            w.NextFireFrame = 0;
            w.ReloadEndFrame = 0;
            w.EquipEndFrame = 0;
            w.ShotSeq = 0;
            w.State = WeaponPhase.Ready;
            st.SemiFireArmed = 1;
        }

        /// <summary>本槽选中武器是否已装备（State ≠ Unequipped、槽位合法、表行在册）。</summary>
        public static bool IsEquipped(WorldState s, int slotIndex, WeaponCatalog table, out WeaponDef def, out int weaponIndex)
        {
            weaponIndex = -1;
            def = default;
            ref EntityState e = ref s.Entities[slotIndex];
            int sel = e.SelectedWeapon;
            if (sel < 0 || sel >= SimConstants.WeaponSlotsPerEntity) return false;
            int wi = slotIndex * SimConstants.WeaponSlotsPerEntity + sel;
            ref WeaponState w = ref s.Weapons[wi];
            if (w.State == WeaponPhase.Unequipped) return false;   // lint-allow R3（枚举判等，非浮点精度比较）
            if (!table.TryGet(w.WeaponDefId, out def)) return false;
            weaponIndex = wi;
            return true;
        }

        /// <summary>
        /// 近战挥砍消费（ShootingSystem 近战分支调用）：Ready ∧ 节拍到帧；无弹药限制。
        /// 左键交替触发 ComboA / ComboB（~0.63s），右键触发重击 ComboC（1.05s / 63帧，需松开重臂，禁止长按连发）。
        /// </summary>
        public static bool TryConsumeMelee(WorldState s, int slotIndex, int frame, WeaponCatalog table, bool heavy,
            out WeaponDef def, out int meleeActionId)
        {
            meleeActionId = ActionIds.None;
            if (!IsEquipped(s, slotIndex, table, out def, out int wi) || !def.IsMelee) return false;
            ref EntityInternalState st = ref s.Internals[slotIndex];
            ref WeaponState w = ref s.Weapons[wi];
            if (heavy)
            {
                if ((st.SemiFireArmed & 2) == 0) return false;             // 长按右键不连发，须松开重臂
                if (w.State != WeaponPhase.Ready) return false;       // lint-allow R3（枚举判等）
                if (frame < w.NextFireFrame) return false;
                st.SemiFireArmed = (byte)(st.SemiFireArmed & ~2);           // 消费本次右键重击沿
            }
            else
            {
                if (w.State != WeaponPhase.Ready) return false;       // lint-allow R3（枚举判等）
                if (frame < w.NextFireFrame) return false;
            }

            meleeActionId = heavy
                ? ActionIds.MeleeHeavy
                : ((w.ShotSeq & 1) == 0 ? ActionIds.MeleeLightA : ActionIds.MeleeLightB); // lint-allow R3（整型位判等）
            int durationFrames = heavy ? 63 : def.FireIntervalFrames;
            if (durationFrames < 24) durationFrames = 24;
            w.NextFireFrame = frame + durationFrames;
            w.ShotSeq++;
            SetActionSummary(s, slotIndex, meleeActionId, frame);
            return true;
        }

        /// <summary>
        /// 开火消费（ShootingSystem 判定点调用）：Ready ∧ 半自动击发沿 ∧ 节拍到帧 ∧ （有弹 ∨ 无限子弹）→ 扣弹。
        /// </summary>
        public static bool TryConsumeShot(WorldState s, int slotIndex, int frame, WeaponCatalog table, out WeaponDef def,
            MatchTestRules rules = null)
        {
            if (!IsEquipped(s, slotIndex, table, out def, out int wi)) return false;
            ref EntityInternalState st = ref s.Internals[slotIndex];
            ref WeaponState w = ref s.Weapons[wi];
            if (!def.Automatic)
            {
                if (st.SemiFireArmed == 0) return false;
                st.SemiFireArmed = 0;
            }
            if (w.State == WeaponPhase.Reloading)                    // lint-allow R3（枚举判等）
            {
                if (!def.ShellReload || w.MagAmmo <= 0) return false;
                w.ReloadEndFrame = 0;                                // 逐发装填中已有弹药：开火立即打断装填
                w.State = WeaponPhase.Ready;
                ClearActionSummaryIf(s, slotIndex, ActionIds.Reload);
            }
            else if (w.State != WeaponPhase.Ready) return false;       // 切枪/未装备不可开火 // lint-allow R3（枚举判等）
            if (frame < w.NextFireFrame) return false;                    // 射速节拍
            bool infinite = rules != null && rules.InfiniteAmmo;          // 无限子弹（注入规则）——空仓门与扣弹共用
            if (w.MagAmmo <= 0 && !infinite) return false;                // 空仓（备弹有余时已由上次末发自动换弹）；无限子弹放行——干涸枪现场开开关即复活

            // 测试模式无限子弹（注入规则）：不扣弹、也不会打空（末发自动换弹随之不触发）——满弹状态下换弹请求亦被 ② 拒
            if (!infinite)
            {
                w.MagAmmo--;
                if (w.MagAmmo == 0 && w.ReserveAmmo > 0)                  // 末发自动换弹（打空即补）
                {
                    w.State = WeaponPhase.Reloading;
                    w.ReloadEndFrame = frame + def.ReloadFrames;
                    SetActionSummary(s, slotIndex, frame);                // 自动换弹同样写公共动作摘要（与手动换弹同口径）
                }
            }
            w.NextFireFrame = frame + MatchTestRules.ResolveFireIntervalFrames(rules, def.Rpm, def.FireIntervalFrames);
            w.ShotSeq++;
            return true;
        }

        /// <summary>
        /// 切枪请求（<see cref="SimInputFrame.ButtonSwitchWeapon"/> 边沿；槽位范围由 InputGate 拒伪造， 此处防御性再验）。
        /// </summary>
        private static void TryStartSwitch(WorldState s, int slotIndex, int targetSlot, WeaponCatalog table, int frame)
        {
            if (targetSlot < 0 || targetSlot >= SimConstants.WeaponSlotsPerEntity) return;
            ref EntityState e = ref s.Entities[slotIndex];
            if (targetSlot == e.SelectedWeapon) return;                    // 同槽重选 = no-op // lint-allow R3（整型判等，非浮点精度比较）

            int wi = slotIndex * SimConstants.WeaponSlotsPerEntity + e.SelectedWeapon;
            if (s.Weapons[wi].State == WeaponPhase.Switching) return;  // 举起窗内不再切 // lint-allow R3（枚举判等，非浮点精度比较）

            int tw = slotIndex * SimConstants.WeaponSlotsPerEntity + targetSlot;
            ref WeaponState w = ref s.Weapons[tw];
            WeaponDef def;
            if (w.State == WeaponPhase.Unequipped)                      // lint-allow R3（枚举判等，非浮点精度比较）
            {
                if (!ResolveSlotWeapon(in s.Loadouts[slotIndex], targetSlot, table, out def)) return;
            }
            else if (!table.TryGet(w.WeaponDefId, out def))
            {
                if (!ResolveSlotWeapon(in s.Loadouts[slotIndex], targetSlot, table, out def)) return;
            }

            // 旧选中槽：取消换弹（弹药/节拍数据保持——切回延续）
            ref WeaponState old = ref s.Weapons[wi];
            if (old.State == WeaponPhase.Reloading)                    // lint-allow R3（枚举判等，非浮点精度比较）
            {
                old.State = WeaponPhase.Ready;
                old.ReloadEndFrame = 0;
            }

            if (w.State == WeaponPhase.Unequipped)                      // lint-allow R3（枚举判等，非浮点精度比较）
            {
                w.WeaponDefId = def.Id;                        // 首切：按记忆配装/表默认满弹装备（数据面）
                w.MagAmmo = def.MagazineSize;
                w.ReserveAmmo = def.ReserveAmmo;
                w.NextFireFrame = 0;
                w.ReloadEndFrame = 0;
                w.ShotSeq = 0;
            }
            else if (w.State == WeaponPhase.Reloading)                   // lint-allow R3（枚举判等，非浮点精度比较）
            {
                w.ReloadEndFrame = 0;                           // 防御：目标槽残留换弹取消（仅选中槽可发起，常态不可达）
            }
            w.State = WeaponPhase.Switching;
            w.EquipEndFrame = frame + def.SwitchFrames;

            e.SelectedWeapon = targetSlot;
            e.ActiveWeaponDefId = w.WeaponDefId;
            s.Internals[slotIndex].SemiFireArmed = def.IsMelee ? (byte)3 : (byte)1;
            s.Internals[slotIndex].AdsTransitionRemaining = (e.Flags & EntityFlags.Aiming) != 0u
                ? (byte)def.AdsFrames : (byte)0;
            SetActionSummary(s, slotIndex, ActionIds.SwitchWeapon, frame); // 切枪开始：覆写公共动作摘要（打断换弹摘要）
        }

        private static bool TryStartReload(ref WeaponState w, in WeaponDef def, int frame)
        {
            if (def.IsMelee) return false;                                // 近战武器不换弹
            if (w.State != WeaponPhase.Ready) return false;           // lint-allow R3（枚举判等）
            if (w.MagAmmo >= def.MagazineSize) return false;              // 满弹不换
            if (w.ReserveAmmo <= 0) return false;                         // 无备弹不换
            w.State = WeaponPhase.Reloading;
            w.ReloadEndFrame = frame + def.ReloadFrames;
            return true;
        }

        private static bool CompleteReload(ref WeaponState w, WeaponCatalog table, int frame)
        {
            if (table.TryGet(w.WeaponDefId, out WeaponDef def))
            {
                if (def.ShellReload)
                {
                    if (w.MagAmmo < def.MagazineSize && w.ReserveAmmo > 0)
                    {
                        w.MagAmmo++;
                        w.ReserveAmmo--;
                    }
                    if (w.MagAmmo < def.MagazineSize && w.ReserveAmmo > 0)
                    {
                        w.ReloadEndFrame = frame + def.ReloadFrames;
                        return false;                                // 逐发装填继续下一发，保持 Reloading 状态
                    }
                }
                else
                {
                    int need = def.MagazineSize - w.MagAmmo;
                    if (need < 0) need = 0;
                    int take = need < w.ReserveAmmo ? need : w.ReserveAmmo;
                    w.MagAmmo += take;
                    w.ReserveAmmo -= take;
                }
            }
            w.ReloadEndFrame = 0;
            w.State = WeaponPhase.Ready;
            return true;
        }

        /// <summary>切枪到帧完成（② 调用）：解除锁定回 Ready；弹药/节拍数据不动。</summary>
        private static void CompleteSwitch(ref WeaponState w)
        {
            w.EquipEndFrame = 0;
            w.State = WeaponPhase.Ready;
        }

        /// <summary>
        /// 写主动作摘要（槽 0 = 公共动作面，《联机同步残差收敛专项设计》§3.2）：换弹/切枪开始时调用。
        /// </summary>
        private static void SetActionSummary(WorldState s, int slotIndex, int actionId, int frame)
        {
            ref ActionState a = ref s.Actions[slotIndex * SimConstants.ActionSlotsPerEntity];
            a.ActionId = actionId;
            a.StartFrame = frame;
            a.Phase = ActionPhase.Active;
        }

        private static void SetActionSummary(WorldState s, int slotIndex, int frame)
            => SetActionSummary(s, slotIndex, ActionIds.Reload, frame);

        /// <summary>清主动作摘要（换弹/切枪结束）：回到"无动作"。</summary>
        private static void ClearActionSummary(WorldState s, int slotIndex)
        {
            ref ActionState a = ref s.Actions[slotIndex * SimConstants.ActionSlotsPerEntity];
            a.ActionId = ActionIds.None;
            a.StartFrame = 0;
            a.Phase = ActionPhase.None;
        }

        /// <summary>仅当当前公共动作摘要匹配指定动作 Id 时清空，避免误清已切换的新动作。</summary>
        private static void ClearActionSummaryIf(WorldState s, int slotIndex, int expectedActionId)
        {
            ref ActionState a = ref s.Actions[slotIndex * SimConstants.ActionSlotsPerEntity];
            if (a.ActionId != expectedActionId) return; // lint-allow R3（整型判等）
            a.ActionId = ActionIds.None;
            a.StartFrame = 0;
            a.Phase = ActionPhase.None;
        }
    }
}
