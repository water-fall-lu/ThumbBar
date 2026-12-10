using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using ThumbBar.Controls;
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;
using WpfPoint = System.Windows.Point;
using MediaColor = System.Windows.Media.Color;

namespace ThumbBar.Views;

/// <summary>
/// Inner Pop-out Circular Glass Direction Pad (Option A):
/// - Blooms cleanly INWARD away from the screen bezel so all 4 directions have generous, symmetrical thumb room!
/// - Head orb right over the clicked button = Close (✕) orb
/// - Independent miniature satellite Lock orb floats outside the top rim
/// - Dual-mode interaction on the circular glass disc:
///     1. 1:1 Relative Touchpad Slide (like iPhone spacebar): slide anywhere on the disc -> cursor moves 1:1 with finger,
///        stops the exact millisecond your thumb stops (with smart axis-drift damping for straight horizontal text editing!)
///     2. Precision D-Pad Tap & Hold Repeat: tap any quadrant (↑↓←→) for 1 exact step; hold for smooth accelerating repeat!
/// </summary>
public partial class DirectionPadWindow : Window
{
    private const double PadDiameter = 144.0;

    private readonly InputEngine _inputEngine;
    private GlassPalette _palette;
    private ActionItem? _action;
    private SizingProfile _sizing = new();
    private DockEdge _edge = DockEdge.Right;
    private double _dpiScale = 1.0;

    // Geometry in local canvas DIPs
    private WpfPoint _headPoint;
    private WpfPoint _padCenter;

    // Visual elements
    private Border? _padDisc;
    private Border? _closeButton;
    private Ellipse? _fingerDot;
    private Path? _upChevron;
    private Path? _downChevron;
    private Path? _leftChevron;
    private Path? _rightChevron;
    private Ellipse? _activeGlowSpot;

    // Interaction state
    private bool _isPadPointerDown;
    private bool _isSlidingTouchpad;
    private WpfPoint _pressPt;
    private WpfPoint _lastMovePt;
    private double _accumX;
    private double _accumY;

    // D-Pad tap / hold-repeat state
    private ushort _dpadHeldVk;
    private bool _dpadRepeatStarted;
    private DispatcherTimer? _dpadDelayTimer;
    private DispatcherTimer? _dpadTickTimer;
    private readonly Stopwatch _dpadHoldWatch = new();

    private bool _isClosingAnim;
    private int _animToken;
    public string? OpenActionId => _action?.Id;
    public bool IsOpen => IsVisible && !_isClosingAnim;

    public event Action? ClosedByUser;

    public DirectionPadWindow(InputEngine inputEngine, GlassPalette palette)
    {
        InitializeComponent();
        _inputEngine = inputEngine;
        _palette = palette;

        Win32.DisableTouchPressAndHold(this);
        SourceInitialized += (_, _) => Win32.MakeNoActivateTopmost(this);
    }

    public void ApplyPalette(GlassPalette palette)
    {
        _palette = palette;
        if (_padDisc != null)
        {
            _padDisc.Background = palette.ButtonBackground;
            _padDisc.BorderBrush = palette.BarBorder;
        }
        ResetChevronHighlights();
    }

    public void ShowForAction(
        ActionItem action,
        WpfPoint headCenterDip,
        MonitorDescriptor monitor,
        DockEdge edge,
        SizingProfile sizing,
        GlassPalette palette)
    {
        _action = action;
        _isClosingAnim = false;
        _animToken++;
        _edge = edge;
        _sizing = sizing;
        _palette = palette;
        _dpiScale = monitor.DpiScale;
        StopDpadTimers();

        var work = monitor.DipWorkArea;
        double padR = PadDiameter / 2.0;
        double headR = sizing.ButtonSize / 2.0;

        // Place the circular pad cleanly INWARD from the Close (✕) orb so it's well away from the screen bezel!
        double gap = 14.0;
        double inwardOffset = headR + gap + padR;
        double padScreenX = edge == DockEdge.Right
            ? headCenterDip.X - inwardOffset
            : headCenterDip.X + inwardOffset;

        // Clamp vertically inside monitor work area so top/bottom never clip
        double padScreenY = Math.Clamp(headCenterDip.Y, work.Top + padR + 12, work.Bottom - padR - 12);

        // Compute tight bounding box
        double margin = 22.0;
        double minX = Math.Min(headCenterDip.X - headR, padScreenX - padR) - margin;
        double maxX = Math.Max(headCenterDip.X + headR, padScreenX + padR) + margin;
        double minY = Math.Min(headCenterDip.Y - headR, padScreenY - padR) - margin;
        double maxY = Math.Max(headCenterDip.Y + headR, padScreenY + padR) + margin;

        double winW = Math.Max(180, maxX - minX);
        double winH = Math.Max(180, maxY - minY);

        Left = minX;
        Top = minY;
        Width = winW;
        Height = winH;

        _headPoint = new WpfPoint(headCenterDip.X - minX, headCenterDip.Y - minY);
        _padCenter = new WpfPoint(padScreenX - minX, padScreenY - minY);

        BuildVisuals();

        RootCanvas.BeginAnimation(OpacityProperty, null);
        RootCanvas.Opacity = 0;
        Show();

        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            if (WindowState == WindowState.Minimized || Win32.IsIconic(hwnd))
            {
                WindowState = WindowState.Normal;
                Win32.ShowWindow(hwnd, Win32.SW_SHOWNOACTIVATE);
            }
            Win32.SetWindowPos(
                hwnd, Win32.HWND_TOPMOST,
                (int)Math.Round(minX * _dpiScale),
                (int)Math.Round(minY * _dpiScale),
                (int)Math.Round(winW * _dpiScale),
                (int)Math.Round(winH * _dpiScale),
                Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
        }

        int token = _animToken;
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(145))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        fadeIn.Completed += (_, _) =>
        {
            if (token != _animToken) return;
            RootCanvas.BeginAnimation(OpacityProperty, null);
            RootCanvas.Opacity = 1.0;
        };
        RootCanvas.BeginAnimation(OpacityProperty, fadeIn);
    }

    public bool HitTestScreenPoint(int physicalX, int physicalY, double dpiScale)
    {
        if (!IsVisible) return false;
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !Win32.GetWindowRect(hwnd, out var rect)) return false;

        double localX = (physicalX - rect.Left) / dpiScale;
        double localY = (physicalY - rect.Top) / dpiScale;

        // 1. Head Close orb
        if ((new WpfPoint(localX, localY) - _headPoint).Length <= _sizing.ButtonSize * 0.72)
            return true;

        // 2. Circular direction pad disc
        if ((new WpfPoint(localX, localY) - _padCenter).Length <= PadDiameter / 2.0 + 10)
            return true;

        return false;
    }

    public void ClosePad()
    {
        if (!IsVisible || _isClosingAnim) return;
        StopDpadTimers();
        _isPadPointerDown = false;
        _isSlidingTouchpad = false;
        _isClosingAnim = true;
        int token = ++_animToken;

        var fadeOut = new DoubleAnimation(RootCanvas.Opacity, 0.0, TimeSpan.FromMilliseconds(135))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (token != _animToken) return;
            _isClosingAnim = false;
            RootCanvas.BeginAnimation(OpacityProperty, null);
            _action = null;
            if (IsVisible) Hide();
            ClosedByUser?.Invoke();
        };
        RootCanvas.BeginAnimation(OpacityProperty, fadeOut);
    }

    public void ClosePadImmediate()
    {
        _animToken++;
        _isClosingAnim = false;
        StopDpadTimers();
        _isPadPointerDown = false;
        _isSlidingTouchpad = false;
        RootCanvas.BeginAnimation(OpacityProperty, null);
        RootCanvas.CacheMode = null;
        _action = null;
        if (IsVisible) Hide();
        ClosedByUser?.Invoke();
    }

    private void BuildVisuals()
    {
        RootCanvas.Children.Clear();

        double padR = PadDiameter / 2.0;

        // 1. Main Circular Frosted Glass Direction Pad
        var padGrid = new Grid { Width = PadDiameter, Height = PadDiameter, ClipToBounds = true };

        // Subtle inner guide ring (visual cue for touchpad center vs D-Pad rim)
        var innerRing = new Ellipse
        {
            Width = PadDiameter * 0.50,
            Height = PadDiameter * 0.50,
            Stroke = _palette.BarBorder,
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 3, 3 },
            Opacity = 0.55,
            IsHitTestVisible = false
        };
        padGrid.Children.Add(innerRing);

        // Top subtle specular highlight
        var gloss = new Border
        {
            CornerRadius = new CornerRadius(padR, padR, padR * 0.35, padR * 0.35),
            Height = PadDiameter * 0.42,
            Margin = new Thickness(8, 4, 8, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = _palette.SpecularHighlightBrush,
            Opacity = 0.42,
            IsHitTestVisible = false
        };
        padGrid.Children.Add(gloss);

        // Active luminous glow spot that follows touch / highlights tapped quadrant
        var glowCanvas = new Canvas { IsHitTestVisible = false };
        _activeGlowSpot = new Ellipse
        {
            Width = 44,
            Height = 44,
            Fill = new RadialGradientBrush(
                MediaColor.FromArgb(170, _palette.AccentColor.R, _palette.AccentColor.G, _palette.AccentColor.B),
                MediaColor.FromArgb(0, _palette.AccentColor.R, _palette.AccentColor.G, _palette.AccentColor.B)),
            Visibility = Visibility.Collapsed
        };
        glowCanvas.Children.Add(_activeGlowSpot);

        // Floating touch dot
        _fingerDot = new Ellipse
        {
            Width = 14,
            Height = 14,
            Fill = _palette.AccentBrush,
            Opacity = 0.78,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(_fingerDot, padR - 7);
        Canvas.SetTop(_fingerDot, padR - 7);
        glowCanvas.Children.Add(_fingerDot);
        padGrid.Children.Add(glowCanvas);

        // 4 Minimalist Geometric Chevrons (↑ ↓ ← →)
        _upChevron = CreateChevron("M2,9 L8,3 L14,9", VerticalAlignment.Top, System.Windows.HorizontalAlignment.Center, new Thickness(0, 14, 0, 0));
        _downChevron = CreateChevron("M2,3 L8,9 L14,3", VerticalAlignment.Bottom, System.Windows.HorizontalAlignment.Center, new Thickness(0, 0, 0, 14));
        _leftChevron = CreateChevron("M9,2 L3,8 L9,14", VerticalAlignment.Center, System.Windows.HorizontalAlignment.Left, new Thickness(14, 0, 0, 0));
        _rightChevron = CreateChevron("M3,2 L9,8 L3,14", VerticalAlignment.Center, System.Windows.HorizontalAlignment.Right, new Thickness(0, 0, 14, 0));

        padGrid.Children.Add(_upChevron);
        padGrid.Children.Add(_downChevron);
        padGrid.Children.Add(_leftChevron);
        padGrid.Children.Add(_rightChevron);

        _padDisc = new Border
        {
            Width = PadDiameter,
            Height = PadDiameter,
            CornerRadius = new CornerRadius(padR),
            Background = _palette.ButtonBackground,
            BorderBrush = _palette.BarBorder,
            BorderThickness = new Thickness(1.2),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "在圆盘上滑动 = 1:1 触控板移光标 · 轻点/长按四侧箭头 = 单步/连发",
            Child = padGrid,
            Effect = new DropShadowEffect
            {
                Color = _palette.ShadowColor,
                BlurRadius = 20,
                ShadowDepth = 3,
                Opacity = _palette.IsDark ? 0.52 : 0.30
            }
        };
        Win32.DisableTouchPressAndHold(_padDisc);
        _padDisc.PreviewMouseLeftButtonDown += OnPadDown;
        _padDisc.PreviewMouseMove += OnPadMove;
        _padDisc.PreviewMouseLeftButtonUp += OnPadUp;
        _padDisc.LostMouseCapture += (_, _) => ResetPadInteraction();

        Canvas.SetLeft(_padDisc, _padCenter.X - padR);
        Canvas.SetTop(_padDisc, _padCenter.Y - padR);
        RootCanvas.Children.Add(_padDisc);

        // 2. Head Close (✕) orb right over the clicked outer-bar orb
        double closeSize = _sizing.ButtonSize;
        var closeIcon = VectorIconFactory.TryCreateIcon("close", "✕", Math.Max(14, closeSize * 0.36), System.Windows.Media.Brushes.White);
        _closeButton = new Border
        {
            Width = closeSize,
            Height = closeSize,
            CornerRadius = new CornerRadius(closeSize / 2.0),
            Background = _palette.CloseButtonBackground,
            BorderBrush = _palette.BarBorder,
            BorderThickness = new Thickness(1.1),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "关闭方向盘",
            Child = closeIcon ?? new TextBlock
            {
                Text = "✕",
                FontSize = Math.Max(14, closeSize * 0.36),
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.White,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            },
            Effect = new DropShadowEffect
            {
                Color = _palette.ShadowColor,
                BlurRadius = 12,
                ShadowDepth = 2,
                Opacity = 0.45
            }
        };
        Win32.DisableTouchPressAndHold(_closeButton);
        _closeButton.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            ClosePad();
        };
        Canvas.SetLeft(_closeButton, _headPoint.X - closeSize / 2.0);
        Canvas.SetTop(_closeButton, _headPoint.Y - closeSize / 2.0);
        RootCanvas.Children.Add(_closeButton);

        ResetChevronHighlights();
    }

    private Path CreateChevron(string data, VerticalAlignment va, System.Windows.HorizontalAlignment ha, Thickness margin)
    {
        return new Path
        {
            Data = Geometry.Parse(data),
            Stroke = _palette.ForegroundPrimary,
            StrokeThickness = 2.2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = va,
            HorizontalAlignment = ha,
            Margin = margin,
            IsHitTestVisible = false
        };
    }

    // === Dual Interaction: 1:1 Touchpad Slide + D-Pad Tap/Auto-Repeat ===

    private void OnPadDown(object sender, MouseButtonEventArgs e)
    {
        if (_padDisc == null) return;
        e.Handled = true;

        _isPadPointerDown = true;
        _isSlidingTouchpad = false;
        _dpadRepeatStarted = false;
        _accumX = 0;
        _accumY = 0;

        _pressPt = e.GetPosition(_padDisc);
        _lastMovePt = _pressPt;
        _padDisc.CaptureMouse();

        MoveIndicatorTo(_pressPt, showGlow: true);

        // Determine D-Pad quadrant if pressed outside the dead-center 15px circle
        _dpadHeldVk = DetermineQuadrantVk(_pressPt);
        if (_dpadHeldVk != 0)
        {
            HighlightChevron(_dpadHeldVk);
            StartDpadHoldTimer();
        }
    }

    private void OnPadMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isPadPointerDown || _padDisc == null || e.LeftButton != MouseButtonState.Pressed) return;
        e.Handled = true;

        var pt = e.GetPosition(_padDisc);
        MoveIndicatorTo(pt, showGlow: true);

        if (!_isSlidingTouchpad)
        {
            double totalMove = (pt - _pressPt).Length;
            if (totalMove >= 7.0)
            {
                // Seamless switch to 1:1 Touchpad mode! Cancel D-Pad hold immediately.
                _isSlidingTouchpad = true;
                StopDpadTimers();
                _dpadHeldVk = 0;
                _accumX = pt.X - _pressPt.X;
                _accumY = pt.Y - _pressPt.Y;
                _lastMovePt = pt;
                ProcessTouchpadAccumulation();
            }
            return;
        }

        double dx = pt.X - _lastMovePt.X;
        double dy = pt.Y - _lastMovePt.Y;
        _lastMovePt = pt;

        // Smart axis-drift damping so gliding left/right across text never accidentally jumps lines
        if (Math.Abs(dx) > Math.Abs(dy) * 2.2)
            dy *= 0.25;
        else if (Math.Abs(dy) > Math.Abs(dx) * 2.2)
            dx *= 0.25;

        _accumX += dx;
        _accumY += dy;
        ProcessTouchpadAccumulation();
    }

    private void OnPadUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPadPointerDown) return;
        e.Handled = true;

        bool wasSliding = _isSlidingTouchpad;
        bool repeatFired = _dpadRepeatStarted;
        ushort tapVk = _dpadHeldVk;

        ResetPadInteraction();

        // Clean single tap on a D-Pad arrow -> fire exactly 1 crisp step!
        if (!wasSliding && !repeatFired && tapVk != 0)
        {
            _inputEngine.SendSingleKeyTap(tapVk, 18);
        }
    }

    private void ProcessTouchpadAccumulation()
    {
        double sens = Math.Clamp(_action?.TrackballSensitivity ?? 1.0, 0.4, 2.5);
        double stepX = Math.Clamp(14.0 / sens, 6.0, 32.0);
        double stepY = Math.Clamp(17.0 / sens, 7.0, 36.0);

        ushort lastFired = 0;

        while (_accumX >= stepX)
        {
            _inputEngine.SendSingleKeyTap(InputKeyInfo.VK_RIGHT, 12);
            _accumX -= stepX;
            lastFired = InputKeyInfo.VK_RIGHT;
        }
        while (_accumX <= -stepX)
        {
            _inputEngine.SendSingleKeyTap(InputKeyInfo.VK_LEFT, 12);
            _accumX += stepX;
            lastFired = InputKeyInfo.VK_LEFT;
        }
        while (_accumY >= stepY)
        {
            _inputEngine.SendSingleKeyTap(InputKeyInfo.VK_DOWN, 12);
            _accumY -= stepY;
            lastFired = InputKeyInfo.VK_DOWN;
        }
        while (_accumY <= -stepY)
        {
            _inputEngine.SendSingleKeyTap(InputKeyInfo.VK_UP, 12);
            _accumY += stepY;
            lastFired = InputKeyInfo.VK_UP;
        }

        if (lastFired != 0)
        {
            HighlightChevron(lastFired);
        }
    }

    private ushort DetermineQuadrantVk(WpfPoint ptOnPad)
    {
        double r = PadDiameter / 2.0;
        double dx = ptOnPad.X - r;
        double dy = ptOnPad.Y - r;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < 14.0) return 0; // Center neutral zone -> pure touchpad start

        if (Math.Abs(dx) >= Math.Abs(dy))
            return dx > 0 ? InputKeyInfo.VK_RIGHT : InputKeyInfo.VK_LEFT;
        else
            return dy > 0 ? InputKeyInfo.VK_DOWN : InputKeyInfo.VK_UP;
    }

    private void StartDpadHoldTimer()
    {
        StopDpadTimers();
        _dpadDelayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(270) };
        _dpadDelayTimer.Tick += (_, _) =>
        {
            _dpadDelayTimer?.Stop();
            if (!_isPadPointerDown || _isSlidingTouchpad || _dpadHeldVk == 0) return;

            _dpadRepeatStarted = true;
            _dpadHoldWatch.Restart();
            _inputEngine.SendSingleKeyTap(_dpadHeldVk, 15);

            _dpadTickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(105) };
            _dpadTickTimer.Tick += (_, _) =>
            {
                if (!_isPadPointerDown || _isSlidingTouchpad || _dpadHeldVk == 0)
                {
                    _dpadTickTimer?.Stop();
                    return;
                }
                _inputEngine.SendSingleKeyTap(_dpadHeldVk, 15);
                // Smoothly accelerate from 105ms down to 40ms over 1.1 seconds of continuous hold
                double accel = Math.Clamp(_dpadHoldWatch.ElapsedMilliseconds / 1100.0, 0.0, 1.0);
                _dpadTickTimer.Interval = TimeSpan.FromMilliseconds(105.0 - accel * 65.0);
            };
            _dpadTickTimer.Start();
        };
        _dpadDelayTimer.Start();
    }

    private void StopDpadTimers()
    {
        _dpadDelayTimer?.Stop();
        _dpadDelayTimer = null;
        _dpadTickTimer?.Stop();
        _dpadTickTimer = null;
        _dpadHoldWatch.Stop();
    }

    private void ResetPadInteraction()
    {
        StopDpadTimers();
        _isPadPointerDown = false;
        _isSlidingTouchpad = false;
        _dpadHeldVk = 0;
        if (_padDisc?.IsMouseCaptured == true) _padDisc.ReleaseMouseCapture();

        double r = PadDiameter / 2.0;
        MoveIndicatorTo(new WpfPoint(r, r), showGlow: false);
        ResetChevronHighlights();
    }

    private void MoveIndicatorTo(WpfPoint pt, bool showGlow)
    {
        double r = PadDiameter / 2.0;
        double dx = pt.X - r;
        double dy = pt.Y - r;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        double maxR = r - 12;
        if (dist > maxR && dist > 0.1)
        {
            dx = dx / dist * maxR;
            dy = dy / dist * maxR;
        }

        double x = r + dx;
        double y = r + dy;

        if (_fingerDot != null)
        {
            Canvas.SetLeft(_fingerDot, x - _fingerDot.Width / 2.0);
            Canvas.SetTop(_fingerDot, y - _fingerDot.Height / 2.0);
            _fingerDot.Opacity = showGlow ? 1.0 : 0.65;
        }

        if (_activeGlowSpot != null)
        {
            _activeGlowSpot.Visibility = showGlow ? Visibility.Visible : Visibility.Collapsed;
            Canvas.SetLeft(_activeGlowSpot, x - _activeGlowSpot.Width / 2.0);
            Canvas.SetTop(_activeGlowSpot, y - _activeGlowSpot.Height / 2.0);
        }
    }

    private void ResetChevronHighlights()
    {
        var normal = _palette.ForegroundPrimary;
        if (_upChevron != null) _upChevron.Stroke = normal;
        if (_downChevron != null) _downChevron.Stroke = normal;
        if (_leftChevron != null) _leftChevron.Stroke = normal;
        if (_rightChevron != null) _rightChevron.Stroke = normal;
    }

    private void HighlightChevron(ushort vk)
    {
        ResetChevronHighlights();
        var active = _palette.AccentBrush;
        switch (vk)
        {
            case InputKeyInfo.VK_UP: if (_upChevron != null) _upChevron.Stroke = active; break;
            case InputKeyInfo.VK_DOWN: if (_downChevron != null) _downChevron.Stroke = active; break;
            case InputKeyInfo.VK_LEFT: if (_leftChevron != null) _leftChevron.Stroke = active; break;
            case InputKeyInfo.VK_RIGHT: if (_rightChevron != null) _rightChevron.Stroke = active; break;
        }
    }
}
