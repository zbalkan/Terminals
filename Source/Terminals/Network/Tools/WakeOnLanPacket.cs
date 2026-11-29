using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Terminals.Network
{
    internal static class WakeOnLanPacket
    {
        internal static byte[] Create(string address, out string normalizedAddress)
        {
            // Preserve the supported separator-tolerant MAC input contract.
            string hex = Regex.Replace(address ?? string.Empty, "[^0-9A-Fa-f]", "");
            if (hex.Length != 12)
                throw new ArgumentException("MAC address must contain 12 hexadecimal digits.", nameof(address));

            normalizedAddress = hex.ToUpperInvariant();
            var mac = new byte[6];
            for (int i = 0; i < mac.Length; i++)
                mac[i] = byte.Parse(hex.Substring(2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

            // Wake-on-LAN synchronization sequence followed by sixteen copies of the MAC.
            var payload = new byte[102];
            for (int i = 0; i < 6; i++) payload[i] = 0xff;
            for (int offset = 6; offset < payload.Length; offset += mac.Length)
                Buffer.BlockCopy(mac, 0, payload, offset, mac.Length);
            return payload;
        }

        internal static int Send(byte[] payload)
        {
            using (var client = new UdpClient(AddressFamily.InterNetwork))
            {
                client.EnableBroadcast = true;
                return client.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, 7));
            }
        }
    }
}
