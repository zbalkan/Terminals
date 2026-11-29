using System;
using System.IO;
using System.Text;
using System.Xml.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Unified;

namespace Tests
{
    [TestClass]
    public class XmlSerializationTests
    {
        public class Sample
        {
            public string Text { get; set; }
        }

        [TestMethod]
        public void SerializationUsesUnchangedXmlSerializerRepresentation()
        {
            var value = new Sample { Text = "õ & < >" };
            var serializer = new XmlSerializer(typeof(Sample));
            using (var expected = new MemoryStream())
            {
                serializer.Serialize(expected, value);
                CollectionAssert.AreEqual(expected.ToArray(), Serialize.SerializeXMLAsBytes(value));
                Assert.AreEqual(Encoding.UTF8.GetString(expected.ToArray()), Serialize.SerializeXMLAsString(value));
            }
        }

        [TestMethod]
        public void CallerOwnedStreamIsRewoundAndRemainsOpen()
        {
            using (MemoryStream stream = Serialize.SerializeXML(new Sample { Text = "sample" }))
            {
                Assert.IsTrue(stream.Position > 0);
                var value = (Sample)Serialize.DeSerializeXML(stream, typeof(Sample), true);
                Assert.AreEqual("sample", value.Text);
                Assert.IsTrue(stream.CanRead);
            }
        }

        [TestMethod]
        public void StrictAndForgivingDeserializationRemainDistinct()
        {
            const string malformed = "<Sample>";
            Assert.IsNull(Serialize.DeSerializeXML(malformed, typeof(Sample)));
            Assert.IsNull(Serialize.DeSerializeXML(malformed, typeof(Sample), false));
            Assert.ThrowsExactly<InvalidOperationException>(() => Serialize.DeSerializeXML(malformed, typeof(Sample), true));
        }

        [TestMethod]
        public void MissingFileReturnsNewInstance()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml");
            Assert.IsInstanceOfType<Sample>(Serialize.DeserializeXMLFromDisk(path, typeof(Sample)));
        }
    }
}
