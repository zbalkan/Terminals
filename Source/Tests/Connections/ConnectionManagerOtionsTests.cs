using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Common.Connections;
using Terminals.Connections.ICA;
using Terminals.Connections.VNC;
using Terminals.Data;
using Terminals.Plugins.Putty;

namespace Tests.Connections
{
    [TestClass]
    public class ConnectionManagerOtionsTests
    {
        public TestContext TestContext { get; set; }

        [TestMethod]
        public void NullCurrentOptionsRdpProtocol_UpdateProtocolPropertiesByProtocol_ReturnsRdpOptions()
        {
            var returned = TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(KnownConnectionConstants.RDP, null);
            Assert.IsInstanceOfType(returned, typeof(RdpOptions), "When creating new favorite, the options arent set yet.");
        }
        
        [TestMethod]
        public void RdpSecurity_NewOptions_EnableNlaByDefault()
        {
            var options = (RdpOptions)TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(KnownConnectionConstants.RDP, null);
            Assert.IsTrue(options.Security.EnableNLAAuthentication);
            Assert.IsTrue(new Terminals.FavoriteConfigurationElement().EnableNLAAuthentication);
        }

        [TestMethod]
        public void RdpSecurity_ExplicitlyDisabledNla_IsPreservedByCopyAndXmlSerialization()
        {
            var options = new RdpOptions();
            options.Security.EnableNLAAuthentication = false;
            Assert.IsFalse(((RdpOptions)options.Copy()).Security.EnableNLAAuthentication);
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(RdpOptions));
            using (var stream = new System.IO.MemoryStream())
            {
                serializer.Serialize(stream, options);
                stream.Position = 0;
                Assert.IsFalse(((RdpOptions)serializer.Deserialize(stream)).Security.EnableNLAAuthentication);
            }
        }

        [TestMethod]
        public void RdpOptions_NewOptions_UseApprovedDefaults()
        {
            var options = (RdpOptions)TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(KnownConnectionConstants.RDP, null);
            Assert.IsTrue(options.Security.EnableNLAAuthentication);
            Assert.AreEqual(2, options.Security.EffectiveAuthenticationLevel);
            Assert.IsTrue(options.Redirect.Clipboard);
            Assert.AreEqual(0, options.Redirect.Drives.Count);
            Assert.IsFalse(options.Redirect.Devices);
            Assert.IsFalse(options.Redirect.Ports);
            Assert.IsFalse(options.Redirect.Printers);
            Assert.IsFalse(options.Redirect.SmartCards);
            Assert.AreEqual(Terminals.RemoteSounds.DontPlay, options.Redirect.Sounds);
            Assert.AreEqual(60, options.TimeOuts.ConnectionTimeout);
            Assert.AreEqual(60, options.TimeOuts.OverallTimeout);
            Assert.AreEqual(10, options.TimeOuts.ShutdownTimeout);
            Assert.AreEqual(240, options.TimeOuts.IdleTimeout);
            Assert.IsTrue(options.UserInterface.EnableCompression);
            Assert.IsTrue(options.UserInterface.BitmapPeristence);
            Assert.IsTrue(options.UserInterface.EnableFontSmoothing);
        }

        [TestMethod]
        public void SshOptions_NewOptions_UseApprovedDefaults()
        {
            var options = (SshOptions)TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(SshConnectionPlugin.SSH, null);
            Assert.AreEqual(SshVersion.SshVersion2, options.SshVersion);
            Assert.IsFalse(options.EnablePagentAuthentication);
            Assert.IsFalse(options.EnablePagentForwarding);
            Assert.IsFalse(options.X11Forwarding);
            Assert.IsFalse(options.EnableCompression);
            Assert.IsFalse(options.Verbose);
        }

        [DataTestMethod]
        [DataRow(-1, false, -1)]
        [DataRow(-1, true, 2)]
        [DataRow(0, false, 0)]
        [DataRow(1, false, 1)]
        [DataRow(2, true, 2)]
        public void RdpAuthentication_CopyAndXmlPreservePolicy(int level, bool legacy, int expected)
        {
            var options = new RdpOptions();
            options.Security.ServerAuthenticationLevel = level;
            options.Security.EnableTLSAuthentication = legacy;
            Assert.AreEqual(expected, ((RdpOptions)options.Copy()).Security.EffectiveAuthenticationLevel);
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(RdpOptions));
            using (var stream = new System.IO.MemoryStream())
            {
                serializer.Serialize(stream, options);
                stream.Position = 0;
                Assert.AreEqual(expected, ((RdpOptions)serializer.Deserialize(stream)).Security.EffectiveAuthenticationLevel);
            }
        }

        [DataTestMethod]
        [DataRow("", -1)]
        [DataRow("<EnableTLSAuthentication>false</EnableTLSAuthentication>", -1)]
        [DataRow("<EnableTLSAuthentication>true</EnableTLSAuthentication>", 2)]
        public void HistoricalRdpXml_OmittedNewDefaults_PreservesPreviousBehaviour(string tls, int expected)
        {
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(RdpOptions));
            using (var reader = new System.IO.StringReader("<RdpOptions><Security>" + tls + "</Security></RdpOptions>"))
            {
                var options = (RdpOptions)serializer.Deserialize(reader);
                Assert.AreEqual(-1, options.Security.ServerAuthenticationLevel);
                Assert.AreEqual(expected, options.Security.EffectiveAuthenticationLevel);
                Assert.IsTrue(options.Security.EnableNLAAuthentication);
                Assert.IsFalse(options.UserInterface.EnableCompression);
                Assert.IsFalse(options.UserInterface.BitmapPeristence);
                Assert.IsFalse(options.UserInterface.EnableFontSmoothing);
                Assert.AreEqual(600, options.TimeOuts.ConnectionTimeout);
                Assert.AreEqual(600, options.TimeOuts.OverallTimeout);
            }
            Assert.AreEqual(-1, new Terminals.FavoriteConfigurationElement().ServerAuthenticationLevel);
        }

        [TestMethod]
        public void HistoricalSshXml_OmittedVersion_PreservesNegotiation()
        {
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(SshOptions));
            using (var reader = new System.IO.StringReader("<SshOptions />"))
                Assert.AreEqual(SshVersion.SshNegotiate, ((SshOptions)serializer.Deserialize(reader)).SshVersion);
        }

        [TestMethod]
        public void ExistingProtocolOptions_AreNotReplacedByDefaults()
        {
            var rdp = new RdpOptions();
            rdp.Security.EnableNLAAuthentication = false;
            rdp.TimeOuts.ConnectionTimeout = 30;
            Assert.AreSame(rdp, TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(KnownConnectionConstants.RDP, rdp));
            Assert.IsFalse(rdp.Security.EnableNLAAuthentication);
            Assert.AreEqual(30, rdp.TimeOuts.ConnectionTimeout);

            var ssh = new SshOptions { EnablePagentAuthentication = true, SshVersion = SshVersion.SshVersion2 };
            Assert.AreSame(ssh, TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(SshConnectionPlugin.SSH, ssh));
            Assert.IsTrue(ssh.EnablePagentAuthentication);
            Assert.AreEqual(SshVersion.SshVersion2, ssh.SshVersion);
        }

        [DataTestMethod]
        [DataRow(-1)]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void RdpOptions_LegacyConfigurationRoundTrip_PreservesExplicitDefaults(int level)
        {
            var original = new RdpOptions();
            original.Security.EnableNLAAuthentication = false;
            original.Security.EnableTLSAuthentication = true;
            original.Security.ServerAuthenticationLevel = level;
            original.Redirect.Clipboard = false;
            original.Redirect.Printers = true;
            original.UserInterface.EnableCompression = true;
            original.UserInterface.EnableFontSmoothing = true;
            original.TimeOuts.ConnectionTimeout = 30;
            original.TimeOuts.OverallTimeout = 60;
            original.TimeOuts.IdleTimeout = 45;

            var gatewayCredential = new Moq.Mock<IGuardedCredential>();
            gatewayCredential.SetupGet(p => p.Domain).Returns(string.Empty);
            gatewayCredential.SetupGet(p => p.UserName).Returns(string.Empty);
            var gatewaySecurity = new Moq.Mock<IGuardedSecurity>();
            var credentialsFactory = new Moq.Mock<IGuardedCredentialFactory>();
            credentialsFactory.Setup(p => p.CreateCredential(Moq.It.IsAny<ICredentialBase>()))
                .Returns(gatewayCredential.Object);
            credentialsFactory.Setup(p => p.CreateSecurityOptoins(Moq.It.IsAny<ISecurityOptions>()))
                .Returns(gatewaySecurity.Object);

            var legacy = new Terminals.FavoriteConfigurationElement();
            var favorite = new Moq.Mock<IFavorite>();
            favorite.SetupGet(p => p.ProtocolProperties).Returns(original);
            IOptionsConverter converter = TestConnectionManager.Instance.GetOptionsConverterFactory(KnownConnectionConstants.RDP).CreatOptionsConverter();
            converter.ToConfigFavorite(new OptionsConversionContext(credentialsFactory.Object, favorite.Object, legacy));

            var restored = new RdpOptions();
            favorite.SetupGet(p => p.ProtocolProperties).Returns(restored);
            converter.FromConfigFavorite(new OptionsConversionContext(credentialsFactory.Object, favorite.Object, legacy));

            Assert.IsFalse(restored.Security.EnableNLAAuthentication);
            Assert.IsTrue(restored.Security.EnableTLSAuthentication);
            Assert.AreEqual(level, restored.Security.ServerAuthenticationLevel);
            Assert.IsFalse(restored.Redirect.Clipboard);
            Assert.IsTrue(restored.Redirect.Printers);
            Assert.IsTrue(restored.UserInterface.EnableCompression);
            Assert.IsTrue(restored.UserInterface.EnableFontSmoothing);
            Assert.AreEqual(30, restored.TimeOuts.ConnectionTimeout);
            Assert.AreEqual(60, restored.TimeOuts.OverallTimeout);
            Assert.AreEqual(45, restored.TimeOuts.IdleTimeout);
        }

        [TestMethod]
        public void SshOptions_LegacyConfigurationRoundTrip_PreservesExplicitDefaults()
        {
            var original = new SshOptions
            {
                SessionName = "custom-session",
                Verbose = true,
                EnablePagentAuthentication = true,
                EnablePagentForwarding = false,
                X11Forwarding = true,
                EnableCompression = true,
                SshVersion = SshVersion.SshVersion2
            };

            var legacy = new Terminals.FavoriteConfigurationElement();
            var favorite = new Moq.Mock<IFavorite>();
            favorite.SetupGet(p => p.ProtocolProperties).Returns(original);
            IOptionsConverter converter = TestConnectionManager.Instance.GetOptionsConverterFactory(SshConnectionPlugin.SSH).CreatOptionsConverter();
            converter.ToConfigFavorite(new OptionsConversionContext(null, favorite.Object, legacy));

            var restored = new SshOptions();
            favorite.SetupGet(p => p.ProtocolProperties).Returns(restored);
            converter.FromConfigFavorite(new OptionsConversionContext(null, favorite.Object, legacy));

            Assert.AreEqual(original.SessionName, restored.SessionName);
            Assert.AreEqual(original.Verbose, restored.Verbose);
            Assert.AreEqual(original.EnablePagentAuthentication, restored.EnablePagentAuthentication);
            Assert.AreEqual(original.EnablePagentForwarding, restored.EnablePagentForwarding);
            Assert.AreEqual(original.X11Forwarding, restored.X11Forwarding);
            Assert.AreEqual(original.EnableCompression, restored.EnableCompression);
            Assert.AreEqual(original.SshVersion, restored.SshVersion);
        }

        [TestMethod]
        public void UnknownProtocol_UpdateProtocolPropertiesByProtocol_ReturnsEmptyOptions()
        {
            var returned = TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol("UnknonwProtocol", new TelnetOptions());
            Assert.IsInstanceOfType(returned, typeof(EmptyOptions), "There is no option, how to switch the properties.");
        }
        
        [TestMethod]
        public void NotChanged_UpdateProtocolPropertiesByProtocol_ReturnsExpectedOptions()
        {
            var testData = new[]
            {
                new Tuple<string, ProtocolOptions>(KnownConnectionConstants.RDP, new RdpOptions()),
                new Tuple<string, ProtocolOptions>(VncConnectionPlugin.VNC, new VncOptions()),
                new Tuple<string, ProtocolOptions>(TelnetConnectionPlugin.TELNET, new TelnetOptions()),
                new Tuple<string, ProtocolOptions>(SshConnectionPlugin.SSH, new SshOptions()),
                new Tuple<string, ProtocolOptions>(KnownConnectionConstants.HTTPS, new WebOptions()),
                new Tuple<string, ProtocolOptions>(ICAConnectionPlugin.ICA_CITRIX, new ICAOptions()),
                new Tuple<string, ProtocolOptions>(KnownConnectionConstants.CITRIX_WORKSPACE, new CitrixWorkspaceOptions())
            };

            var allValid = testData.All(this.AssertTheSameInstance);
            Assert.IsTrue(allValid, "All protocols have to reflect related protocol.");
        }

        private bool AssertTheSameInstance(Tuple<string, ProtocolOptions> testCase)
        {
            ProtocolOptions returned = TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(testCase.Item1, testCase.Item2);
            string expected = testCase.Item2.GetType().Name;
            string returnedType = returned.GetType().Name;
            ReportChangedOptions(testCase.Item1, expected, returnedType);
            return returned.GetType().FullName == testCase.Item2.GetType().FullName;  
        }

        [TestMethod]
        public void Changed_UpdateProtocolPropertiesByProtocol_ReturnsExpectedType()
        {
            var testData = new[]
            {
                new Tuple<string, Type>(KnownConnectionConstants.RDP, typeof(RdpOptions)),
                new Tuple<string, Type>(VncConnectionPlugin.VNC, typeof(VncOptions)),
                new Tuple<string, Type>(TelnetConnectionPlugin.TELNET, typeof(TelnetOptions)),
                new Tuple<string, Type>(SshConnectionPlugin.SSH, typeof(SshOptions)),
                new Tuple<string, Type>(KnownConnectionConstants.HTTPS, typeof(WebOptions)),
                new Tuple<string, Type>(ICAConnectionPlugin.ICA_CITRIX, typeof(ICAOptions)),
                new Tuple<string, Type>(KnownConnectionConstants.CITRIX_WORKSPACE, typeof(CitrixWorkspaceOptions))
            };

            var allValid = testData.All(this.AssertOptions);
            Assert.IsTrue(allValid, "All protocols have to reflect related protocol.");
        }

        private bool AssertOptions(Tuple<string, Type> testCase)
        {
            // No protocol uses EmptyOptions, so it is used as change from something else
            var returned = TestConnectionManager.Instance.UpdateProtocolPropertiesByProtocol(testCase.Item1, new EmptyOptions());
            ReportCreated(returned, testCase);
            return returned.GetType().FullName == testCase.Item2.FullName;
        }

        private void ReportCreated(ProtocolOptions returned, Tuple<string, Type> testCase)
        {
            string returnedType = returned.GetType().Name;
            string protocol = testCase.Item1;
            string expected = testCase.Item2.Name;
            this.ReportChangedOptions(protocol, expected, returnedType);
        }

        private void ReportChangedOptions(string protocol, string expected, string returned)
        {
            const string FORMAT = "For protocol {0}: Expected {1} Returned {2}";
            string message = string.Format(FORMAT, protocol, expected, returned);
            this.TestContext.WriteLine(message);
        }
    }
}
