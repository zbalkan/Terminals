using System;
using System.IO;
using System.Text;
using System.Xml.Serialization;

namespace Unified
{
    // Preserve the historical public overloads, XML encoding, stream ownership
    // and strict/forgiving error contracts while sharing the implementation.
    public class Serialize
    {
        public static object DeSerializeXML(MemoryStream memStream, Type type, bool ThrowException)
        {
            if (memStream.Position > 0 && memStream.CanSeek)
                memStream.Position = 0;

            return DeserializeCore(() => new XmlSerializer(type), () => memStream, false, ThrowException);
        }

        public static object DeSerializeXML(MemoryStream memStream, Type type)
        {
            return DeSerializeXML(memStream, type, false);
        }

        public static byte[] SerializeXMLAsBytes(object request)
        {
            using (MemoryStream stream = SerializeXML(request))
                return stream == null ? null : stream.ToArray();
        }

        public static void SerializeXMLToDisk(object request, string Filename)
        {
            SerializeXMLToDisk(request, Filename, new XmlSerializer(request.GetType()));
        }

        public static void SerializeXMLToDisk(object request, string Filename, XmlAttributeOverrides attributes)
        {
            SerializeXMLToDisk(request, Filename, new XmlSerializer(request.GetType(), attributes));
        }

        public static void SerializeXMLToDisk(object request, string Filename, XmlSerializer xmlSerializer)
        {
            // Keep the existing file-write contract; changing persistence policy
            // is outside this consolidation.
            if (File.Exists(Filename))
                File.Delete(Filename);
            File.WriteAllText(Filename, SerializeXMLAsString(request, xmlSerializer), Encoding.UTF8);
        }

        public static string SerializeXMLAsString(object request)
        {
            return SerializeXMLAsString(request, new XmlSerializer(request.GetType()));
        }

        public static string SerializeXMLAsString(object request, XmlSerializer serializer)
        {
            using (MemoryStream stream = SerializeXML(request, serializer))
                return stream == null ? null : Encoding.UTF8.GetString(stream.ToArray());
        }

        public static MemoryStream SerializeXML(object request)
        {
            return SerializeXML(request, new XmlSerializer(request.GetType()));
        }

        public static MemoryStream SerializeXML(object request, Type type, bool ThrowException)
        {
            return SerializeCore(request, () => new XmlSerializer(type), ThrowException);
        }

        public static MemoryStream SerializeXML(object request, XmlSerializer xmlSerializer)
        {
            return SerializeCore(request, () => xmlSerializer, false);
        }

        private static MemoryStream SerializeCore(object request, Func<XmlSerializer> createSerializer, bool throwException)
        {
            MemoryStream stream = null;
            try
            {
                XmlSerializer serializer = createSerializer();
                stream = new MemoryStream();
                serializer.Serialize(stream, request);
                return stream;
            }
            catch (Exception)
            {
                if (stream != null) stream.Dispose();
                if (throwException) throw;
                return null;
            }
        }

        public static object DeserializeXMLFromDisk(string Filename, Type type)
        {
            return DeserializeXMLFromDisk(Filename, type, new XmlSerializer(type));
        }

        public static object DeserializeXMLFromDisk(string Filename, Type type, XmlAttributeOverrides attributes)
        {
            return DeserializeXMLFromDisk(Filename, type, new XmlSerializer(type, attributes));
        }

        public static object DeserializeXMLFromDisk(string Filename, Type type, XmlSerializer xmlSerializer)
        {
            return File.Exists(Filename)
                ? DeSerializeXML(File.ReadAllText(Filename), xmlSerializer)
                : Activator.CreateInstance(type);
        }

        public static object DeSerializeXML(string envelope, Type type, bool ThrowException)
        {
            return DeserializeCore(() => new XmlSerializer(type),
                () => new MemoryStream(Encoding.UTF8.GetBytes(envelope)), true, ThrowException);
        }

        public static object DeSerializeXML(string envelope, Type type)
        {
            return DeSerializeXML(envelope, new XmlSerializer(type));
        }

        public static object DeSerializeXML(string envelope, XmlSerializer xmlSerializer)
        {
            return DeserializeCore(() => xmlSerializer,
                () => new MemoryStream(Encoding.UTF8.GetBytes(envelope)), true, false);
        }

        private static object DeserializeCore(Func<XmlSerializer> createSerializer,
            Func<MemoryStream> createStream, bool ownsStream, bool throwException)
        {
            MemoryStream stream = null;
            try
            {
                XmlSerializer serializer = createSerializer();
                stream = createStream();
                return serializer.Deserialize(stream);
            }
            catch (Exception)
            {
                if (throwException) throw;
                return null;
            }
            finally
            {
                if (ownsStream && stream != null) stream.Dispose();
            }
        }
    }
}
