using System;
using System.ComponentModel;
using System.Drawing;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace Terminals.Network
{
    internal partial class Ping : UserControl
    {
        private readonly byte[] buffer = Encoding.ASCII.GetBytes(new string('.', 32));
        private readonly PingOptions packetOptions = new PingOptions(50, true);
        private readonly PingSampleHistory history = new PingSampleHistory(600);
        private ChartArea chartArea;
        private Series latencySeries;
        private Series averageSeries;
        private Point? panOrigin;
        private System.Net.NetworkInformation.Ping pingSender;
        private System.Windows.Forms.Timer sendTimer;
        private System.Windows.Forms.Timer graphTimer;
        private IPAddress destinationAddress;
        private string destination = string.Empty;
        private string hostName = string.Empty;
        private long counter;
        private int requestVersion;
        private bool resolving;
        private bool pingRunning;
        private bool pingReady;
        private bool graphDirty;

        internal Ping()
        {
            InitializeComponent();
            dataGridView1.DataSource = history.Rows;
            ButtonStop.Enabled = false;
            InitializeGraph();
            Disposed += (sender, args) => StopPing(false);
        }

        internal static IPAddress SelectPingAddress(IPAddress[] addresses)
        {
            if (addresses == null || addresses.Length == 0)
                throw new ArgumentException("DNS returned no addresses.", nameof(addresses));
            return addresses[0];
        }

        private void Ping_Load(object sender, EventArgs e)
        {
            TextHost.Focus();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            StopPing(false);
            base.OnHandleDestroyed(e);
        }

        internal void ForcePing(string host)
        {
            TextHost.Text = host;
            ButtonStart.PerformClick();
        }

        private async void ButtonStart_Click(object sender, EventArgs e)
        {
            if (IsDisposed || pingRunning || resolving) return;

            string host = TextHost.Text.Trim();
            if (host.Length == 0)
            {
                TextHost.Focus();
                return;
            }

            TextHost.Text = host;
            ButtonStart.Enabled = false;
            ButtonStop.Enabled = true;
            TextHost.Enabled = false;
            resolving = true;
            int version = ++requestVersion;

            try
            {
                // Name resolution must never block WinForms' UI message pump.
                IPAddress[] addresses = await Dns.GetHostAddressesAsync(host);
                if (IsDisposed || version != requestVersion) return;
                destinationAddress = SelectPingAddress(addresses);
                destination = destinationAddress.ToString();

                IPAddress literal;
                hostName = IPAddress.TryParse(host, out literal)
                    ? destination : (await Dns.GetHostEntryAsync(host)).HostName;
                if (IsDisposed || version != requestVersion) return;

                history.Clear();
                ResetChartZoom();
                counter = 1;
                graphDirty = true;
                UpdateGraph();

                pingSender = new System.Net.NetworkInformation.Ping();
                pingRunning = true;
                pingReady = true;
                sendTimer = new System.Windows.Forms.Timer { Interval = (int)DelayNumericUpDown.Value };
                sendTimer.Tick += SendTimer_Tick;
                graphTimer = new System.Windows.Forms.Timer { Interval = 300 };
                graphTimer.Tick += GraphTimer_Tick;
                sendTimer.Start();
                graphTimer.Start();
                SendPingAsync(version);
            }
            catch (Exception exception)
            {
                if (!IsDisposed && version == requestVersion)
                {
                    Logging.Info("Unable to initialize ping.", exception);
                    MessageBox.Show(this, "Unable to ping " + host + ": " + exception.Message,
                        "Ping Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed && version == requestVersion)
                {
                    resolving = false;
                    if (!pingRunning)
                        ResetForm();
                }
            }
        }

        private void SendTimer_Tick(object sender, EventArgs e)
        {
            if (!pingRunning || !pingReady) return;
            int interval = (int)DelayNumericUpDown.Value;
            if (sendTimer.Interval != interval)
                sendTimer.Interval = interval;
            SendPingAsync(requestVersion);
        }

        private void GraphTimer_Tick(object sender, EventArgs e)
        {
            if (graphDirty)
                UpdateGraph();
        }

        private async void SendPingAsync(int version)
        {
            if (!pingRunning || !pingReady || IsDisposed || pingSender == null) return;
            pingReady = false;
            try
            {
                // Await resumes on the WinForms synchronization context.
                PingReply reply = await pingSender.SendPingAsync(destinationAddress, 4000, buffer, packetOptions);
                if (!pingRunning || version != requestVersion || IsDisposed) return;
                PingReplyData sample;
                if (reply.Status == IPStatus.Success)
                {
                    sample = new PingReplyData(counter++, "Reply from: ", hostName, destination,
                        reply.Buffer.Length, reply.Options == null ? 0 : reply.Options.Ttl,
                        reply.RoundtripTime);
                }
                else
                {
                    string status = reply.Status == IPStatus.TimedOut ? "Request timed out."
                        : reply.Status == IPStatus.DestinationHostUnreachable
                            ? "Destination host unreachable." : reply.Status.ToString();
                    sample = new PingReplyData(counter++, status, string.Empty, string.Empty, 0, 0, 0);
                }

                history.Add(sample);
                if (dataGridView1.Rows.Count > 0)
                    dataGridView1.FirstDisplayedScrollingRowIndex = dataGridView1.Rows.Count - 1;
                graphDirty = true;
            }
            catch (Exception exception)
            {
                if (pingRunning && version == requestVersion && !IsDisposed)
                    Logging.Info("Ping request failed.", exception);
            }
            finally
            {
                if (version == requestVersion && pingRunning)
                    pingReady = true;
            }
        }

        private void ButtonStop_Click(object sender, EventArgs e)
        {
            StopPing(true);
        }

        private void StopPing(bool resetControls)
        {
            ++requestVersion;
            resolving = false;
            pingRunning = false;
            pingReady = false;
            if (sendTimer != null)
            {
                sendTimer.Stop();
                sendTimer.Dispose();
                sendTimer = null;
            }
            if (graphTimer != null)
            {
                graphTimer.Stop();
                graphTimer.Dispose();
                graphTimer = null;
            }
            if (pingSender != null)
            {
                pingSender.Dispose();
                pingSender = null;
            }
            if (resetControls && !IsDisposed && !Disposing)
            {
                if (graphDirty) UpdateGraph();
                ResetForm();
            }
        }

        private void TextHost_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == '\r')
            {
                e.Handled = true;
                if (!pingRunning && !resolving)
                    ButtonStart.PerformClick();
            }
        }

        private void ResetForm()
        {
            ButtonStart.Enabled = true;
            ButtonStop.Enabled = false;
            TextHost.Enabled = true;
            TextHost.Focus();
            TextHost.SelectAll();
        }

        // Graph rendering is limited to the recent, bounded history and coalesced at 300 ms.
        private void InitializeGraph()
        {
            chartArea = new ChartArea("Latency");
            DiagnosticChartAppearance.Configure(chartArea);
            ResultsChart.ChartAreas.Add(chartArea);
            ResultsChart.Titles.Add("Ping results");
            ResultsChart.Legends.Add(new Legend());
            latencySeries = new Series("Latency") { ChartArea = chartArea.Name,
                ChartType = SeriesChartType.Line, Color = Color.Blue,
                MarkerStyle = MarkerStyle.Circle, MarkerColor = Color.White, MarkerBorderColor = Color.Blue };
            averageSeries = new Series("Average") { ChartArea = chartArea.Name,
                ChartType = SeriesChartType.Line, Color = Color.Red, MarkerStyle = MarkerStyle.Square };
            ResultsChart.Series.Add(latencySeries);
            ResultsChart.Series.Add(averageSeries);
            ResultsChart.Titles.Add(new Title("Zoom: left mouse & drag | Pan: middle mouse & drag | Right click: reset")
                { Docking = Docking.Bottom });
            if (components == null) components = new Container();
            var menu = new ContextMenuStrip(components);
            menu.Items.Add("Reset zoom", null, (sender, args) => ResetChartZoom());
            menu.Items.Add("Copy image", null, (sender, args) =>
            {
                try
                {
                    using (var image = new Bitmap(ResultsChart.Width, ResultsChart.Height))
                    {
                        ResultsChart.DrawToBitmap(image, ResultsChart.ClientRectangle);
                        Clipboard.SetImage(image);
                    }
                }
                catch (Exception ex) { Logging.Info("Unable to copy ping chart.", ex); }
            });
            ResultsChart.ContextMenuStrip = menu;
            ResultsChart.MouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Middle) return;
                panOrigin = args.Location;
                ResultsChart.Capture = true;
            };
            ResultsChart.MouseMove += PanChart;
            ResultsChart.MouseUp += (sender, args) =>
            {
                if (args.Button != MouseButtons.Middle) return;
                panOrigin = null;
                ResultsChart.Capture = false;
            };
            ResultsChart.MouseCaptureChanged += (sender, args) => { if (!ResultsChart.Capture) panOrigin = null; };
        }

        private void ResetChartZoom()
        {
            DiagnosticChartAppearance.ResetZoom(chartArea);
        }

        private void PanChart(object sender, MouseEventArgs args)
        {
            if (!panOrigin.HasValue || args.Button != MouseButtons.Middle) return;
            Point previous = panOrigin.Value;
            panOrigin = args.Location;
            DiagnosticChartAppearance.PanAxis(chartArea.AxisX, previous.X, args.X);
            DiagnosticChartAppearance.PanAxis(chartArea.AxisY, previous.Y, args.Y);
        }


        private void UpdateGraph()
        {
            graphDirty = false;
            long total = 0;
            long maximum = 8;
            latencySeries.Points.Clear();
            averageSeries.Points.Clear();
            latencySeries.LegendText = TextHost.Text;
            for (int i = 0; i < history.Rows.Count; i++)
            {
                PingReplyData sample = history.Rows[i];
                total += sample.RoundTripTime;
                AddChartPoint(latencySeries, TextHost.Text, sample.Count, sample.RoundTripTime);
                AddChartPoint(averageSeries, "Average", sample.Count, (double)total / (i + 1));
                maximum = Math.Max(maximum, sample.RoundTripTime + 8);
            }

            ResultsChart.Titles[0].Text = "Ping results for " + TextHost.Text;
            double minimumX = history.Rows.Count == 0 ? 0 : history.Rows[0].Count;
            double maximumX = history.Rows.Count == 0 ? 1 : history.Rows[history.Rows.Count - 1].Count + 1;
            // A rolling history can evict the entire selected view.
            if (chartArea.AxisX.ScaleView.IsZoomed &&
                (chartArea.AxisX.ScaleView.ViewMinimum < minimumX || chartArea.AxisX.ScaleView.ViewMaximum > maximumX))
                chartArea.AxisX.ScaleView.ZoomReset(0);
            if (chartArea.AxisY.ScaleView.IsZoomed && chartArea.AxisY.ScaleView.ViewMaximum > maximum)
                chartArea.AxisY.ScaleView.ZoomReset(0);
            chartArea.AxisX.Maximum = maximumX;
            chartArea.AxisX.Minimum = minimumX;
            chartArea.AxisY.Maximum = maximum;
            ResultsChart.Invalidate();
        }

        private static void AddChartPoint(Series series, string label, double x, double y)
        {
            int index = series.Points.AddXY(x, y);
            series.Points[index].ToolTip = string.Format("{0} is {1:f2} milliseconds at {2:f1}", label, y, x);
        }

    }

    // Keeps the bound grid and chart bounded without rebinding the grid per reply.
    internal sealed class PingSampleHistory
    {
        private readonly int capacity;
        internal BindingList<PingReplyData> Rows { get; } = new BindingList<PingReplyData>();

        internal PingSampleHistory(int capacity)
        {
            if (capacity < 1)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            this.capacity = capacity;
        }

        internal void Add(PingReplyData sample)
        {
            if (sample == null)
                throw new ArgumentNullException(nameof(sample));
            if (Rows.Count == capacity)
                Rows.RemoveAt(0);
            Rows.Add(sample);
        }

        internal void Clear()
        {
            Rows.Clear();
        }
    }
}
