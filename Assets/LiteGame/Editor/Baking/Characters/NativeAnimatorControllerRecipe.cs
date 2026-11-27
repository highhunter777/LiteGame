using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiteGame.Editor.Baking.Characters
{
    internal static class NativeAnimatorControllerRecipe
    {
        internal static AnimatorController Create(IReadOnlyDictionary<string, AnimationClip> clips,
            AvatarMask reloadMask, AvatarMask equipMask)
        {
            var controller = new AnimatorController { name = "CombatGirls" };
            foreach (string parameter in new[] { NativeAnimatorContract.Speed, NativeAnimatorContract.MoveAngle,
                NativeAnimatorContract.VerticalSpeed })
                controller.AddParameter(parameter, AnimatorControllerParameterType.Float);
            foreach (string parameter in new[] { NativeAnimatorContract.LocomotionRate, NativeAnimatorContract.AimRate,
                NativeAnimatorContract.ReloadRate, NativeAnimatorContract.SwitchRate, NativeAnimatorContract.ClimbRate })
            {
                controller.AddParameter(new AnimatorControllerParameter { name = parameter,
                    type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            }
            controller.AddParameter(new AnimatorControllerParameter { name = NativeAnimatorContract.MeleeHeavyRate,
                type = AnimatorControllerParameterType.Float, defaultFloat = 1.50f });
            controller.AddParameter(NativeAnimatorContract.MeleeAction, AnimatorControllerParameterType.Int);
            foreach (string parameter in new[] { NativeAnimatorContract.IsMoving, NativeAnimatorContract.CombatStance,
                NativeAnimatorContract.IsDead, NativeAnimatorContract.IsReloading, NativeAnimatorContract.IsSwitching,
                NativeAnimatorContract.IsClimbing, NativeAnimatorContract.IsMelee, NativeAnimatorContract.UpperAim })
                controller.AddParameter(parameter, AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter { name = NativeAnimatorContract.IsGrounded,
                type = AnimatorControllerParameterType.Bool, defaultBool = true });

            var body = new AnimatorStateMachine { name = NativeAnimatorContract.BaseLayer };
            var locomotion = body.AddState(NativeAnimatorContract.LocomotionState, new Vector3(240, 60));
            var combatIdle = body.AddState(NativeAnimatorContract.CombatIdleState, new Vector3(500, 60));
            var combatMove = body.AddState(NativeAnimatorContract.CombatMoveState, new Vector3(500, 180));
            var meleeMove = body.AddState(NativeAnimatorContract.MeleeMoveState, new Vector3(500, -180));
            var jumpStart = body.AddState(NativeAnimatorContract.JumpStartState, new Vector3(240, -80));
            var jumpLoop = body.AddState(NativeAnimatorContract.JumpLoopState, new Vector3(500, -80));
            var climbUp = body.AddState(NativeAnimatorContract.ClimbUpState, new Vector3(240, 180));
            var death = body.AddState(NativeAnimatorContract.DeathState, new Vector3(240, 300));
            body.defaultState = locomotion;
            var move = new BlendTree { name = "LocomotionSpeed", blendType = BlendTreeType.Simple1D,
                blendParameter = NativeAnimatorContract.Speed, useAutomaticThresholds = false };
            move.children = new[] {
                Child(clips[NativeAnimatorContract.IdleClip], LocomotionBlendMath.IdleBelowMps, 1f),
                Child(clips[NativeAnimatorContract.WalkClip], LocomotionBlendMath.WalkFullMps, clips[NativeAnimatorContract.WalkClip].length),
                Child(clips[NativeAnimatorContract.RunClip], LocomotionBlendMath.RunFullMps, clips[NativeAnimatorContract.RunClip].length)
            };
            var aim = new BlendTree { name = "CombatDirection", blendType = BlendTreeType.Simple1D,
                blendParameter = NativeAnimatorContract.MoveAngle, useAutomaticThresholds = false };
            aim.children = new[] {
                Child(clips[NativeAnimatorContract.AimBackClip], -180f, 1f),
                Child(clips[NativeAnimatorContract.AimLeftClip], -90f, 1f),
                Child(clips[NativeAnimatorContract.AimForwardClip], 0f, 1f),
                Child(clips[NativeAnimatorContract.AimRightClip], 90f, 1f),
                Child(clips[NativeAnimatorContract.AimBackClip], 180f, 1f)
            };
            var meleeRun8 = new BlendTree { name = "MeleeDirection8", blendType = BlendTreeType.Simple1D,
                blendParameter = NativeAnimatorContract.MoveAngle, useAutomaticThresholds = false };
            meleeRun8.children = new[] {
                Child(clips[NativeAnimatorContract.MeleeRunBClip], -180f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunBLClip], -135f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunLClip], -90f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunFLClip], -45f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunFClip], 0f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunFRClip], 45f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunRClip], 90f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunBRClip], 135f, 1f),
                Child(clips[NativeAnimatorContract.MeleeRunBClip], 180f, 1f),
            };
            Configure(locomotion, move, NativeAnimatorContract.LocomotionRate);
            Configure(combatIdle, clips[NativeAnimatorContract.AimIdleClip]);
            Configure(combatMove, aim, NativeAnimatorContract.AimRate);
            Configure(meleeMove, meleeRun8, NativeAnimatorContract.LocomotionRate);
            Configure(jumpStart, clips[NativeAnimatorContract.JumpStartClip]);
            Configure(jumpLoop, clips[NativeAnimatorContract.JumpLoopClip]);
            Configure(climbUp, clips[NativeAnimatorContract.ClimbUpClip], NativeAnimatorContract.ClimbRate);
            Configure(death, clips[NativeAnimatorContract.DeathClip]);
            When(Transition(locomotion, combatIdle), NativeAnimatorContract.CombatStance, true, NativeAnimatorContract.IsMoving, false);
            When(Transition(locomotion, combatMove), NativeAnimatorContract.CombatStance, true, NativeAnimatorContract.IsMoving, true);
            When(Transition(combatIdle, combatMove), NativeAnimatorContract.CombatStance, true, NativeAnimatorContract.IsMoving, true);
            When(Transition(combatMove, combatIdle), NativeAnimatorContract.CombatStance, true, NativeAnimatorContract.IsMoving, false);
            When(Transition(combatIdle, locomotion), NativeAnimatorContract.CombatStance, false);
            When(Transition(combatMove, locomotion), NativeAnimatorContract.CombatStance, false);
            var locoToMeleeMove = Transition(locomotion, meleeMove);
            locoToMeleeMove.duration = 0.08f;
            When(locoToMeleeMove, NativeAnimatorContract.IsMelee, true, NativeAnimatorContract.IsMoving, true);
            locoToMeleeMove.AddCondition(AnimatorConditionMode.If, 0f, NativeAnimatorContract.IsGrounded);
            var meleeMoveStop = Transition(meleeMove, locomotion);
            meleeMoveStop.duration = 0.10f;
            When(meleeMoveStop, NativeAnimatorContract.IsMoving, false);
            var meleeMoveExit = Transition(meleeMove, locomotion);
            meleeMoveExit.duration = 0.08f;
            When(meleeMoveExit, NativeAnimatorContract.IsMelee, false);
            foreach (var groundState in new[] { locomotion, combatIdle, combatMove, meleeMove })
            {
                var toJump = Transition(groundState, jumpStart);
                toJump.duration = 0.06f;
                When(toJump, NativeAnimatorContract.IsGrounded, false, NativeAnimatorContract.IsClimbing, false);
            }
            var startToLoop = Transition(jumpStart, jumpLoop);
            startToLoop.hasExitTime = true;
            startToLoop.exitTime = 0.72f;
            startToLoop.duration = 0.08f;
            When(startToLoop, NativeAnimatorContract.IsGrounded, false, NativeAnimatorContract.IsClimbing, false);
            foreach (var airState in new[] { jumpStart, jumpLoop })
            {
                var toLand = Transition(airState, locomotion);
                toLand.duration = 0.08f;
                When(toLand, NativeAnimatorContract.IsGrounded, true, NativeAnimatorContract.IsClimbing, false);
            }
            var anyToClimb = Transition(body, climbUp);
            anyToClimb.duration = 0.08f;
            When(anyToClimb, NativeAnimatorContract.IsClimbing, true, NativeAnimatorContract.IsDead, false);
            var climbToLocomotion = Transition(climbUp, locomotion);
            climbToLocomotion.duration = 0.10f;
            When(climbToLocomotion, NativeAnimatorContract.IsClimbing, false, NativeAnimatorContract.IsDead, false);

            // 近战挥刀双臂覆盖层：轻击 A(0.80x)/B(0.96x) 约 0.55s，重击 C(1.90x) 约 1.05s。
            var meleeUpper = new AnimatorStateMachine { name = NativeAnimatorContract.MeleeUpperLayer };
            var meleeEmpty = meleeUpper.AddState(NativeAnimatorContract.EmptyState, new Vector3(240, 60));
            var meleeLightA = meleeUpper.AddState(NativeAnimatorContract.MeleeLightAState, new Vector3(520, -40));
            var meleeLightB = meleeUpper.AddState(NativeAnimatorContract.MeleeLightBState, new Vector3(520, 60));
            var meleeHeavy = meleeUpper.AddState(NativeAnimatorContract.MeleeHeavyState, new Vector3(520, 160));
            meleeUpper.defaultState = meleeEmpty;
            Configure(meleeEmpty, null);
            Configure(meleeLightA, clips[NativeAnimatorContract.MeleeLightAClip]);
            meleeLightA.speed = 0.80f;
            Configure(meleeLightB, clips[NativeAnimatorContract.MeleeLightBClip]);
            meleeLightB.speed = 0.96f;
            Configure(meleeHeavy, clips[NativeAnimatorContract.MeleeHeavyClip], NativeAnimatorContract.MeleeHeavyRate);

            var meleeEntries = new[]
            {
                (meleeLightA, 3),
                (meleeLightB, 4),
                (meleeHeavy, 5),
            };
            foreach (var (state, actionId) in meleeEntries)
            {
                var enter = Transition(meleeUpper, state);
                enter.duration = 0.04f;
                enter.AddCondition(AnimatorConditionMode.Equals, actionId, NativeAnimatorContract.MeleeAction);
                When(enter, NativeAnimatorContract.IsDead, false, NativeAnimatorContract.IsClimbing, false);

                var exit = Transition(state, meleeEmpty);
                exit.duration = 0.08f;
                exit.AddCondition(AnimatorConditionMode.Equals, 0, NativeAnimatorContract.MeleeAction);

                var cancelDead = Transition(state, meleeEmpty);
                cancelDead.duration = 0f;
                When(cancelDead, NativeAnimatorContract.IsDead, true);

                var cancelClimb = Transition(state, meleeEmpty);
                cancelClimb.duration = 0.04f;
                When(cancelClimb, NativeAnimatorContract.IsClimbing, true);
            }
            When(Transition(body, death), NativeAnimatorContract.IsDead, true);
            When(Transition(death, locomotion), NativeAnimatorContract.IsDead, false);
            foreach (var state in new[] { locomotion, combatIdle, combatMove, meleeMove, jumpStart, jumpLoop })
                foreach (var transition in state.transitions)
                    When(transition, NativeAnimatorContract.IsDead, false);

            // 上半身持枪瞄准覆写层（复用 ReloadUpper.mask）：滞空瞄准或手枪瞄准移动时，下半身保持 Base 层步伐/跳跃，上半身走当前武器的 AimIdleClip（手枪即 Anim_Pistol_Aim）。
            var airUpper = new AnimatorStateMachine { name = NativeAnimatorContract.AirUpperLayer };
            var airEmpty = airUpper.AddState(NativeAnimatorContract.EmptyState, new Vector3(240, 60));
            var airAim = airUpper.AddState(NativeAnimatorContract.AirAimState, new Vector3(500, 60));
            airUpper.defaultState = airEmpty;
            Configure(airEmpty, null);
            Configure(airAim, clips[NativeAnimatorContract.AimIdleClip]);
            var toAirAim = Transition(airEmpty, airAim);
            toAirAim.duration = 0.06f;
            When(toAirAim, NativeAnimatorContract.UpperAim, true, NativeAnimatorContract.IsClimbing, false);
            toAirAim.AddCondition(AnimatorConditionMode.IfNot, 0f, NativeAnimatorContract.IsDead);
            var airAimToEmpty = Transition(airAim, airEmpty);
            airAimToEmpty.duration = 0.08f;
            When(airAimToEmpty, NativeAnimatorContract.UpperAim, false);
            var airAimClimbCancel = Transition(airAim, airEmpty);
            airAimClimbCancel.duration = 0.06f;
            When(airAimClimbCancel, NativeAnimatorContract.IsClimbing, true);
            var airAimDeadCancel = Transition(airAim, airEmpty);
            airAimDeadCancel.duration = 0f;
            When(airAimDeadCancel, NativeAnimatorContract.IsDead, true);

            var upper = new AnimatorStateMachine { name = NativeAnimatorContract.ReloadLayer };
            var empty = upper.AddState(NativeAnimatorContract.EmptyState, new Vector3(240, 60));
            var reload = upper.AddState(NativeAnimatorContract.ReloadState, new Vector3(500, 60));
            upper.defaultState = empty;
            Configure(empty, null);
            Configure(reload, clips[NativeAnimatorContract.ReloadClip], NativeAnimatorContract.ReloadRate);

            AnimatorStateTransition emptyToReload = Transition(empty, reload);
            When(emptyToReload, NativeAnimatorContract.IsReloading, true, NativeAnimatorContract.IsDead, false);
            emptyToReload.AddCondition(AnimatorConditionMode.IfNot, 0f, NativeAnimatorContract.IsSwitching);

            When(Transition(reload, empty), NativeAnimatorContract.IsReloading, false, NativeAnimatorContract.IsDead, false);
            var cancelReload = Transition(reload, empty);
            cancelReload.duration = 0f;
            When(cancelReload, NativeAnimatorContract.IsDead, true);
            var interruptReload = Transition(reload, empty);
            interruptReload.duration = 0.08f;
            When(interruptReload, NativeAnimatorContract.IsSwitching, true);

            // 切枪独立放纯双臂层（EquipArms.mask 关闭 Body/Head），ADS 切枪时躯干与头部保持稳态不后仰。
            var equipMachine = new AnimatorStateMachine { name = NativeAnimatorContract.EquipLayer };
            var equipEmpty = equipMachine.AddState(NativeAnimatorContract.EmptyState, new Vector3(240, 60));
            var equip = equipMachine.AddState(NativeAnimatorContract.EquipState, new Vector3(500, 60));
            equipMachine.defaultState = equipEmpty;
            Configure(equipEmpty, null);
            Configure(equip, clips[NativeAnimatorContract.TakeGunClip], NativeAnimatorContract.SwitchRate);

            When(Transition(equipEmpty, equip), NativeAnimatorContract.IsSwitching, true, NativeAnimatorContract.IsDead, false);
            When(Transition(equip, equipEmpty), NativeAnimatorContract.IsSwitching, false, NativeAnimatorContract.IsDead, false);
            var cancelEquip = Transition(equip, equipEmpty);
            cancelEquip.duration = 0f;
            When(cancelEquip, NativeAnimatorContract.IsDead, true);

            controller.layers = new[] {
                new AnimatorControllerLayer { name = NativeAnimatorContract.BaseLayer, defaultWeight = 1f, stateMachine = body },
                new AnimatorControllerLayer { name = NativeAnimatorContract.AirUpperLayer, defaultWeight = 0f, stateMachine = airUpper,
                    avatarMask = reloadMask, blendingMode = AnimatorLayerBlendingMode.Override },
                new AnimatorControllerLayer { name = NativeAnimatorContract.MeleeUpperLayer, defaultWeight = 0f, stateMachine = meleeUpper,
                    avatarMask = equipMask, blendingMode = AnimatorLayerBlendingMode.Override },
                // 权重 0：层平时不参与混合。空状态无 motion，权重非 0 会把上半身（含手）洗成绑定姿势；
                // 换弹期由驱动 SetLayerWeight 拉起（Unity 层权重不支持参数绑定）。
                new AnimatorControllerLayer { name = NativeAnimatorContract.ReloadLayer, defaultWeight = 0f, stateMachine = upper,
                    avatarMask = reloadMask, blendingMode = AnimatorLayerBlendingMode.Override },
                new AnimatorControllerLayer { name = NativeAnimatorContract.EquipLayer, defaultWeight = 0f, stateMachine = equipMachine,
                    avatarMask = equipMask, blendingMode = AnimatorLayerBlendingMode.Override }
            };
            return controller;
        }

        private static ChildMotion Child(AnimationClip clip, float threshold, float timeScale)
            => new ChildMotion { motion = clip, threshold = threshold, timeScale = timeScale };

        private static void Configure(AnimatorState state, Motion motion, string speed = null)
        {
            state.motion = motion;
            state.writeDefaultValues = false;
            state.speed = 1f;
            state.speedParameterActive = speed != null;
            state.speedParameter = speed ?? string.Empty;
        }

        private static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to)
            => ConfigureTransition(from.AddTransition(to));

        private static AnimatorStateTransition Transition(AnimatorStateMachine from, AnimatorState to)
            => ConfigureTransition(from.AddAnyStateTransition(to));

        private static AnimatorStateTransition ConfigureTransition(AnimatorStateTransition transition)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = NativeAnimatorContract.TransitionSeconds;
            transition.canTransitionToSelf = false;
            transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
            transition.orderedInterruption = true;
            return transition;
        }

        private static void When(AnimatorStateTransition transition, string parameter, bool value, string second = null, bool secondValue = false)
        {
            transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
            if (second != null) transition.AddCondition(secondValue ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, second);
        }

        internal static IEnumerable<Object> OwnedObjects(AnimatorController controller)
        {
            foreach (var layer in controller.layers)
            {
                yield return layer.stateMachine;
                foreach (var transition in layer.stateMachine.anyStateTransitions) yield return transition;
                foreach (var state in layer.stateMachine.states)
                {
                    yield return state.state;
                    foreach (var transition in state.state.transitions) yield return transition;
                    if (state.state.motion is BlendTree tree) yield return tree;
                }
            }
        }

        internal static string Signature(AnimatorController controller)
        {
            var text = new StringBuilder();
            foreach (var p in controller.parameters)
                Line(text, "parameter", p.name, p.type, p.defaultBool, p.defaultFloat, p.defaultInt);
            foreach (var layer in controller.layers)
            {
                var machine = layer.stateMachine;
                Line(text, "layer", layer.name, layer.defaultWeight, layer.blendingMode, AssetDatabase.GetAssetPath(layer.avatarMask),
                    layer.iKPass, layer.syncedLayerIndex, layer.syncedLayerAffectsTiming,
                    machine.defaultState != null ? machine.defaultState.name : null, machine.stateMachines.Length,
                    machine.behaviours.Length, machine.entryTransitions.Length);
                foreach (var transition in machine.anyStateTransitions) Append(text, "any", transition);
                foreach (var child in machine.states.OrderBy(c => c.state.name, StringComparer.Ordinal))
                {
                    var state = child.state;
                    Line(text, "state", state.name, state.speed, state.speedParameterActive, state.speedParameter,
                        state.writeDefaultValues, state.iKOnFeet, state.mirror, state.mirrorParameterActive, state.mirrorParameter,
                        state.cycleOffset, state.cycleOffsetParameterActive, state.cycleOffsetParameter,
                        state.timeParameterActive, state.timeParameter, state.tag, state.behaviours.Length);
                    if (state.motion is BlendTree tree)
                    {
                        Line(text, "tree", tree.name, tree.blendType, tree.blendParameter, tree.blendParameterY,
                            tree.useAutomaticThresholds, tree.minThreshold, tree.maxThreshold);
                        foreach (var motion in tree.children)
                            Line(text, "child", AssetDatabase.GetAssetPath(motion.motion), motion.threshold, motion.timeScale,
                                motion.cycleOffset, motion.mirror, motion.position.x, motion.position.y, motion.directBlendParameter);
                    }
                    else Line(text, "clip", AssetDatabase.GetAssetPath(state.motion));
                    foreach (var transition in state.transitions) Append(text, state.name, transition);
                }
            }
            return text.ToString();
        }

        private static void Append(StringBuilder text, string source, AnimatorStateTransition transition)
        {
            Line(text, "transition", source, transition.destinationState != null ? transition.destinationState.name : null,
                transition.destinationStateMachine != null ? transition.destinationStateMachine.name : null,
                transition.isExit, transition.mute, transition.solo, transition.hasExitTime, transition.exitTime,
                transition.hasFixedDuration, transition.duration, transition.offset, transition.canTransitionToSelf,
                transition.interruptionSource, transition.orderedInterruption);
            foreach (var condition in transition.conditions) Line(text, "condition", condition.mode, condition.parameter, condition.threshold);
        }

        private static void Line(StringBuilder text, params object[] values)
        {
            foreach (var value in values)
            {
                string formatted = value is IFormattable number ? number.ToString(null, CultureInfo.InvariantCulture) : value?.ToString() ?? string.Empty;
                text.Append(formatted.Length).Append(':').Append(formatted).Append('|');
            }
            text.AppendLine();
        }
    }
}
