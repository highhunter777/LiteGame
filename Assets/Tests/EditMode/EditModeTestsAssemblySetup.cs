using NUnit.Framework;

namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// EditMode 程序集的**每轮起始复位**。
    /// </summary>
    [SetUpFixture]
    public sealed class EditModeTestsAssemblySetup
    {
        [OneTimeSetUp]
        public void ResetSharedStaticsBeforeSuite()
        {
            global::LiteFramework.Core.Logging.Log.ResetForTesting();
        }
    }
}
