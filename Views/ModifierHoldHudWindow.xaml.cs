using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ThumbBar.Controls;
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ThumbBar.Views;

/// <summary>
/// Finger-safe floating progress HUD rendered ~66 DIP ABOVE a held sticky-modifier button
/// so even on compact 34–46px touch buttons, the user clearly sees the circular lock progress
/// above their thumb pad without any occlusion!
/// </summary>
public partial class ModifierHoldHudWindow : Window
{
    private const double WinSize = 96.0;
    private static ModifierHoldHudWindow? _shared;

    private GlassPalette? _palette;
    private DispatcherTimer? _hideTimer;

    private ModifierHoldHudWindow()
    {
        InitializeComponent();
        Width = WinSize;
        Height = WinSize;

        SourceInitialized += (_, _) =>
        {
            Win32.MakeNoActivateTopmost(this);
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                int ex = Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE);
                Win32.SetWindowLong(hwnd, Win32.GWL_EXSTYLE, ex | Win32.WS_EX_TRANSPARENT);
            }
        };
    }

    public static void CloseIfCreated()
    {
        if (_shared != null)
        {
            try { _shared.Close(); } catch { }
            _shared = null;
        }
    }

    public static ModifierHoldHudWindow Instance => _shared ??= new ModifierHoldHudWindow();

    public void BeginHold(WpfPoint buttonCenterDip, double buttonDiameter, string keyLabel, DockEdge edge, GlassPalette palette, double dpiScale)
    {
        _hideTimer?.Stop();
        _palette = palette;

        HudCircle.BeginAnimation(OpacityProperty, null);
        HudCircle.Opacity = 1.0;
        HudCircle.Background = palette.ButtonBackground;
        HudCircle.BorderBrush = palette.BarBorder;
        HudCircle.Effect = new DropShadowEffect
        {
            Color = palette.ShadowColor,
            BlurRadius = 16,
            ShadowDepth = 2.5,
            Opacity = palette.IsDark ? 0.50 : 0.28
        };

        TrackRing.Stroke = palette.ForegroundPrimary;
        ProgressArc.Stroke = palette.AccentBrush;
        ProgressArc.Data = null;

        KeyLabelText.Text = keyLabel;
        KeyLabelText.Foreground = palette.ForegroundPrimary;
        LockIconHost.Content = VectorIconFactory.TryCreateIcon("unlock", null, 13, palette.ForegroundSecondary);

        // Place ~64 DIP cleanly ABOVE the thumb pad (or inward if near top bezel)
        double offsetUp = buttonDiameter / 2.0 + 46.0;
        double targetCenterX = buttonCenterDip.X;
        double targetCenterY = buttonCenterDip.Y - offsetUp;

        if (targetCenterY < 48)
        {
            // Too close to screen top -> place cleanly inward beside the finger instead
            targetCenterY = buttonCenterDip.Y;
            targetCenterX = edge == DockEdge.Right
                ? buttonCenterDip.X - (buttonDiameter / 2.0 + 54.0)
                : buttonCenterDip.X + (buttonDiameter / 2.0 + 54.0);
        }

        double winLeft = targetCenterX - WinSize / 2.0;
        double winTop = targetCenterY - WinSize / 2.0;

        Left = winLeft;
        Top = winTop;
        if (!IsVisible) Show();

        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            Win32.SetWindowPos(
                hwnd, Win32.HWND_TOPMOST,
                (int)Math.Round(winLeft * dpiScale),
                (int)Math.Round(winTop * dpiScale),
                0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }

        // Gentle pop-in
        var scaleIn = new DoubleAnimation(0.82, 1.0, TimeSpan.FromMilliseconds(110))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        HudScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleIn);
        HudScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleIn);
    }

    public void UpdateProgress(double progress)
    {
        if (!IsVisible) return;
        double cx = 31.0;
        double cy = 31.0;
        double r = 25.0;

        double angle = Math.Clamp(progress, 0.001, 0.999) * 360.0;
        double startRad = -Math.PI / 2.0;
        double endRad = startRad + angle * Math.PI / 180.0;

        var startPt = new WpfPoint(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad));
        var endPt = new WpfPoint(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad));

        var fig = new PathFigure { StartPoint = startPt, IsClosed = false };
        fig.Segments.Add(new ArcSegment
        {
            Point = endPt,
            Size = new WpfSize(r, r),
            IsLargeArc = angle > 180.0,
            SweepDirection = SweepDirection.Clockwise
        });

        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        ProgressArc.Data = geo;
    }

    public void CompleteLocked()
    {
        if (!IsVisible || _palette == null) return;

        UpdateProgress(0.999);
        HudCircle.Background = _palette.AccentSoftBrush;
        HudCircle.BorderBrush = _palette.AccentBrush;
        ProgressArc.Stroke = System.Windows.Media.Brushes.White;
        KeyLabelText.Foreground = System.Windows.Media.Brushes.White;
        LockIconHost.Content = VectorIconFactory.TryCreateIcon("lock", null, 14, System.Windows.Media.Brushes.White);

        // Crisp confirmation pulse
        var pop = new DoubleAnimation(1.14, 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        HudScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        HudScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        _hideTimer?.Stop();
        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer?.Stop();
            var fade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(140));
            fade.Completed += (_, _) => { if (IsVisible) Hide(); };
            HudCircle.BeginAnimation(OpacityProperty, fade);
        };
        _hideTimer.Start();
    }

    public void CancelImmediate()
    {
        _hideTimer?.Stop();
        if (IsVisible) Hide();
    }
}
