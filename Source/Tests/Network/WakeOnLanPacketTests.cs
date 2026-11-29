using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Network;

namespace Tests.Network
{
    [TestClass]
    public class WakeOnLanPacketTests
    {
        [TestMethod]
        public void PacketContainsSynchronizationAndSixteenMacCopies()
        {
            string normalized;
            byte[] payload = WakeOnLanPacket.Create("01-23-45-67-89-ab", out normalized);
            Assert.AreEqual("0123456789AB", normalized);
            Assert.AreEqual(102, payload.Length);
            for (int i = 0; i < 6; i++) Assert.AreEqual((byte)255, payload[i]);
            byte[] mac = { 1, 35, 69, 103, 137, 171 };
            for (int i = 6; i < payload.Length; i++) Assert.AreEqual(mac[(i - 6) % 6], payload[i]);
        }

        [TestMethod]
        public void InvalidAddressIsRejected()
        {
            Assert.ThrowsExactly<ArgumentException>(() => WakeOnLanPacket.Create("12:34", out _));
        }
    }
}
