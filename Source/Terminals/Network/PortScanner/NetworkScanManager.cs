using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Terminals.Configuration;
using Terminals.Connections;
using Terminals.Network;

namespace Terminals.Scanner
{
    // Called from the UI context. Only one scan may run at a time.
    internal class NetworkScanManager
    {
        internal event Action<NetworkScanResult> OnAddressScanHit;
        internal event Action OnAddressScanFinished;

        private CancellationTokenSource cancellation;
        private readonly ConnectionManager connectionManager;

        internal int AllAddressesToScan { get; private set; }
        internal int DoneAddressScans { get; private set; }
        internal bool ScanIsRunning { get { return this.cancellation != null; } }

        public NetworkScanManager(ConnectionManager connectionManager)
        {
            this.connectionManager = connectionManager;
        }

        internal async Task<bool> StartScan(string a, string b, string c, string first, string last, List<int> ports)
        {
            if (this.ScanIsRunning)
                return false;

            byte x, y, z, start, end;
            if (!byte.TryParse(a, out x) || !byte.TryParse(b, out y) || !byte.TryParse(c, out z) ||
                !byte.TryParse(first, out start) || !byte.TryParse(last, out end) || start > end)
                throw new ArgumentException("Invalid IPv4 scan range.");

            this.AllAddressesToScan = end - start + 1;
            this.DoneAddressScans = 0;
            using (var source = new CancellationTokenSource())
            {
                this.cancellation = source;
                CancellationToken token = source.Token;
                try
                {
                    for (int suffix = start; suffix <= end; suffix++)
                    {
                        token.ThrowIfCancellationRequested();
                        var address = new IPAddress(new byte[] { x, y, z, (byte)suffix });
                        var results = await Task.Run(() => this.ScanAddress(address, ports, token), token);
                        foreach (var result in results)
                        {
                            token.ThrowIfCancellationRequested();
                            this.OnAddressScanHit?.Invoke(result);
                        }
                        token.ThrowIfCancellationRequested();
                        this.DoneAddressScans++;
                        this.OnAddressScanFinished?.Invoke();
                    }

                    token.ThrowIfCancellationRequested();
                    return true;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return false;
                }
                finally
                {
                    this.cancellation = null;
                }
            }
        }

        internal void StopScan()
        {
            this.cancellation?.Cancel();
        }

        private async Task<List<NetworkScanResult>> ScanAddress(IPAddress address, List<int> ports, CancellationToken token)
        {
            var results = new List<NetworkScanResult>();
            var timeout = TimeSpan.FromSeconds(Settings.Instance.PortScanTimeoutSeconds);
            var detector = new ServiceDetector(this.connectionManager);
            string hostName = null;
            foreach (int port in ports)
            {
                token.ThrowIfCancellationRequested();
                if (!await TcpConnectScanner.IsOpenAsync(address, port, timeout, token).ConfigureAwait(false))
                    continue;

                if (hostName == null)
                {
                    try { hostName = Dns.GetHostEntry(address).HostName; }
                    catch (SocketException) { hostName = address.ToString(); }
                }

                token.ThrowIfCancellationRequested();
                try
                {
                    results.Add(new NetworkScanResult
                    {
                        IPAddress = address.ToString(),
                        HostName = hostName,
                        Port = port,
                        ServiceName = detector.ResolveServiceName(address.ToString(), port)
                    });
                }
                catch (Exception exception)
                {
                    Logging.Error("Unable to identify service on open port.", exception);
                }
            }

            return results;
        }
    }
}
