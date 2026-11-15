using LiteSim.Input;
using LiteSim.Determinism;
using LiteFramework;
using LiteTesting;
using LiteSim;
using NUnit.Framework;
using LiteFramework;
using LiteGame;
using LiteGame.Battle.Input;

namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// 输入采样帧边界（A6）：同一渲染帧内重复调用 <see cref="InputService.SampleOnRenderFrame"/> 是追帧/多 procedure 步进的正常形态，**不得吞掉本帧已产生。
    /// </summary>
    [Category(TestCategory.Contract)]
    public sealed class InputServiceSamplingEditModeTests
    {
        [Test]
        public void InputFrame_唯一限定名及字段按钮ABI保持()
        {
            System.Type type = typeof(SimInputFrame);
            Assert.AreEqual("LiteSim.Input.SimInputFrame", type.FullName);
            Assert.AreEqual("LiteSim", type.Assembly.GetName().Name);
            Assert.IsTrue(type.IsValueType);
            Assert.IsTrue(type.IsLayoutSequential);
            int owners = 0;
            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetType(type.FullName, false) != null) owners++;
                Assert.IsNull(assembly.GetType("LiteSim.SimInputFrame", false), assembly.FullName);
            }
            Assert.AreEqual(1, owners);
            string[] names = { "EntityId", "MoveX", "MoveZ", "AimPointX", "AimPointY", "AimPointZ", "Buttons", "SelectedWeaponSlot", "TargetEntityId", "ActionSeq" };
            System.Type[] types = { typeof(long), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(uint), typeof(int), typeof(long), typeof(uint) };
            int[] offsets = { 0, 8, 12, 16, 20, 24, 28, 32, 40, 48 };
            var fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            System.Array.Sort(fields, (left, right) => left.MetadataToken.CompareTo(right.MetadataToken));
            Assert.AreEqual(names.Length, fields.Length);
            for (int i = 0; i < names.Length; i++)
            {
                Assert.AreEqual(names[i], fields[i].Name);
                Assert.AreEqual(types[i], fields[i].FieldType, names[i]);
                Assert.AreEqual(offsets[i], System.Runtime.InteropServices.Marshal.OffsetOf(type, names[i]).ToInt32(), names[i]);
            }
            Assert.AreEqual(56, System.Runtime.InteropServices.Marshal.SizeOf(type));
            string[] constants = { "ButtonFire", "ButtonReload", "ButtonSwitchWeapon", "ButtonSkill1", "ButtonSkill2", "ButtonSkill3", "ButtonPickup", "ButtonUseItem", "ButtonDodge", "ButtonAim", "DiscreteIntentButtons", "PredictedButtons", "ButtonFireFlag", "ButtonDeferHit" };
            uint[] values = { 1u, 2u, 4u, 8u, 16u, 32u, 64u, 128u, 256u, 512u, 254u, 512u, 2147483648u, 1073741824u };
            var literals = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            Assert.AreEqual(constants.Length, literals.Length);
            for (int i = 0; i < constants.Length; i++)
            {
                var field = type.GetField(constants[i]);
                Assert.IsNotNull(field, constants[i]);
                Assert.IsTrue(field.IsLiteral, constants[i]);
                Assert.AreEqual(typeof(uint), field.FieldType, constants[i]);
                Assert.AreEqual(values[i], field.GetRawConstantValue(), constants[i]);
            }
        }

        [Test]
        public void InputFrame_原GUID双向及唯一编译归属_历史兄弟源保留()
        {
            const string source = "Packages/com.litegame.sim/Input/SimInputFrame.cs";
            const string sourceGuid = "34c1017b98a8747e811b81c6a03f65b4";
            const string inputRoot = "Packages/com.litegame.sim/Input";
            const string rootGuid = "1daf97028bda7654c91cc2f43c4091fc";
            Assert.AreEqual(sourceGuid, UnityEditor.AssetDatabase.AssetPathToGUID(source));
            Assert.AreEqual(source, UnityEditor.AssetDatabase.GUIDToAssetPath(sourceGuid));
            Assert.AreEqual(rootGuid, UnityEditor.AssetDatabase.AssetPathToGUID(inputRoot));
            Assert.AreEqual(inputRoot, UnityEditor.AssetDatabase.GUIDToAssetPath(rootGuid));
            Assert.IsTrue(System.IO.File.Exists(source + ".meta"));
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(inputRoot));
            Assert.IsTrue(System.IO.File.Exists(inputRoot + ".meta"));
            int owners = 0;
            foreach (var assembly in UnityEditor.Compilation.CompilationPipeline.GetAssemblies())
            {
                foreach (string file in assembly.sourceFiles)
                {
                    if (file.Replace('\\', '/') != source) continue;
                    owners++;
                    Assert.AreEqual("LiteSim", assembly.name);
                }
            }
            Assert.AreEqual(1, owners);
            const string previousRoot = "Packages/com.litegame.sim/Scripts/Pipeline/Input";
            Assert.IsFalse(System.IO.File.Exists(previousRoot + "/SimInputFrame.cs"));
            Assert.IsFalse(System.IO.File.Exists(previousRoot + "/SimInputFrame.cs.meta"));
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(previousRoot));
            Assert.IsTrue(System.IO.File.Exists(previousRoot + ".meta"));
            foreach (string sibling in new[] { "InputHistory.cs", "SimCommand.cs" })
            {
                Assert.IsTrue(System.IO.File.Exists(previousRoot + "/" + sibling));
                Assert.IsTrue(System.IO.File.Exists(previousRoot + "/" + sibling + ".meta"));
            }
        }

        private sealed class FixedSource : IIntentSource
        {
            public SimInputFrame Next = new SimInputFrame { MoveX = 1f };
            public bool Handled = true;

            public string Name => "fixed";
            public IntentSample Sample(in SimVector3 localPos)
                => Handled ? new IntentSample(Next) : IntentSample.None;
        }

        [Test]
        public void 同渲染帧重复采样_不吞本帧上行结论()
        {
            var input = new InputService();
            input.SetSource(new FixedSource());

            input.SampleOnRenderFrame(default);
            input.SampleOnRenderFrame(default);             // 同帧重入（追帧步进）

            Assert.IsTrue(input.TryTakeForSend(out SimInputFrame sent), "同帧重采样后仍须可上行（不得吞本帧）");
            Assert.AreEqual(1f, sent.MoveX, 1e-6f);
            Assert.IsFalse(input.TryTakeForSend(out _), "同一渲染帧只上行一次");
        }

        [Test]
        public void 下一渲染帧_重新开闸_且只上行一次()
        {
            var input = new InputService();
            input.SetSource(new FixedSource());

            input.SampleOnRenderFrame(default);
            Assert.IsTrue(input.TryTakeForSend(out _));
            Assert.IsFalse(input.TryTakeForSend(out _));

            input.SampleOnRenderFrame(default);             // 上行已清标记 = 下一渲染帧
            Assert.IsTrue(input.TryTakeForSend(out _), "新渲染帧应重新开闸");
            Assert.IsFalse(input.TryTakeForSend(out _));
        }

        [Test]
        public void 未采样帧不上行_被拦帧照常上行零意图()
        {
            var input = new InputService();
            input.SetSource(new FixedSource());

            Assert.IsFalse(input.TryTakeForSend(out _), "从未采样：不上行");

            input.RegisterBlocker(new IntentGate.BlockerKey("test", "被拦"), () => true);
            input.SampleOnRenderFrame(default);
            Assert.IsTrue(input.TryTakeForSend(out SimInputFrame blocked), "被拦帧也要照常上行零意图");
            Assert.AreEqual(0f, blocked.MoveX, 1e-6f, "拦截 = 空意图");
        }
    }
}
