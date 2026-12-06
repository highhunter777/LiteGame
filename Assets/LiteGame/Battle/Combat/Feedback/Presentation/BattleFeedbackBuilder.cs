using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.Combat.Weapons.Presentation.Fx;
using LiteGame.App.Contracts;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Feedback.Logic;
using LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers;
using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using UnityEngine;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Presentation;
using LiteGame.HotFramework.Audio;
using LiteGame.HotFramework.Vfx;

namespace LiteGame.Battle.Combat.Feedback.Presentation
{
    /// <summary>
    /// 对局**战斗反馈装配器**：将战斗事件规范化桥接器与伤害数字 / 统一枪口火光 / 命中特效 / 曳光弹 / 对局音效
    /// 全部装配进 <see cref="PresentationHost"/>，由 Match EventBus 统一事件驱动并按相位托管生命周期。
    /// </summary>
    internal sealed class BattleFeedbackBuilder
    {
        private readonly IVfxService _vfx;
        private readonly AudioService _audio;
        private readonly IWorldClock _worldClock;
        private readonly ICameraService _camera;
        private readonly BattleViewAssets _assets;
        private readonly Transform _viewRoot;
        private readonly Func<bool> _damageNumbersEnabled; // 可选伤害数字显隐开关（可空 = 恒显）
        private readonly BattleStrategyProfile _strategy;   // 策略表投影（伤害数字样式/轨道参数）
        private readonly WeaponPresentationCatalog _weaponPresentation;

        private BattleDamageNumberDriver _damageNumbers;

        /// <summary>伤害数字驱动（**仅测试/诊断用**：冒烟用例核对"开火后有飘字在场"）。</summary>
        internal BattleDamageNumberDriver DamageNumbers => _damageNumbers;

        public BattleFeedbackBuilder(IVfxService vfx, AudioService audio, IWorldClock worldClock,
            ICameraService camera, BattleViewAssets assets, Transform viewRoot, Func<bool> damageNumbersEnabled = null,
            BattleStrategyProfile? strategy = null, WeaponPresentationCatalog weaponPresentation = null)
        {
            _vfx = vfx;
            _audio = audio;
            _worldClock = worldClock;
            _camera = camera;
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _viewRoot = viewRoot ?? throw new ArgumentNullException(nameof(viewRoot));
            _damageNumbersEnabled = damageNumbersEnabled;
            _strategy = strategy ?? BattleStrategyProfile.Default;   // 缺省 = 常量档（测试/降级装配）
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
        }

        /// <summary>
        /// 装配事件规范化桥接器与全部反馈表现组件到 <paramref name="host"/>
        /// （事件规范化 → 伤害数字 → 战斗特效（含本地与远端火光）→ 对局音效）。
        /// </summary>
        public void AttachTo(PresentationHost host, PublicCombatFeed feed, BattleEntityView view,
            Func<int, Transform> activeMuzzleOf = null)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            if (view == null) throw new ArgumentNullException(nameof(view));

            host.Add(new CombatFeedbackEventBridge(view, feed));
            AttachDamageNumbers(host, view);
            AttachCombatFx(host, view, activeMuzzleOf);
            AttachAudio(host, view);
        }

        /// <summary>清空诊断引用（宿主释放后调用）。</summary>
        public void ClearReferences()
        {
            _damageNumbers = null;
        }

        /// <summary>
        /// 挂伤害数字（命中反馈表现组件；文本/位形/池归驱动；寿命与合并窗走世界钟）。
        /// 底件缺 TMP 或世界钟未注入 → 警告并降级，不失败。
        /// </summary>
        private void AttachDamageNumbers(PresentationHost host, BattleEntityView view)
        {
            if (_assets.DamageNumberLease == null) return;             // 取件降级已警告
            if (_assets.DamageNumberLease.Asset == null
                || _assets.DamageNumberLease.Asset.GetComponent<TMPro.TextMeshPro>() == null)
            {
                Log.Warning($"伤害数字底件缺 TextMeshPro——飘字降级:{BattleViewAssets.DamageNumberPrefab}", GameLogTags.Battle);
                return;
            }
            if (_worldClock == null)
            {
                Log.Warning("世界钟未注入——伤害数字降级（装配缺口，见 ContainerModule）", GameLogTags.Battle);
                return;
            }

            _damageNumbers = new BattleDamageNumberDriver(view, NewDamageNumber, _worldClock,
                cameraOf: RenderCameraOf(),       // billboard 面对局渲染相机（非 Camera.main——叠加形态会拿错）
                materials: _assets.DamageNumberMaterials,   // 逐档材质（四档不齐 = null 走底件默认，取件处已警告）
                damageNumbersEnabled: _damageNumbersEnabled,
                style: new DamageNumberStyleResolver(_strategy.DamageStyle),   // 表驱动四档 + 按值分带
                motion: _strategy.DamageMotion);   // 表驱动轨道参数
            host.Add(_damageNumbers);
            Log.Info("damage-numbers-attached", GameLogTags.Battle);
        }

        /// <summary>战斗特效装配（Match EventBus 表现组件）：统一火光吃本地+远端 Fire、命中特效吃本地 Caused 的 Hit/Crit。</summary>
        private void AttachCombatFx(PresentationHost host, BattleEntityView view, Func<int, Transform> activeMuzzleOf)
        {
            if (_vfx == null)
            {
                Log.Warning("VFX 服务未注入——枪口火光/命中特效降级（装配缺口，见 ContainerModule）", GameLogTags.Battle);
                return;
            }
            host.Add(new BattleMuzzleFlashDriver(view, _vfx, _weaponPresentation, activeMuzzleOf));
            host.Add(new BattleImpactFxDriver(_vfx, activeMuzzleOf));
            host.Add(new BattleTracerDriver(view, activeMuzzleOf, _weaponPresentation));
        }

        /// <summary>挂对局音效（Match EventBus 表现组件；并发预算归 AudioService Effect 组）。</summary>
        private void AttachAudio(PresentationHost host, BattleEntityView view)
        {
            if (_audio == null)
            {
                Log.Warning("Audio 服务未注入——对局音效降级（装配缺口，见 ContainerModule）", GameLogTags.Battle);
                return;
            }
            if (_assets.AudioLeases.Count == 0) return;           // 全缺已在取件处逐条警告

            host.Add(new BattleAudioDriver(_audio,
                fire: _assets.LeasedClip(BattleAudioDriver.FireClipLocation),
                hit: _assets.LeasedClip(BattleAudioDriver.HitClipLocation),
                crit: _assets.LeasedClip(BattleAudioDriver.CritClipLocation),
                death: _assets.LeasedClip(BattleAudioDriver.DeathClipLocation),
                view: view,
                weaponPresentation: _weaponPresentation,
                clipResolver: _assets.LeasedClip,
                reloadPreset: _assets.ReloadAudioPreset));
            if (_assets.MovementAudioPreset != null)
                host.Add(new CharacterMovementAudioDriver(_audio, view, _assets.MovementAudioPreset));
        }

        /// <summary>
        /// 对局**渲染相机**解析（伤害飘字 billboard 面用）：Cinemachine brain 的 OutputCamera—— **不走 Camera.main**（叠加开发形态下 boot 相机不随场景销毁且带 。）。
        /// </summary>
        private Func<UnityEngine.Camera> RenderCameraOf()
            => _camera is IRenderCameraSource cameraSource
                ? new Func<UnityEngine.Camera>(cameraSource.TryGetRenderCamera)
                : (Func<UnityEngine.Camera>)null;

        /// <summary>飘字实例工厂（驱动池的 create 回调）：底件实例化挂视图根，随离场拆。</summary>
        private TMPro.TextMeshPro NewDamageNumber()
        {
            var go = UnityEngine.Object.Instantiate(_assets.DamageNumberLease.Asset, _viewRoot);
            go.name = "DamageNumber";
            go.SetActive(false);                                 // 池化语义：归还/空闲即隐藏
            return go.GetComponent<TMPro.TextMeshPro>();
        }
    }
}
