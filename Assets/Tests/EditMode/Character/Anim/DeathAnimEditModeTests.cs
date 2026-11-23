using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LiteGame.Tests.EditMode
{
    [Category("ClientSimplification")]
    public sealed class DeathAnimEditModeTests : UnityTestBase
    {
        private Animator Build()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NativeAnimatorContract.ViewPrefabPath);
            Assert.IsNotNull(prefab);
            var animator = Scope.Track(Object.Instantiate(prefab)).GetComponent<Animator>();
            animator.SetLayerWeight(1, 1f);
            animator.Update(0f);
            return animator;
        }

        [Test]
        public void DeathInterruptsCombatAndReloadHoldsLastPoseAndRevives()
        {
            var animator = Build();
            animator.SetBool(NativeAnimatorContract.CombatStance, true);
            animator.SetBool(NativeAnimatorContract.IsReloading, true);
            for (int i = 0; i < 20; i++) animator.Update(0.02f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Base.CombatIdle"));
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(1).IsName("ReloadUpper.Reload"));
            animator.SetBool(NativeAnimatorContract.IsDead, true);
            for (int i = 0; i < 300; i++) animator.Update(0.02f);
            var state = animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(state.IsName("Base.Death"));
            Assert.IsFalse(state.loop);
            Assert.Greater(state.normalizedTime, 1f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(1).IsName("ReloadUpper.Empty"));
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var position = hips.localPosition;
            var rotation = hips.localRotation;
            for (int i = 0; i < 60; i++) animator.Update(0.02f);
            Assert.Less(Vector3.Distance(position, hips.localPosition), 1e-5f, "completed nonlooping death holds its final pose");
            Assert.Less(Quaternion.Angle(rotation, hips.localRotation), 0.01f);
            animator.SetBool(NativeAnimatorContract.IsDead, false);
            animator.SetBool(NativeAnimatorContract.IsReloading, false);
            animator.SetBool(NativeAnimatorContract.CombatStance, false);
            for (int i = 0; i < 20; i++) animator.Update(0.02f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Base.Locomotion"));
            Assert.Greater(Vector3.Distance(position, hips.localPosition) + Quaternion.Angle(rotation, hips.localRotation), 0.001f, "revival releases corpse pose");
        }
    }
}
