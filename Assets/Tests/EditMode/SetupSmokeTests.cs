using NUnit.Framework;
using ProjectJ.Core;

namespace ProjectJ.Tests.EditMode
{
    public class SetupSmokeTests
    {
        [Test]
        public void CoreAssembly_IsReferencedByEditModeTests()
        {
            Assert.AreEqual(CoreAssembly.Name, typeof(CoreAssembly).Assembly.GetName().Name);
        }
    }
}
