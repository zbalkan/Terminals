using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.CommandLine;

namespace Tests
{
    [TestClass]
    public class CommandLineParserTests
    {
        [TestMethod]
        public void HistoricalAliasesAndBooleanSuffixesArePreserved()
        {
            var args = new CommandLineArgs();
            var errors = new List<string>();
            Assert.IsTrue(CommandLineParser.ParseArguments(new[] { "/u:trm://host", "-v:server:3390",
                "/favs:a,b", "/config:C:\\config.xml", "/cred:credentials.xml", "/ff:favorites.xml",
                "/au+", "/c-", "/f", "/r:+" }, args, errors.Add));
            Assert.AreEqual(0, errors.Count);
            Assert.AreEqual("trm://host", args.url);
            Assert.AreEqual("server:3390", args.machine);
            Assert.AreEqual("a,b", args.favs);
            Assert.AreEqual("C:\\config.xml", args.configFile);
            Assert.AreEqual("credentials.xml", args.credentialsFile);
            Assert.AreEqual("favorites.xml", args.favoritesFile);
            Assert.IsTrue(args.AutomaticallyUpdate);
            Assert.IsFalse(args.console);
            Assert.IsTrue(args.fullscreen);
            Assert.IsTrue(args.reuse);
        }

        [TestMethod]
        public void DuplicateAliasesAndInvalidValuesDoNotOverwriteFirstValue()
        {
            var args = new CommandLineArgs();
            var errors = new List<string>();
            Assert.IsFalse(CommandLineParser.ParseArguments(new[] { "/v:first", "/machine:second",
                "/config:", "/console:true", "/F", "/r" }, args, errors.Add));
            Assert.AreEqual("first", args.machine);
            Assert.IsNull(args.configFile);
            Assert.IsFalse(args.console);
            Assert.IsFalse(args.fullscreen);
            Assert.IsTrue(args.reuse);
            Assert.AreEqual(4, errors.Count);
        }

        [TestMethod]
        public void ResponseFileSupportsCommentsQuotedPathsAndNestedArguments()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, "# comment\n/config:\"C:\\some directory\\config.xml\" /f");
                var args = new CommandLineArgs();
                var errors = new List<string>();
                Assert.IsTrue(CommandLineParser.ParseArguments(new[] { "@" + path }, args, errors.Add));
                Assert.AreEqual("C:\\some directory\\config.xml", args.configFile);
                Assert.IsTrue(args.fullscreen);
                Assert.AreEqual(0, errors.Count);
            }
            finally { File.Delete(path); }
        }
    }
}
