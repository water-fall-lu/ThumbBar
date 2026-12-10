using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ThumbBar.Views;

public partial class CalibrationWindow : Window
{
    private readonly MonitorDescriptor _monitor;
    private readonly ScreenProfile _screenProfile;
    private readonly List<WpfPoint> _swipePoints = new();

    private bool _isDrawing;
    private bool _suppressSliderEvents;
    private DockEdge _resultEdge;
    private double _resultRatio;
    private SizingProfile _workingSizing;

    private Polyline? _trailLine;

    public bool Saved { get; private set; }
    public DockEdge ResultEdge => _resultEdge;
    public double ResultVerticalRatio => _resultRatio;
    public SizingProfile ResultSizing => _workingSizing;
    public bool SaveAsPortraitOverride => _monitor.IsPortrait && (PortraitOverrideCheck.IsChecked == true);

    public CalibrationWindow(MonitorDescriptor monitor, ScreenProfile screenProfile)
    {
        InitializeComponent();
        _monitor = monitor;
        _screenProfile = screenProfile;

        Win32.DisableTouchPressAndHold(this);

        // Span the target monitor cleanly in DIPs
        var bounds = monitor.DipBounds;
        Left = bounds.Left;
        Top = bounds.Top;
        Width = bounds.Width;
        Height = bounds.Height;

        _resultEdge = screenProfile.DockEdge;
        _resultRatio = screenProfile.GetEffectiveVerticalRatio(monitor.IsPortrait);
        _workingSizing = screenProfile.GetEffectiveSizing(monitor.IsPortrait).Clone();

        if (monitor.IsPortrait)
        {
            PortraitOverrideCheck.Visibility = Visibility.Visible;
            PortraitOverrideCheck.IsChecked = screenProfile.HasPortraitOverride;
            PortraitOverrideCheck.Content = Loc.T("当前为竖屏：保存为竖屏专属手感（不覆盖横屏）", "Portrait mode: save as separate portrait override");
        }

        InstructionText.Text = Loc.T(
            "保持日常单手握持姿势，用大拇指从屏幕边缘向屏幕内侧自然划一条最舒服的弧线（约 60°~75°）。",
            "Hold your tablet naturally and swipe one comfortable arc with your thumb from the screen edge inward (~60°–75°).");
        SummaryText.Text = Loc.T("等待滑动轨迹...", "Waiting for thumb swipe...");

        SyncSlidersFromSizing();
        RenderPreviewOverlay();

        DrawCanvas.PreviewMouseLeftButtonDown += OnCanvasDown;
        DrawCanvas.PreviewMouseMove += OnCanvasMove;
        DrawCanvas.PreviewMouseLeftButtonUp += OnCanvasUp;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) OnCancelClick(this, new RoutedEventArgs()); };
    }

    private void OnCanvasDown(object sender, MouseButtonEventArgs e)
    {
        _isDrawing = true;
        GuideCard.Opacity = 0.22;
        GuideCard.IsHitTestVisible = false;
        _swipePoints.Clear();
        var pt = e.GetPosition(DrawCanvas);
        _swipePoints.Add(pt);
        DrawCanvas.CaptureMouse();

        DrawCanvas.Children.Clear();
        _trailLine = new Polyline
        {
            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(96, 165, 250)),
            StrokeThickness = 6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Points = new PointCollection { pt }
        };
        DrawCanvas.Children.Add(_trailLine);
        SummaryText.Text = "正在记录大拇指舒适弧线...";
    }

    private void OnCanvasMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDrawing || e.LeftButton != MouseButtonState.Pressed) return;
        var pt = e.GetPosition(DrawCanvas);
        if (_swipePoints.Count == 0 || (_swipePoints[^1] - pt).Length >= 4)
        {
            _swipePoints.Add(pt);
            _trailLine?.Points.Add(pt);
        }
    }

    private void OnCanvasUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawing) return;
        _isDrawing = false;
        GuideCard.Opacity = 1.0;
        GuideCard.IsHitTestVisible = true;
        if (DrawCanvas.IsMouseCaptured) DrawCanvas.ReleaseMouseCapture();

        var localWorkArea = new Rect(
            _monitor.DipWorkArea.Left - Left,
            _monitor.DipWorkArea.Top - Top,
            _monitor.DipWorkArea.Width,
            _monitor.DipWorkArea.Height);

        var fitted = ErgonomicCalibrator.FitSingleSwipeArc(_swipePoints, localWorkArea, _workingSizing);
        _resultEdge = fitted.DockEdge;
        _resultRatio = fitted.VerticalRatio;
        _workingSizing = fitted.Sizing;

        SummaryText.Text = fitted.Summary;
        SyncSlidersFromSizing();
        RenderPreviewOverlay();
    }

    private void SyncSlidersFromSizing()
    {
        _suppressSliderEvents = true;
        ButtonSizeSlider.Value = Math.Clamp(_workingSizing.ButtonSize, ButtonSizeSlider.Minimum, ButtonSizeSlider.Maximum);
        RadiusSlider.Value = Math.Clamp(_workingSizing.ArcRadius, RadiusSlider.Minimum, RadiusSlider.Maximum);
        SweepSlider.Value = Math.Clamp(_workingSizing.ArcSweepAngleDeg, SweepSlider.Minimum, SweepSlider.Maximum);
        StepSlider.Value = Math.Clamp(_workingSizing.ArcItemStepDeg, StepSlider.Minimum, StepSlider.Maximum);
        UpdateSliderLabels();
        _suppressSliderEvents = false;
    }

    private void UpdateSliderLabels()
    {
        ButtonSizeVal.Text = $"{_workingSizing.ButtonSize:0}px";
        RadiusVal.Text = $"{_workingSizing.ArcRadius:0}px";
        SweepVal.Text = $"{_workingSizing.ArcSweepAngleDeg:0}°";
        StepVal.Text = $"{_workingSizing.ArcItemStepDeg:0}°";
    }

    private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents || !IsLoaded) return;

        _workingSizing.ButtonSize = Math.Round(ButtonSizeSlider.Value);
        _workingSizing.ArcButtonSize = Math.Round(ButtonSizeSlider.Value * 1.04);
        _workingSizing.ArcRadius = Math.Round(RadiusSlider.Value);
        _workingSizing.ArcSweepAngleDeg = Math.Round(SweepSlider.Value);
        _workingSizing.ArcItemStepDeg = Math.Round(StepSlider.Value);

        UpdateSliderLabels();
        RenderPreviewOverlay();
    }

    private void RenderPreviewOverlay()
    {
        DrawCanvas.Children.Clear();

        // Keep user's last swipe trail subtly visible for visual comparison
        if (_swipePoints.Count > 1)
        {
            var faintTrail = new Polyline
            {
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(110, 147, 197, 253)),
                StrokeThickness = 4,
                StrokeDashArray = new DoubleCollection { 3, 2 },
                Points = new PointCollection(_swipePoints),
                IsHitTestVisible = false
            };
            DrawCanvas.Children.Add(faintTrail);
        }

        double workLeft = _monitor.DipWorkArea.Left - Left;
        double workTop = _monitor.DipWorkArea.Top - Top;
        double workW = _monitor.DipWorkArea.Width;
        double workH = _monitor.DipWorkArea.Height;

        double headX = _resultEdge == DockEdge.Right
            ? workLeft + workW - _workingSizing.EdgeMargin - _workingSizing.ButtonSize / 2.0
            : workLeft + _workingSizing.EdgeMargin + _workingSizing.ButtonSize / 2.0;
        double headY = workTop + workH * _resultRatio;
        var headPt = new WpfPoint(headX, headY);

        double r = _workingSizing.ArcRadius;
        var pivot = new WpfPoint(headX, headY + r);
        double sweepDeg = _workingSizing.ArcSweepAngleDeg;
        double stepDeg = Math.Max(16, _workingSizing.ArcItemStepDeg);
        double firstDeg = Math.Max(stepDeg, ((_workingSizing.ButtonSize * 0.5 + _workingSizing.ArcButtonSize * 0.5 + 10) / r) * 180.0 / Math.PI);
        double endDeg = Math.Max(firstDeg + stepDeg, sweepDeg);

        // Draw preview curved glass band starting right at Close head (0°) curving inward!
        var track = new Path
        {
            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(185, 24, 32, 48)),
            StrokeThickness = _workingSizing.ArcButtonSize + 14,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = BuildPreviewArc(pivot, r, 0, endDeg + 6),
            IsHitTestVisible = false
        };
        DrawCanvas.Children.Add(track);

        // Draw sample circular orbs immediately to the left/right of Close (×) along the curve
        string[] sampleIcons = { "⧉", "📋", "▣", "↩", "✂", "⌦", "↵" };
        int idx = 0;
        for (double deg = firstDeg; deg <= endDeg + 2; deg += stepDeg)
        {
            var pt = AngleToPt(pivot, deg, r);
            var pill = new Border
            {
                Width = _workingSizing.ArcButtonSize,
                Height = _workingSizing.ArcButtonSize,
                CornerRadius = new CornerRadius(_workingSizing.ArcButtonSize / 2.0),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 59, 130, 246)),
                BorderBrush = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = sampleIcons[idx % sampleIcons.Length],
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = Math.Max(13, _workingSizing.ArcButtonSize * 0.36),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Canvas.SetLeft(pill, pt.X - _workingSizing.ArcButtonSize / 2.0);
            Canvas.SetTop(pill, pt.Y - _workingSizing.ArcButtonSize / 2.0);
            DrawCanvas.Children.Add(pill);
            idx++;
        }

        // Draw Head Close (×) circular orb at 0° (exact folder orb position!)
        var closePreview = new Border
        {
            Width = _workingSizing.ButtonSize,
            Height = _workingSizing.ButtonSize,
            CornerRadius = new CornerRadius(_workingSizing.ButtonSize / 2.0),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(240, 239, 68, 68)),
            BorderBrush = System.Windows.Media.Brushes.White,
            BorderThickness = new Thickness(1.1),
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = "✕",
                Foreground = System.Windows.Media.Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = Math.Max(14, _workingSizing.ButtonSize * 0.36),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Canvas.SetLeft(closePreview, headPt.X - _workingSizing.ButtonSize / 2.0);
        Canvas.SetTop(closePreview, headPt.Y - _workingSizing.ButtonSize / 2.0);
        DrawCanvas.Children.Add(closePreview);
    }

    private WpfPoint AngleToPt(WpfPoint center, double deg, double r)
    {
        double rad = deg * Math.PI / 180.0;
        double inwardX = r * Math.Sin(rad);
        double upY = r * Math.Cos(rad);
        double x = _resultEdge == DockEdge.Right ? center.X - inwardX : center.X + inwardX;
        double y = center.Y - upY;
        return new WpfPoint(x, y);
    }

    private PathGeometry BuildPreviewArc(WpfPoint center, double r, double startDeg, double endDeg)
    {
        var p1 = AngleToPt(center, startDeg, r);
        var p2 = AngleToPt(center, endDeg, r);
        var fig = new PathFigure { StartPoint = p1, IsClosed = false };
        fig.Segments.Add(new ArcSegment
        {
            Point = p2,
            Size = new WpfSize(r, r),
            IsLargeArc = Math.Abs(endDeg - startDeg) > 180,
            SweepDirection = _resultEdge == DockEdge.Left ? SweepDirection.Clockwise : SweepDirection.Counterclockwise
        });
        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        return geo;
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _swipePoints.Clear();
        SummaryText.Text = "请重新用大拇指从屏幕边缘向内自然划一条弧线";
        DrawCanvas.Children.Clear();
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        Saved = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Saved = false;
        Close();
    }
}
