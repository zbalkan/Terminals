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
