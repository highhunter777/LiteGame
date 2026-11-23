using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using System.Linq;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LiteGame.Tests.EditMode
{
    [Category("ClientSimplification")]
    public sealed class CharacterAssetEditModeTests : UnityTestBase
    {
        [TestCase(NativeAnimatorContract.ViewPrefabPath, "Muzzle")]
        public void ProductPrefabsHaveRootAnimatorAndPreserveAttachments(string path, string attachment)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            var animator = prefab.GetComponent<Animator>();
            Assert.IsNotNull(animator, "Animator must be on the product root");
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<AnimatorController>(NativeAnimatorContract.ControllerPath), animator.runtimeAnimatorController);
            Assert.IsNotNull(animator.avatar);
            Assert.AreEqual(AnimatorUpdateMode.UnscaledTime, animator.updateMode);
            Assert.IsFalse(animator.applyRootMotion);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode);
            Assert.IsNotEmpty(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            Assert.IsTrue(prefab.GetComponentsInChildren<Transform>(true).Any(t => t.name == attachment), "original product attachment survives: " + attachment);
            Assert.IsFalse(prefab.GetComponentsInChildren<Component>(true).Any(c => c != null && c.GetType().Name == "LiteAnimator"));
        }

        [Test]
        public void ControllerHasTypedParametersStatesAndMaskWithOnlyOwnedClipDependencies()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(NativeAnimatorContract.ControllerPath);
            Assert.IsNotNull(controller);
            CollectionAssert.AreEquivalent(new[] { NativeAnimatorContract.BaseLayer, NativeAnimatorContract.ReloadLayer }, controller.layers.Select(l => l.name));
            foreach (string name in new[] { NativeAnimatorContract.Speed, NativeAnimatorContract.MoveAngle, NativeAnimatorContract.LocomotionRate, NativeAnimatorContract.AimRate, NativeAnimatorContract.ReloadRate })
                Assert.AreEqual(AnimatorControllerParameterType.Float, controller.parameters.Single(p => p.name == name).type, name);
            foreach (string name in new[] { NativeAnimatorContract.IsMoving, NativeAnimatorContract.CombatStance, NativeAnimatorContract.IsDead, NativeAnimatorContract.IsReloading })
                Assert.AreEqual(AnimatorControllerParameterType.Bool, controller.parameters.Single(p => p.name == name).type, name);
            CollectionAssert.AreEquivalent(new[] { NativeAnimatorContract.LocomotionState, NativeAnimatorContract.CombatIdleState, NativeAnimatorContract.CombatMoveState, NativeAnimatorContract.DeathState }, controller.layers[0].stateMachine.states.Select(s => s.state.name));
            var mask = controller.layers[1].avatarMask;
            Assert.IsNotNull(mask);
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root));
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg));
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg));
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body));
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm));
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm));
            string[] names = { NativeAnimatorContract.IdleClip, NativeAnimatorContract.WalkClip, NativeAnimatorContract.RunClip, NativeAnimatorContract.AimIdleClip, NativeAnimatorContract.ReloadClip, NativeAnimatorContract.DeathClip, NativeAnimatorContract.AimForwardClip, NativeAnimatorContract.AimRightClip, NativeAnimatorContract.AimBackClip, NativeAnimatorContract.AimLeftClip };
            CollectionAssert.AreEquivalent(names, controller.animationClips.Select(c => c.name).Distinct());
            foreach (var clip in controller.animationClips)
            {
                Assert.Greater(clip.length, 0f, clip.name);
                StringAssert.StartsWith(NativeAnimatorContract.ClipsRoot + "/", AssetDatabase.GetAssetPath(clip));
                Assert.IsTrue(clip.humanMotion, "片段须保留人形肌肉数据：" + clip.name);
            }
            // 控制器自身的依赖只允许产品片段与 Mask（模型/材质属 prefab 侧，不在本断言范围）。
            var controllerAssetDeps = AssetDatabase.GetDependencies(NativeAnimatorContract.ControllerPath, false);
            Assert.IsFalse(controllerAssetDeps.Any(p => p.StartsWith("Assets/ThirdParty/")),
                "控制器不得直接依赖第三方资产：" + string.Join(", ", controllerAssetDeps.Where(p => p.StartsWith("Assets/ThirdParty/"))));
        }
    }
}
