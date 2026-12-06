using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Terminals.Scanner;
using Tests.Connections;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Network;

namespace Tests.Network
{
    [TestClass]
    public class TcpConnectScannerTests
    {
        [TestMethod]
        public void ListenerReportsOpen()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                bool open = TcpConnectScanner.IsOpenAsync(
                    IPAddress.Loopback, port, TimeSpan.FromSeconds(2), CancellationToken.None)
                    .GetAwaiter().GetResult();
                Assert.IsTrue(open);
            }
            finally
            {
                listener.Stop();
            }
        }

        [TestMethod]
        public void ClosedPortReportsNotOpen()
        {
            int port;
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                port = ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }
            bool open = TcpConnectScanner.IsOpenAsync(
                IPAddress.Loopback, port, TimeSpan.FromSeconds(2), CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert.IsFalse(open);
        }

        [TestMethod]
        public void CancelledScanThrowsCancellation()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.ThrowsExactly<OperationCanceledException>(() =>
                    TcpConnectScanner.IsOpenAsync(
                        IPAddress.Loopback, 443, TimeSpan.FromSeconds(2), cancellation.Token)
                    .GetAwaiter().GetResult());
            }
        }

        [TestMethod]
        public async Task DiscoveryScan_CompletesEachAddressExactlyOnce()
        {
            var manager = new NetworkScanManager(TestConnectionManager.Instance);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                int finished = 0;
                var results = new List<NetworkScanResult>();
                manager.OnAddressScanFinished += () => finished++;
                manager.OnAddressScanHit += results.Add;

                Assert.IsTrue(await manager.StartScan("127", "0", "0", "1", "2", new List<int> { port }));
                Assert.AreEqual(2, manager.DoneAddressScans);
                Assert.AreEqual(2, finished);
                Assert.AreEqual(1, results.Count);
                Assert.AreEqual("127.0.0.1", results[0].IPAddress);
                Assert.AreEqual(port, results[0].Port);
                Assert.IsFalse(manager.ScanIsRunning);
            }
            finally
            {
                listener.Stop();
            }
        }

        [TestMethod]
        public async Task DiscoveryScan_CancelledScanDrainsBeforeRestart()
        {
            var manager = new NetworkScanManager(TestConnectionManager.Instance);
            Action stop = manager.StopScan;
            manager.OnAddressScanFinished += stop;
            Assert.IsFalse(await manager.StartScan("127", "0", "0", "1", "3", new List<int>()));
            Assert.AreEqual(1, manager.DoneAddressScans);
            Assert.IsFalse(manager.ScanIsRunning);

            manager.OnAddressScanFinished -= stop;
            Assert.IsTrue(await manager.StartScan("127", "0", "0", "1", "2", new List<int>()));
            Assert.AreEqual(2, manager.DoneAddressScans);
            Assert.IsFalse(manager.ScanIsRunning);
        }

        [TestMethod]
        public void InvalidPortIsRejected()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                TcpConnectScanner.IsOpenAsync(
                    IPAddress.Loopback, 0, TimeSpan.FromSeconds(2), CancellationToken.None)
                .GetAwaiter().GetResult());
        }
    }
}
