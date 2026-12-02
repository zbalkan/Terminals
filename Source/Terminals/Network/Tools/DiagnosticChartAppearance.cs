using System;
using System.Drawing;
using System.Windows.Forms.DataVisualization.Charting;

namespace Terminals.Network
{
    // Shared presentation and viewport behaviour for the two diagnostic charts.
    internal static class DiagnosticChartAppearance
    {
        internal static void Configure(ChartArea area)
        {
            area.AxisX.Title = "Counter";
            area.AxisY.Title = "Time, Milliseconds";
            area.AxisX.MajorGrid.Enabled = true;
            area.AxisY.LabelStyle.ForeColor = Color.Blue;
            area.AxisY.TitleForeColor = Color.Blue;
            area.BackColor = Color.White;
            area.BackSecondaryColor = Color.LightGray;
            area.BackGradientStyle = GradientStyle.DiagonalLeft;
            foreach (Axis axis in new[] { area.AxisX, area.AxisY })
            {
                axis.ScaleView.Zoomable = true;
                axis.ScrollBar.Enabled = true;
                axis.Minimum = 0;
                axis.Maximum = axis == area.AxisX ? 1 : 8;
            }
            area.CursorX.IsUserEnabled = true;
            area.CursorX.IsUserSelectionEnabled = true;
            area.CursorY.IsUserEnabled = true;
            area.CursorY.IsUserSelectionEnabled = true;
        }

        internal static void ResetZoom(ChartArea area)
        {
            area.AxisX.ScaleView.ZoomReset(0);
            area.AxisY.ScaleView.ZoomReset(0);
        }

        internal static void PanAxis(Axis axis, int previous, int current)
        {
            if (!axis.ScaleView.IsZoomed || previous == current) return;
            double delta = axis.PixelPositionToValue(previous) - axis.PixelPositionToValue(current);
            double size = axis.ScaleView.ViewMaximum - axis.ScaleView.ViewMinimum;
            double position = Math.Max(axis.Minimum, Math.Min(axis.Maximum - size, axis.ScaleView.ViewMinimum + delta));
            axis.ScaleView.Scroll(position);
        }
    }
}
