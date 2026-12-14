using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests
{
    [TestClass]
    public class ArchitectureTests
    {
        [AssemblyInitialize]
        public static void VerifyTestHostArchitecture(TestContext context)
        {
            string expected = Environment.GetEnvironmentVariable("TERMINALS_TEST_ARCH");
            if (string.IsNullOrEmpty(expected))
                return;

            Assert.IsTrue(expected == "x86" || expected == "x64", "Invalid expected architecture");
            Assert.AreEqual(expected == "x64", Environment.Is64BitProcess,
                "Actual test host architecture differs from the requested architecture.");
            Console.WriteLine("Verified test host architecture: " + (Environment.Is64BitProcess ? "x64" : "x86"));
        }
    }
}
