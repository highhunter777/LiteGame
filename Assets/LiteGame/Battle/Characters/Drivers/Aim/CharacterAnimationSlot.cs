using System;
using LiteFramework.Core.Fsm;
using LiteFramework.Services.Animation.Backend;
using LiteFramework.Services.Animation.Definition;
using LiteFramework.Services.Animation.Playback;
using LiteGame.Battle.Characters.Combat.Machine;
using LiteGame.Battle.Characters.Drivers.Grip;
using UnityEngine;

namespace LiteGame.Battle.Characters.Drivers.Aim
{
    /// <summary>每槽播放器、状态机与姿态约束的唯一生命周期；运动基准在灰盒期也持续记录。</summary>
    internal sealed class CharacterAnimationSlot : IDisposable
    {
        private WeaponGripConstraint _grip;
        private AimPitchPostureDriver _posture;
        private WeaponAimConstraint _weaponAim;
        private bool _disposed;

        internal CharacterMotionTracker Motion { get; } = new CharacterMotionTracker();
        internal AnimationPlayer Player { get; private set; }
        internal IAnimationPlaybackBackend Backend { get; private set; }
        internal SlotAnimContext Ctx { get; private set; }
        internal HierarchicalStageMachine<CharacterAnimId, CombatAnimReq> Machine { get; private set; }

        internal void Initialize(IAnimationPlaybackBackend backend, AnimationProfile profile,
            float[] moveWeights, float[] aimWeights, float fireHoldSeconds, float reloadSpeed,
            float[] moveDurations, Animator animator, WeaponGripCatalog gripCatalog, int index,
            GameObject view, ref bool warnedMissingGripCatalog)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CharacterAnimationSlot));
            if (Player != null) throw new InvalidOperationException("槽位播放器已建立");
            Backend = backend;
            Player = new AnimationPlayer(backend, profile);
            Ctx = new SlotAnimContext(Player, moveWeights, aimWeights, fireHoldSeconds, reloadSpeed);
            Machine = CombatAnimMachine.Build(Ctx, moveDurations);
            Machine.Start(CharacterAnimId.LocomotionRoot);
            SlotWeaponConstraints constraints = SlotWeaponConstraints.Create(
                animator, gripCatalog, index, view, ref warnedMissingGripCatalog);
            _grip = constraints.Grip;
            _posture = constraints.Posture;
            _weaponAim = constraints.WeaponAim;
        }

        internal bool HasGrip => _grip != null;

        internal void FinishFrame(GameObject go, bool local, Func<float> cameraPitchOf,
            Func<Vector3?> aimPointOf, float dt)
        {
            Motion.Remember(go.transform.position);
            Player?.Tick(dt);                        // 唯一驱动入口（§7）

            // Graph.Evaluate 后再约束武器骨；换弹期该骨由持枪约束写入。
            _grip?.Update(Ctx?.ReloadSubmitted ?? false);

            // 相机 pitch 仅适用于本地角色。
            if (_posture != null && cameraPitchOf != null && local)
                _posture.Update(
                    (Ctx?.IsAiming ?? false) || (Ctx?.IsFireStance ?? false),
                    cameraPitchOf());

            // 枪口对齐（ADS + 腰射）：只给本地玩家；把枪口前向掰向准心世界点。
            // 写序在俯仰姿态之后（枪骨位姿已由动画/姿态定稿），退出射击语境即停写。
            bool aiming = Ctx?.IsAiming ?? false;
            bool firing = Ctx?.IsFireStance ?? false;
            if (_weaponAim != null && aimPointOf != null && local
                && (aiming || firing) && aimPointOf() is Vector3 aimPoint)
                _weaponAim.Update(aiming, firing, aimPoint);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (Player != null) Player.Dispose();
                else Backend?.Dispose();
            }
            catch (Exception failure)
            {
                // 播放器在调用后端 Dispose 前置 IsDisposed；提前失败时由槽补偿后端释放。
                if (Player != null && !Player.IsDisposed)
                {
                    try { Backend?.Dispose(); }
                    catch (Exception cleanupFailure)
                    {
                        try { failure.Data["AnimationBackendCleanup"] = cleanupFailure; }
                        catch { /* 附加诊断失败不得替换首异常。 */ }
                    }
                }
                throw;
            }
            finally
            {
                Player = null;
                Backend = null;
                Ctx = null;
                Machine = null;
                _grip = null;
                _posture = null;
                _weaponAim = null;
            }
        }
    }
}
