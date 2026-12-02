using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace Terminals.Network
{
    internal partial class TraceRouteControl : UserControl
    {
        private readonly BindingList<TraceRouteHopData> hopList = new BindingList<TraceRouteHopData>();
        private CancellationTokenSource traceCancellation;
        private bool traceRunning;
        private int sessionVersion;
        private ChartArea chartArea;
        private Series latencySeries;
        private Series averageSeries;
        private Point? panOrigin;

        public TraceRouteControl()
        {
            InitializeComponent();
            dataGridView1.DataSource = hopList;
            ButtonStop.Enabled = false;
            InitializeGraph();
        }

        private void TraceRoute_Load(object sender, EventArgs e) { TextHost.Focus(); }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            StopTrace(false);
            base.OnHandleDestroyed(e);
        }

        private async void ButtonStart_Click(object sender, EventArgs e)
        {
            if (traceRunning || IsDisposed || Disposing) return;
            string host = TextHost.Text.Trim();
            if (host.Length == 0) { TextHost.Focus(); return; }

            TextHost.Text = host;
            ButtonStart.Enabled = false;
            ButtonStop.Enabled = true;
            TextHost.Enabled = false;
            traceRunning = true;
            int version = ++sessionVersion;
            var cancellation = new CancellationTokenSource();
            traceCancellation = cancellation;
            hopList.Clear();
            ResetChartZoom();
            UpdateGraph();

            using (var trace = new TraceRoute { Destination = host, ResolveNames = ResolveCheckBox.Checked })
            {
                try
                {
                    await trace.RunAsync(cancellation.Token, hop =>
                    {
                        if (version != sessionVersion || IsDisposed || Disposing) return;
                        hopList.Add(hop);
                        if (dataGridView1.Rows.Count > 0)
                            dataGridView1.FirstDisplayedScrollingRowIndex = dataGridView1.Rows.Count - 1;
                        UpdateGraph();
                    });
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
                catch (Exception exception)
                {
                    if (version == sessionVersion && !IsDisposed && !Disposing)
                    {
                        Logging.Info("Traceroute failed.", exception);
                        MessageBox.Show(this, "Unable to trace " + host + ": " + exception.Message,
                            "Traceroute Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                finally
                {
                    if (version == sessionVersion)
                    {
                        traceRunning = false;
                        traceCancellation = null;
                        if (!IsDisposed && !Disposing) ResetForm();
                    }
                    cancellation.Dispose();
                }
            }
        }

        private void ButtonStop_Click(object sender, EventArgs e) { StopTrace(true); }

        private void StopTrace(bool reset)
        {
            ++sessionVersion;
            traceRunning = false;
            if (traceCancellation != null)
            {
                traceCancellation.Cancel();
                traceCancellation = null;
            }
            if (reset && !IsDisposed && !Disposing) ResetForm();
        }

        private void ResetForm()
        {
            ButtonStart.Enabled = true;
            ButtonStop.Enabled = false;
            TextHost.Enabled = true;
            TextHost.Focus();
            TextHost.SelectAll();
        }

        private void TextHost_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == '\r')
            {
                e.Handled = true;
                if (!traceRunning) ButtonStart.PerformClick();
            }
        }

        public void ForceTrace(string hostName)
        {
            TextHost.Text = hostName;
            ButtonStart.PerformClick();
        }

        private void InitializeGraph()
        {
            chartArea = new ChartArea("Latency");
            DiagnosticChartAppearance.Configure(chartArea);
            ResultsChart.ChartAreas.Add(chartArea);
            ResultsChart.Titles.Add("Trace Route results");
            ResultsChart.Legends.Add(new Legend());
            latencySeries = new Series("Latency") { ChartArea = chartArea.Name,
                ChartType = SeriesChartType.Line, Color = Color.Blue,
                MarkerStyle = MarkerStyle.Diamond, MarkerColor = Color.White, MarkerBorderColor = Color.Blue };
            averageSeries = new Series("Average") { ChartArea = chartArea.Name,
                ChartType = SeriesChartType.Line, Color = Color.Red, MarkerStyle = MarkerStyle.Diamond };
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
                catch (Exception ex) { Logging.Info("Unable to copy traceroute chart.", ex); }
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
            long sum = 0;
            long max = 8;
            latencySeries.Points.Clear();
            averageSeries.Points.Clear();
            latencySeries.LegendText = TextHost.Text;
            for (int i = 0; i < hopList.Count; i++)
            {
                TraceRouteHopData hop = hopList[i];
                max = Math.Max(max, hop.RoundTripTime + 8);
                string address = hop.Address == null ? "*" : hop.Address.ToString();
                int index = latencySeries.Points.AddXY(hop.Count, hop.RoundTripTime);
                latencySeries.Points[index].Tag = address;
                latencySeries.Points[index].ToolTip = string.Format("{0} is {1:f2} milliseconds at {2:f1}", address, hop.RoundTripTime, hop.Count);
                sum += hop.RoundTripTime;
                double average = (double)sum / (i + 1);
                index = averageSeries.Points.AddXY(hop.Count, average);
                averageSeries.Points[index].ToolTip = string.Format("Average is {0:f2} milliseconds at {1:f1}", average, hop.Count);
            }
            ResultsChart.Titles[0].Text = "Trace Route results for " + TextHost.Text;
            double maximumX = Math.Max(1, hopList.Count + 1);
            if (chartArea.AxisX.ScaleView.IsZoomed && chartArea.AxisX.ScaleView.ViewMaximum > maximumX)
                chartArea.AxisX.ScaleView.ZoomReset(0);
            if (chartArea.AxisY.ScaleView.IsZoomed && chartArea.AxisY.ScaleView.ViewMaximum > max)
                chartArea.AxisY.ScaleView.ZoomReset(0);
            chartArea.AxisX.Maximum = maximumX;
            chartArea.AxisY.Maximum = max;
            ResultsChart.Invalidate();
        }
    }
}
