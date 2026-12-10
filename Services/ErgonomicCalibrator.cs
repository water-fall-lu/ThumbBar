using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ThumbBar.Models;
using WpfPoint = System.Windows.Point;

namespace ThumbBar.Services;

public sealed record CalibrationResult(
    DockEdge DockEdge,
    double VerticalRatio,
    SizingProfile Sizing,
    string Summary);

/// <summary>
/// Fits a user's single comfortable thumb swipe (starting from the screen edge and sweeping inward ~60°-75°)
/// into ergonomic SizingProfile parameters.
/// </summary>
public static class ErgonomicCalibrator
{
    public static CalibrationResult FitSingleSwipeArc(
        IReadOnlyList<WpfPoint> swipePointsDip,
        Rect screenWorkAreaDip,
        SizingProfile baseSizing)
    {
        var resultSizing = baseSizing.Clone();

        if (swipePointsDip == null || swipePointsDip.Count < 3)
        {
            return new CalibrationResult(DockEdge.Right, 0.62, resultSizing, "轨迹点太少，已保留默认参数");
        }

        // Determine which edge the user started closest to (Left vs Right)
        var first = swipePointsDip[0];
        var last = swipePointsDip[^1];
        double distLeft = Math.Min(Math.Abs(first.X - screenWorkAreaDip.Left), Math.Abs(last.X - screenWorkAreaDip.Left));
        double distRight = Math.Min(Math.Abs(screenWorkAreaDip.Right - first.X), Math.Abs(screenWorkAreaDip.Right - last.X));
        DockEdge edge = distLeft <= distRight ? DockEdge.Left : DockEdge.Right;

        // Estimate the natural thumb pivot on the screen edge (near the lowest/edge-side anchor of the gesture)
        double edgeX = edge == DockEdge.Left ? screenWorkAreaDip.Left : screenWorkAreaDip.Right;
        double maxY = swipePointsDip.Max(p => p.Y);
        double minY = swipePointsDip.Min(p => p.Y);
        double avgY = swipePointsDip.Average(p => p.Y);

        // The thumb pivot lies on the screen edge near the lower part of the natural sweep
        double pivotY = Math.Clamp(maxY + (maxY - minY) * 0.12, screenWorkAreaDip.Top + 60, screenWorkAreaDip.Bottom - 40);
        var pivot = new WpfPoint(edgeX, pivotY);

        // Compute radial distances and inward angles (0 deg = straight up along edge, 90 deg = horizontal inward)
        var radii = new List<double>();
        var angles = new List<double>();

        foreach (var pt in swipePointsDip)
        {
            double inwardDx = edge == DockEdge.Left ? (pt.X - pivot.X) : (pivot.X - pt.X);
            double upwardDy = pivot.Y - pt.Y;
            double r = Math.Sqrt(inwardDx * inwardDx + upwardDy * upwardDy);
            if (r < 28) continue;

            radii.Add(r);
            // Angle from 12 o'clock (upward = 0 deg) sweeping inward toward 3 o'clock / 9 o'clock (90 deg)
            double angleDeg = Math.Atan2(Math.Max(0, inwardDx), Math.Max(-20, upwardDy)) * 180.0 / Math.PI;
            angles.Add(Math.Clamp(angleDeg, 0, 115));
        }

        if (radii.Count < 2)
        {
            return new CalibrationResult(edge, 0.62, resultSizing, "滑动幅度较小，请稍微自然扫大一点");
        }

        radii.Sort();
        angles.Sort();

        // Use 82% of the 75th-percentile comfortable reach so buttons sit in the effortless sweet spot
        double p75Radius = radii[(int)Math.Clamp(radii.Count * 0.75, 0, radii.Count - 1)];
        double comfortRadius = Math.Clamp(p75Radius * 0.85, 88, 220);

        double startAngle = Math.Clamp(angles[(int)(angles.Count * 0.08)], 4, 28);
        double endAngle = Math.Clamp(angles[(int)Math.Clamp(angles.Count * 0.92, 0, angles.Count - 1)], startAngle + 42, 105);
        double sweepAngle = Math.Clamp(endAngle - startAngle, 52, 95);

        // Ergonomically derive button diameters from comfortable thumb radius
        double buttonSize = Math.Clamp(Math.Round(comfortRadius * 0.34), 38, 66);
        double arcButtonSize = Math.Clamp(Math.Round(buttonSize * 1.04), 40, 68);

        // Compute comfortable angular spacing so buttons never overlap (~1.22 * diameter arc length)
        double minArcLen = arcButtonSize * 1.24;
        double stepDeg = Math.Clamp(Math.Round((minArcLen / comfortRadius) * 180.0 / Math.PI), 18, 34);

        // Comfortable vertical ratio for docking the bar
        double dockY = Math.Clamp(avgY, screenWorkAreaDip.Top + 80, screenWorkAreaDip.Bottom - 80);
        double verticalRatio = Math.Clamp((dockY - screenWorkAreaDip.Top) / Math.Max(1, screenWorkAreaDip.Height), 0.15, 0.88);

        resultSizing.ArcRadius = Math.Round(comfortRadius);
        resultSizing.ArcStartAngleDeg = Math.Round(startAngle);
        resultSizing.ArcSweepAngleDeg = Math.Round(sweepAngle);
        resultSizing.ButtonSize = buttonSize;
        resultSizing.ArcButtonSize = arcButtonSize;
        resultSizing.ArcItemStepDeg = stepDeg;

        string sideText = edge == DockEdge.Left ? "左侧" : "右侧";
        string summary = $"已拟合：{sideText}吸附 · 圆弧半径 {resultSizing.ArcRadius:0} · 舒适弧度 {resultSizing.ArcSweepAngleDeg:0}° · 按钮 {resultSizing.ButtonSize:0}px";
        return new CalibrationResult(edge, verticalRatio, resultSizing, summary);
    }
}
