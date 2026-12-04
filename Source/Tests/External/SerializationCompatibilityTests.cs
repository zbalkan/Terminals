using System;
using System.IO;
using System.Text;
using System.Xml.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Unified;

namespace Tests.External
{
    [TestClass]
    public class SerializationCompatibilityTests
    {
        [TestMethod]
        public void XmlByteAndTextSerialization_PreserveUtf8Content()
        {
            const string value = "Connection Ω & <local>";
            string xml = Serialize.SerializeXMLAsString(value);
            byte[] bytes = Serialize.SerializeXMLAsBytes(value);

            Assert.IsNotNull(xml);
            Assert.IsNotNull(bytes);
            Assert.AreEqual(xml, Encoding.UTF8.GetString(bytes));
            Assert.AreEqual(value, Serialize.DeSerializeXML(xml, typeof(string)) as string);
        }

        [TestMethod]
        public void FailedXmlSerializationPreservesExistingFile()
        {
            string path = Path.GetTempFileName();
            try
            {
                const string original = "Previously saved credential data";
                Serialize.SerializeXMLToDisk(original, path);
                byte[] originalBytes = File.ReadAllBytes(path);
                Assert.AreEqual(original, Serialize.DeserializeXMLFromDisk(path, typeof(string)));

                bool failureReported = false;
                try
                {
                    Serialize.SerializeXMLToDisk("Invalid for this serializer", path, new XmlSerializer(typeof(int)));
                }
                catch (InvalidOperationException)
                {
                    failureReported = true;
                }

                CollectionAssert.AreEqual(originalBytes, File.ReadAllBytes(path),
                    "A failed save must preserve the previous file");
                Assert.IsTrue(failureReported, "A failed save must report the error");
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
