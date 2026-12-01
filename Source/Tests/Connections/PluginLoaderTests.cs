using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals.Configuration;
using Terminals.Connections;

namespace Tests.Connections
{
    [TestClass]
    public class PluginLoaderTests : PluginBasedTests
    {
        private const string NO_PLUGIN_ERRORMESSAGE = "If no plugin is enabled, factories cant provide default protocol.";

        private static readonly Tuple<string, string>[] expectedPlugins = new Tuple<string, string>[]
            {
                new Tuple<string, string>("VNC", "Terminals.Plugins.Vnc"),
                new Tuple<string, string>("Citrix Workspace launcher and legacy ICA compatibility", "Terminals.Plugins.Ica"),
                new Tuple<string, string>("Putty", "Terminals.Plugins.Putty"),
                new Tuple<string, string>("HTTPS", "Terminals.Plugins.Web"),
                new Tuple<string, string>("RDP", "Terminals.Plugins.Rdp")
            };

        [TestMethod]
        public void NoEnabledPlugins_Load_ThrowsApplicationException()
        {
            var disabledPlugins = this.CreateAllAvailablePlugins();
            var loader = CreateLoader(disabledPlugins);
            
            Assert.ThrowsExactly<ApplicationException>(() => loader.Load(), NO_PLUGIN_ERRORMESSAGE);

        }

        [TestMethod]
        public void UnknownDisabledPlugin_Load_IgnoresWrongPath()
        {
            var disabled = new string[] { @"C:\PathTo\IncompatiblePluging.dll" };
            this.AssertAllPluginsAreLoaded(disabled);
        }


        [TestMethod]
        public void RetiredVmrcAssembly_IsExcludedFromDiscovery()
        {
            string folder = Path.Combine(PluginsLoader.FindBasePluginDirectory(), "Vmrc");
            Directory.CreateDirectory(folder);
            string staleAssembly = Path.Combine(folder, "Terminals.Plugins.Vmrc.dll");
            bool createdByTest = !File.Exists(staleAssembly);
            if (createdByTest)
                File.WriteAllText(staleAssembly, "Retired plugin assembly must never be inspected or loaded.");
            try
            {
                var loader = CreateLoader(new string[0]);
                Assert.IsFalse(loader.FindAvailablePlugins().Any(p =>
                    p.FullPath.Equals(staleAssembly, StringComparison.OrdinalIgnoreCase)));
                Assert.IsFalse(loader.Load().Any(p => p.PortName == "VMRC"));
            }
            finally
            {
                if (createdByTest)
                    File.Delete(staleAssembly);
            }
        }

        [TestMethod]
        public void FindAvailablePlugins_LoadsAllPlugins()
        {
            this.AssertAllPluginsAreLoaded(new string[0]);
        }

        private void AssertAllPluginsAreLoaded(string[] disabledPlugins)
        {
            var loader = CreateLoader(disabledPlugins);
            PluginDefinition[] loaded = loader.FindAvailablePlugins().ToArray();
            CollectionAssert.AreEquivalent(expectedPlugins.Select(e => e.Item2 + ".dll").ToArray(),
                loaded.Select(d => Path.GetFileName(d.FullPath)).ToArray(),
                "The isolated test deployment must contain exactly the expected first-party plugins.");
            bool allValid = expectedPlugins.All(e => this.AssertLoadedPlugins(e, loaded));
            Assert.IsTrue(allValid, "All plugins have to be listed by plugin properties in options dialog.");
        }

        internal static PluginsLoader CreateLoader(string[] disabledPlugins)
        {
            var mockSettings = new Mock<IPluginSettings>();
            mockSettings.SetupGet(s => s.DisabledPlugins).Returns(disabledPlugins);
            return new PluginsLoader(mockSettings.Object);
        }

        private bool AssertLoadedPlugins(Tuple<string, string> expected, IEnumerable<PluginDefinition> loadedDefinition)
        {
            string message = string.Format("Loaded Plugins'{0}'", expected.Item1);
            Console.WriteLine(message);
            PluginDefinition definition = loadedDefinition.FirstOrDefault(d => d.Description == expected.Item1);
            return definition != null && definition.FullPath.Contains(expected.Item2);
        }
    }
}
