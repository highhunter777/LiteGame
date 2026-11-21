using NUnit.Framework;
using UnityEngine.InputSystem;
using LiteGame.Dev.Input;

namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// DevHotkey 文本收集契约：控制字符（退格 '\b'/回车 '\n'）不得进文本缓冲—— 真实 Windows 键路里退格伴随 WM_CHAR('\b') 文本事件。
    /// </summary>
    public sealed class DevHotkeyEditModeTests
    {
        private readonly object _owner = new object();

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(DevHotkey.SetTextInputActive(_owner, true), "文本输入被其他 owner 占用");
        }

        [TearDown]
        public void TearDown()
        {
            DevHotkey.SetTextInputActive(_owner, false);
        }

        [Test]
        public void 文本收集_控制字符不进缓冲()
        {
            Keyboard kb = Keyboard.current;
            Assume.That(kb, Is.Not.Null, "本机无键盘设备（无头环境跳过）");

            InputSystem.QueueTextEvent(kb, 'a');
            InputSystem.QueueTextEvent(kb, '\b');
            InputSystem.QueueTextEvent(kb, '\n');
            InputSystem.Update();

            Assert.AreEqual("a", DevHotkey.TakeTypedText(_owner));
        }
    }
}
