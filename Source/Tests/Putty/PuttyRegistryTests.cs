using System;
using Microsoft.Win32;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Plugins.Putty;

namespace Tests.Putty
{
    [TestClass]
    public class PuttyRegistryTests
    {
        [TestMethod]
        public void LoadSessions_MissingKey_ReturnsEmpty()
        {
            string path = @"Software\Terminals.Tests." + Guid.NewGuid().ToString("N");
            Assert.AreEqual(0, PuttyRegistry.GetSessions(Registry.CurrentUser, path).Length);
        }

        [TestMethod]
        public void LoadSessions_IsolatedRegistryKey_ReturnsSortedSubkeys()
        {
            string path = @"Software\Terminals.Tests." + Guid.NewGuid().ToString("N");
            try
            {
                using (RegistryKey root = Registry.CurrentUser.CreateSubKey(path))
                {
                    using (root.CreateSubKey("Zulu")) { }
                    using (root.CreateSubKey("Alpha")) { }
                    using (root.CreateSubKey("Beta")) { }
                }
                CollectionAssert.AreEqual(new[] { "Alpha", "Beta", "Zulu" },
                    PuttyRegistry.GetSessions(Registry.CurrentUser, path));
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(path, false);
            }
        }
    }
}
