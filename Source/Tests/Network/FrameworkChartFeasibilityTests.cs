using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.Network
{
    [TestClass]
    public class FrameworkChartFeasibilityTests
    {
        [STATestMethod]
        public void FrameworkChartSupportsDiagnosticSeriesAndRendering()
        {
            using (var chart = new Chart())
            using (var menu = new ContextMenuStrip())
            using (var bitmap = new Bitmap(640, 320))
            {
                ((System.ComponentModel.ISupportInitialize)chart).BeginInit();
                chart.Size = bitmap.Size;
                var area = new ChartArea("Latency");
                area.AxisX.Minimum = 0;
                area.AxisX.Maximum = 10;
                area.AxisY.Minimum = 0;
                area.AxisY.Maximum = 100;
                area.AxisX.Title = "Counter";
                area.AxisY.Title = "Time (ms)";
                area.AxisX.ScaleView.Zoomable = true;
                area.AxisX.ScrollBar.Enabled = true;
                area.CursorX.IsUserEnabled = true;
                area.CursorX.IsUserSelectionEnabled = true;
                area.BackGradientStyle = GradientStyle.TopBottom;
                area.BackColor = Color.White;
                area.BackSecondaryColor = Color.LightGray;
                chart.ChartAreas.Add(area);
                var latency = new Series("Latency") { ChartArea = area.Name, ChartType = SeriesChartType.Line, MarkerStyle = MarkerStyle.Circle };
                var average = new Series("Average") { ChartArea = area.Name, ChartType = SeriesChartType.Line, MarkerStyle = MarkerStyle.Square };
                chart.Series.Add(latency);
                chart.Series.Add(average);
                latency.Points.AddXY(1, 20);
                latency.Points.AddXY(2, 40);
                average.Points.AddXY(1, 20);
                average.Points.AddXY(2, 30);
                latency.Points[1].ToolTip = "RTT: 40 ms";
                latency.Points[1].Tag = "hop";
                chart.Titles.Add("Diagnostic results");
                chart.Annotations.Add(new TextAnnotation { Text = "Zoom", X = 10, Y = 5 });
                menu.Items.Add("Reset zoom");
                chart.ContextMenuStrip = menu;
                ((System.ComponentModel.ISupportInitialize)chart).EndInit();
                chart.CreateControl();
                chart.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                Assert.AreEqual(2, chart.Series.Count);
                Assert.AreEqual(40d, latency.Points[1].YValues[0]);
                Assert.AreEqual("hop", latency.Points[1].Tag);
                Assert.AreEqual("RTT: 40 ms", latency.Points[1].ToolTip);
                area.AxisX.ScaleView.Zoom(1, 5);
                Assert.IsTrue(area.AxisX.ScaleView.IsZoomed);
                area.AxisX.ScaleView.Scroll(2);
                area.AxisX.ScaleView.ZoomReset(0);
                Assert.IsFalse(area.AxisX.ScaleView.IsZoomed);
            }
        }
        [STATestMethod]
        public void PingChartPreservesRollingHistoryAndAverages()
        {
            using (var control = new Terminals.Network.Ping())
            {
                var history = (Terminals.Network.PingSampleHistory)Field(control, "history");
                var chart = (Chart)Field(control, "ResultsChart");
                for (int i = 1; i <= 601; i++)
                    history.Add(new Terminals.Network.PingReplyData(i, "Reply", "host", "127.0.0.1", 32, 50, i));
                Refresh(control);
                Assert.AreEqual(600, chart.Series[0].Points.Count);
                Assert.AreEqual(2d, chart.Series[0].Points[0].XValue);
                Assert.AreEqual(601d, chart.Series[0].Points[599].YValues[0]);
                Assert.AreEqual(301.5d, chart.Series[1].Points[599].YValues[0]);
                Assert.AreEqual(2d, chart.ChartAreas[0].AxisX.Minimum);
                Assert.AreEqual(602d, chart.ChartAreas[0].AxisX.Maximum);
                Assert.AreEqual(609d, chart.ChartAreas[0].AxisY.Maximum);
                Assert.AreEqual(MarkerStyle.Circle, chart.Series[0].MarkerStyle);
                Assert.AreEqual(MarkerStyle.Square, chart.Series[1].MarkerStyle);
                Assert.IsFalse(string.IsNullOrEmpty(chart.Series[0].Points[0].ToolTip));
                history.Clear();
                Refresh(control);
                Assert.AreEqual(0, chart.Series[0].Points.Count);
                Assert.AreEqual(0d, chart.ChartAreas[0].AxisX.Minimum);
                Assert.AreEqual(1d, chart.ChartAreas[0].AxisX.Maximum);
            }
        }

        [STATestMethod]
        public void TracerouteChartPreservesHopAddressesAndAverages()
        {
            using (var control = new Terminals.Network.TraceRouteControl())
            {
                var hops = (System.ComponentModel.BindingList<Terminals.Network.TraceRouteHopData>)Field(control, "hopList");
                var chart = (Chart)Field(control, "ResultsChart");
                hops.Add(new Terminals.Network.TraceRouteHopData(1, System.Net.IPAddress.Loopback, 12, System.Net.NetworkInformation.IPStatus.TtlExpired));
                hops.Add(new Terminals.Network.TraceRouteHopData(2, null, 0, System.Net.NetworkInformation.IPStatus.TimedOut));
                Refresh(control);
                Assert.AreEqual(2, chart.Series[0].Points.Count);
                Assert.AreEqual("127.0.0.1", chart.Series[0].Points[0].Tag);
                Assert.AreEqual("*", chart.Series[0].Points[1].Tag);
                Assert.AreEqual(6d, chart.Series[1].Points[1].YValues[0]);
                Assert.AreEqual(3d, chart.ChartAreas[0].AxisX.Maximum);
                Assert.AreEqual(20d, chart.ChartAreas[0].AxisY.Maximum);
                Assert.AreEqual(MarkerStyle.Diamond, chart.Series[0].MarkerStyle);
                Assert.AreEqual(MarkerStyle.Diamond, chart.Series[1].MarkerStyle);
                StringAssert.Contains(chart.Series[0].Points[0].ToolTip, "127.0.0.1");
                StringAssert.Contains(chart.Series[1].Points[1].ToolTip, "Average");
                hops.Clear();
                Refresh(control);
                Assert.AreEqual(0, chart.Series[0].Points.Count);
                Assert.AreEqual(1d, chart.ChartAreas[0].AxisX.Maximum);
            }
        }

        private static object Field(Control control, string name)
        {
            return control.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(control);
        }

        private static void Refresh(Control control)
        {
            control.GetType().GetMethod("UpdateGraph", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(control, null);
        }
    }
}
