using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using ThumbBar.Controls;
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;
using MediaColor = System.Windows.Media.Color;

namespace ThumbBar.Views;

/// <summary>
/// Head-Anchored Compact 5-Item Thumb Arc Folder with true GPU-composited 60/120fps animations:
/// - All arc/clip geometries built & frozen ONCE (zero per-frame GetWidenedPathGeometry or DropShadow re-blur!)
/// - Native WPF GPU DoubleAnimation + native-DPI BitmapCache rotates the drawer smoothly out of & back into the ✕ orb
/// - Zero-layout GPU TranslateTransform arc scrolling with inertial momentum
/// - External high-contrast scrollbar & miniature satellite Lock orb fade in cleanly AFTER drawer unfurl completes
/// </summary>
public partial class ArcFolderWindow : Window
{
    private const double OpenAnimMs = 215.0;
    private const double CloseAnimMs = 185.0;

    private readonly InputEngine _inputEngine;
    private GlassPalette _palette;
    private SceneEntry? _folder;
    private SizingProfile _sizing = new();
    private DockEdge _edge = DockEdge.Right;
    private double _dpiScale = 1.0;
    private bool _curveUpward;
    private bool _isLocked;

    // Geometry in local canvas DIPs
    private WpfPoint _headPoint;       // 0° = Close (✕) orb
    private WpfPoint _pivotCenter;     // Virtual thumb-joint pivot
    private WpfPoint _lockCenter;      // Independent mini Lock orb
    private double _lockOrbSize = 26;
    private double _radius;
    private double _trackWidth;
    private double _scrollOrbitRadius;
    private double _firstItemAngleDeg;
    private double _sweepEndDeg;
    private double _itemStepDeg;
    private double _tuckedRotateDeg;

    // GPU animation state + lightweight frame profiler
    private bool _isArcShown;
    private bool _hasBeenShownOnce;
    private int _lastPhysW;
    private int _lastPhysH;
    private bool _isOpeningAnim;
    private bool _isClosingAnim;
    private int _animToken;
    private readonly Stopwatch _animProfWatch = new();
    private string _animProfName = "";
    private int _animProfFrames;
    private double _animProfFirstMs;
    private double _animProfLastMs;
    private double _animProfMaxGapMs;

    // Scroll & inertia state
    private double _scrollDeg;
    private double _maxScrollDeg;
    private double _angularVelocityDegPerFrame;
    private bool _isArcDragging;
    private double _lastDragAngleDeg;
    private WpfPoint _dragStartPt;
    private bool _hasMovedEnoughToScroll;

    private readonly List<ThumbActionButton> _itemButtons = new();
    private readonly List<ScaleTransform> _itemScales = new();
    private readonly List<TranslateTransform> _itemTranslates = new();

    private Canvas? _drawerMaskCanvas;
    private Canvas? _drawerRotator;
    private RotateTransform? _drawerRotate;
    private Canvas? _itemsClipCanvas;
    private Path? _trackPath;
    private Path? _outerRimPath;
    private Path? _scrollGroovePath;
    private Path? _scrollIndicatorPath;
    private Border? _closeButton;
    private RotateTransform? _closeRotate;
    private Border? _lockButton;
    private ContentPresenter? _lockIconHost;

    public bool IsLocked => _isLocked;
    public bool IsArcShown => _isArcShown;
    public bool IsOpen => _isArcShown && !_isClosingAnim;
    public string? OpenFolderId => _isArcShown ? _folder?.Id : null;

    public event Action? ClosedByUser;
    public event Action<ActionItem, WpfPoint>? DirectionPadRequestedFromArc;

    public ArcFolderWindow(InputEngine inputEngine, GlassPalette palette)
    {
        InitializeComponent();
        _inputEngine = inputEngine;
        _palette = palette;

        Win32.DisableTouchPressAndHold(this);
        SourceInitialized += (_, _) => Win32.MakeNoActivateTopmost(this);

        RootCanvas.PreviewMouseLeftButtonDown += OnCanvasMouseDown;
        RootCanvas.PreviewMouseMove += OnCanvasMouseMove;
        RootCanvas.PreviewMouseLeftButtonUp += OnCanvasMouseUp;
        RootCanvas.PreviewMouseWheel += OnCanvasMouseWheel;
    }

    public void PrewarmOffscreen(double dpiScale)
    {
        if (_hasBeenShownOnce) return;
        try
        {
            _dpiScale = dpiScale;
            RootCanvas.Visibility = Visibility.Collapsed;
            Left = -32000;
            Top = -32000;
            Width = 365;
            Height = 329;
            Show();
            _hasBeenShownOnce = true;
            _isArcShown = false;
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                _lastPhysW = (int)Math.Round(Width * dpiScale);
                _lastPhysH = (int)Math.Round(Height * dpiScale);
                Win32.SetWindowPos(hwnd, Win32.HWND_TOPMOST, -32000, -32000, _lastPhysW, _lastPhysH, Win32.SWP_NOACTIVATE);
            }
            DebugLogger.Info("UI", $"ArcFolder prewarmed offscreen ({_lastPhysW}x{_lastPhysH}px @ {dpiScale:0.##}x)");
        }
        catch { }
    }

    public void ApplyPalette(GlassPalette palette)
    {
        _palette = palette;
        if (_trackPath != null) _trackPath.Stroke = palette.ArcTrackBrush;
        if (_outerRimPath != null) _outerRimPath.Stroke = palette.BarBorder;
        foreach (var btn in _itemButtons) btn.ApplyPalette(palette);
        UpdateLockButtonVisual();
    }

    public void ShowForFolder(
        SceneEntry folder,
        WpfPoint headCenterDip,
        MonitorDescriptor monitor,
        DockEdge edge,
        SizingProfile sizing,
        GlassPalette palette)
    {
        var totalSw = Stopwatch.StartNew();
        StopAllAnimations();
        _animToken++;
        _folder = folder;
        _edge = edge;
        _sizing = sizing;
        _palette = palette;
        _dpiScale = monitor.DpiScale;
        _isLocked = false;
        _scrollDeg = 0;
        _angularVelocityDegPerFrame = 0;

        _radius = Math.Clamp(sizing.ArcRadius, 110, 240);
        double rawStep = Math.Clamp(sizing.ArcItemStepDeg, 12, 36);

        double minStepDeg = (sizing.ArcButtonSize * 1.09 / _radius) * 180.0 / Math.PI;
        _itemStepDeg = Math.Max(rawStep, Math.Round(minStepDeg, 1));

        double minHeadGapDeg = ((sizing.ButtonSize * 0.5 + sizing.ArcButtonSize * 0.5 + 7) / _radius) * 180.0 / Math.PI;
        _firstItemAngleDeg = Math.Max(_itemStepDeg, Math.Round(minHeadGapDeg, 1));

        double sweepSpan = Math.Clamp(sizing.ArcSweepAngleDeg, 52, 110);
        _sweepEndDeg = Math.Min(108, Math.Max(_firstItemAngleDeg + _itemStepDeg * 2, sweepSpan));

        var work = monitor.DipWorkArea;
        double dropNeeded = _radius * (1.0 - Math.Cos(_sweepEndDeg * Math.PI / 180.0)) + sizing.ArcButtonSize * 0.75;
        _curveUpward = (work.Bottom - headCenterDip.Y) < dropNeeded &&
                       (headCenterDip.Y - work.Top) > (work.Bottom - headCenterDip.Y);

        // Exact tuck rotation direction for all 4 quadrants:
        // When increasing ergonomicDeg sweeps CCW, tucking back behind 0° requires CW (+angle) rotation.
        bool isSweepCcw = (_edge == DockEdge.Right) ^ _curveUpward;
        _tuckedRotateDeg = (isSweepCcw ? 1.0 : -1.0) * (_sweepEndDeg + 14.0);

        _trackWidth = sizing.ArcButtonSize + 12;
        _scrollOrbitRadius = _radius + _trackWidth / 2.0 + 8.5;
        double lockOrbitR = _radius + _trackWidth / 2.0 + 28.0;
        double lockAngleDeg = Math.Clamp(_firstItemAngleDeg + (_sweepEndDeg - _firstItemAngleDeg) * 0.28, 20, 42);

        double pad = Math.Max(sizing.ButtonSize, sizing.ArcButtonSize) * 0.8 + 28;
        double minX = headCenterDip.X, maxX = headCenterDip.X;
        double minY = headCenterDip.Y, maxY = headCenterDip.Y;
        double pivotScreenY = _curveUpward ? headCenterDip.Y - _radius : headCenterDip.Y + _radius;

        void ExpandBounds(double deg, double rTest)
        {
            double rad = deg * Math.PI / 180.0;
            double sx = edge == DockEdge.Right
                ? headCenterDip.X - rTest * Math.Sin(rad)
                : headCenterDip.X + rTest * Math.Sin(rad);
            double sy = _curveUpward
                ? pivotScreenY + rTest * Math.Cos(rad)
                : pivotScreenY - rTest * Math.Cos(rad);
            if (sx < minX) minX = sx;
            if (sx > maxX) maxX = sx;
            if (sy < minY) minY = sy;
            if (sy > maxY) maxY = sy;
        }

        for (double deg = 0; deg <= _sweepEndDeg + 2; deg += 5)
            ExpandBounds(deg, _scrollOrbitRadius);
        ExpandBounds(lockAngleDeg, lockOrbitR);

        double winLeft = minX - pad;
        double winTop = minY - pad;
        double winWidth = Math.Max(140, (maxX - minX) + pad * 2);
        double winHeight = Math.Max(140, (maxY - minY) + pad * 2);

        _headPoint = new WpfPoint(headCenterDip.X - winLeft, headCenterDip.Y - winTop);
        _pivotCenter = new WpfPoint(_headPoint.X, _curveUpward ? _headPoint.Y - _radius : _headPoint.Y + _radius);
        _lockCenter = ArcAngleToPoint(lockAngleDeg, lockOrbitR);

        Left = winLeft;
        Top = winTop;
        Width = winWidth;
        Height = winHeight;

        var buildSw = Stopwatch.StartNew();
        BuildVisuals();
        long buildMs = buildSw.ElapsedMilliseconds;

        // Start fully tucked behind ✕ orb BEFORE moving onscreen so frame 0 has ZERO flash or snap.
        if (_drawerRotate != null) _drawerRotate.Angle = _tuckedRotateDeg;
        if (_drawerRotator != null) _drawerRotator.Opacity = 0.15;
        if (_closeButton != null) _closeButton.Opacity = 1.0;
        if (_closeRotate != null) _closeRotate.Angle = -45.0;
        RootCanvas.Visibility = Visibility.Visible;
        _isArcShown = true;

        var showSw = Stopwatch.StartNew();
        if (!_hasBeenShownOnce || !IsVisible)
        {
            Show();
            _hasBeenShownOnce = true;
        }
        long showMs = showSw.ElapsedMilliseconds;

        var swpSw = Stopwatch.StartNew();
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            // Recover cleanly if Win+D ("Show Desktop") ever minimized or cloaked the offscreen-parked HWND!
            if (WindowState == WindowState.Minimized || Win32.IsIconic(hwnd))
            {
                DebugLogger.Warn("UI", "ArcFolder HWND was minimized (likely after Win+D); restoring without activation");
                WindowState = WindowState.Normal;
                Win32.ShowWindow(hwnd, Win32.SW_SHOWNOACTIVATE);
            }

            int physX = (int)Math.Round(winLeft * _dpiScale);
            int physY = (int)Math.Round(winTop * _dpiScale);
            int physW = (int)Math.Round(winWidth * _dpiScale);
            int physH = (int)Math.Round(winHeight * _dpiScale);
            uint flags = Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW;
            if (physW == _lastPhysW && physH == _lastPhysH)
                flags |= Win32.SWP_NOSIZE;
            else
            {
                _lastPhysW = physW;
                _lastPhysH = physH;
            }
            Win32.SetWindowPos(hwnd, Win32.HWND_TOPMOST, physX, physY, physW, physH, flags);
        }
        long swpMs = swpSw.ElapsedMilliseconds;

        DebugLogger.Info("UI", $"ArcOpen '{folder.FolderName}' items={folder.FolderItems.Count} win={winWidth:0}x{winHeight:0} dpi={_dpiScale:0.##} build={buildMs}ms show={showMs}ms swp={swpMs}ms total={totalSw.ElapsedMilliseconds}ms tier={RenderCapability.Tier >> 16}");

        // Launch zero-shader rotational drawer pull-out!
        _isOpeningAnim = true;
        _isClosingAnim = false;
        int token = _animToken;
        StartAnimProfiler("ArcOpen");

        var openEase = new CubicEase { EasingMode = EasingMode.EaseOut };
        var rotAnim = new DoubleAnimation(_tuckedRotateDeg, 0.0, TimeSpan.FromMilliseconds(OpenAnimMs))
        {
            EasingFunction = openEase
        };
        rotAnim.Completed += (_, _) =>
        {
            if (token != _animToken) return;
            _isOpeningAnim = false;
            StopAnimProfiler();
            if (_drawerRotate != null)
            {
                _drawerRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                _drawerRotate.Angle = 0.0;
            }
            if (_drawerRotator != null)
            {
                _drawerRotator.BeginAnimation(OpacityProperty, null);
                _drawerRotator.Opacity = 1.0;
            }
            LayoutArcItems(interactive: true);
            RevealAccessoriesAfterUnfurl(token);
        };

        _drawerRotate?.BeginAnimation(RotateTransform.AngleProperty, rotAnim);
        _drawerRotator?.BeginAnimation(OpacityProperty, new DoubleAnimation(0.15, 1.0, TimeSpan.FromMilliseconds(110)) { EasingFunction = openEase });
        _closeRotate?.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-45.0, 0.0, TimeSpan.FromMilliseconds(200)) { EasingFunction = openEase });
    }

    public bool HitTestScreenPoint(int physicalX, int physicalY, double dpiScale)
    {
        if (!IsOpen) return false;
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !Win32.GetWindowRect(hwnd, out var rect)) return false;

        double localX = (physicalX - rect.Left) / dpiScale;
        double localY = (physicalY - rect.Top) / dpiScale;

        double distHead = Math.Sqrt(Math.Pow(localX - _headPoint.X, 2) + Math.Pow(localY - _headPoint.Y, 2));
        if (distHead <= _sizing.ButtonSize * 0.72) return true;

        double distLock = Math.Sqrt(Math.Pow(localX - _lockCenter.X, 2) + Math.Pow(localY - _lockCenter.Y, 2));
        if (distLock <= _lockOrbSize * 0.85) return true;

        double distPivot = Math.Sqrt(Math.Pow(localX - _pivotCenter.X, 2) + Math.Pow(localY - _pivotCenter.Y, 2));
        double bandHalf = _trackWidth * 0.62;
        if (Math.Abs(distPivot - _radius) <= bandHalf)
        {
            double deg = PointToArcAngleDeg(new WpfPoint(localX, localY));
            if (deg >= -8 && deg <= _sweepEndDeg + 8)
                return true;
        }
        return false;
    }

    private void BuildVisuals()
    {
        RootCanvas.Children.Clear();
        _itemButtons.Clear();
        _itemScales.Clear();
        _itemTranslates.Clear();

        if (_folder == null) return;

        // Static frozen geometries built ONCE — never regenerated on animation frames!
        var fullArcGeo = CreateArcGeometry(_radius, 0, _sweepEndDeg);
        fullArcGeo.Freeze();

        var fullOuterRimGeo = CreateArcGeometry(_radius + _trackWidth / 2.0, 0, _sweepEndDeg);
        fullOuterRimGeo.Freeze();

        var clipPen = new System.Windows.Media.Pen(System.Windows.Media.Brushes.Black, _trackWidth - 2.0)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        var staticItemsClip = fullArcGeo.GetWidenedPathGeometry(clipPen);
        staticItemsClip.Freeze();

        var staticSectorMask = CreateSectorClipGeometry(-1.5, _sweepEndDeg + 26.0, _radius + _trackWidth / 2.0 + 36.0);
        staticSectorMask.Freeze();

        // 1. Static wedge mask canvas (hides tucked drawer cleanly behind the ✕ orb while preserving outer shadow!)
        _drawerMaskCanvas = new Canvas
        {
            Width = Width,
            Height = Height,
            Background = System.Windows.Media.Brushes.Transparent,
            Clip = staticSectorMask
        };
        RootCanvas.Children.Add(_drawerMaskCanvas);

        // 2. Rotating drawer assembly pivoting smoothly around _pivotCenter on GPU
        _drawerRotate = new RotateTransform(_tuckedRotateDeg, _pivotCenter.X, _pivotCenter.Y);
        _drawerRotator = new Canvas
        {
            Width = Width,
            Height = Height,
            Background = System.Windows.Media.Brushes.Transparent,
            RenderTransform = _drawerRotate
        };
        _drawerMaskCanvas.Children.Add(_drawerRotator);

        // Zero-shader soft vector shadow halos behind curved ribbon (100x faster than DropShadowEffect on RDP/Tier-0!)
        byte shadowOuterA = _palette.IsDark ? (byte)28 : (byte)16;
        byte shadowInnerA = _palette.IsDark ? (byte)46 : (byte)28;
        var shadowOuterBrush = new SolidColorBrush(MediaColor.FromArgb(shadowOuterA, 15, 23, 42));
        shadowOuterBrush.Freeze();
        var shadowInnerBrush = new SolidColorBrush(MediaColor.FromArgb(shadowInnerA, 15, 23, 42));
        shadowInnerBrush.Freeze();

        var shadowOuter = new Path
        {
            Data = fullArcGeo,
            Stroke = shadowOuterBrush,
            StrokeThickness = _trackWidth + 9.0,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            RenderTransform = new TranslateTransform(0, 2.0),
            IsHitTestVisible = false
        };
        _drawerRotator.Children.Add(shadowOuter);

        var shadowInner = new Path
        {
            Data = fullArcGeo,
            Stroke = shadowInnerBrush,
            StrokeThickness = _trackWidth + 4.0,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            RenderTransform = new TranslateTransform(0, 1.2),
            IsHitTestVisible = false
        };
        _drawerRotator.Children.Add(shadowInner);

        // Curved glass drawer ribbon (pure frozen vector — zero CPU pixel shader!)
        _trackPath = new Path
        {
            Data = fullArcGeo,
            Stroke = _palette.ArcTrackBrush,
            StrokeThickness = _trackWidth,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        _drawerRotator.Children.Add(_trackPath);

        _outerRimPath = new Path
        {
            Data = fullOuterRimGeo,
            Stroke = _palette.BarBorder,
            StrokeThickness = 1.0,
            Opacity = 0.65,
            IsHitTestVisible = false
        };
        _drawerRotator.Children.Add(_outerRimPath);

        // 3. Statically clipped drawer interior canvas with GPU-translated button hosts
        _itemsClipCanvas = new Canvas
        {
            Width = Width,
            Height = Height,
            Background = System.Windows.Media.Brushes.Transparent,
            Clip = staticItemsClip
        };
        _drawerRotator.Children.Add(_itemsClipCanvas);

        double visibleSpan = Math.Max(0, _sweepEndDeg - _firstItemAngleDeg);
        double totalItemSpan = Math.Max(0, (_folder.FolderItems.Count - 1) * _itemStepDeg);
        _maxScrollDeg = Math.Max(0, totalItemSpan - visibleSpan);

        foreach (var item in _folder.FolderItems)
        {
            var btn = new ThumbActionButton(
                _inputEngine,
                _palette,
                _sizing.ArcButtonSize,
                action: item,
                isInsideArc: true,
                dockEdge: _edge,
                getDpiScale: () => _dpiScale);

            var scrollScale = new ScaleTransform(1.0, 1.0);
            var scrollTranslate = new TranslateTransform(0.0, 0.0);
            var group = new TransformGroup();
            group.Children.Add(scrollScale);
            group.Children.Add(scrollTranslate);

            var host = new Border
            {
                Width = _sizing.ArcButtonSize,
                Height = _sizing.ArcButtonSize,
                RenderTransformOrigin = new WpfPoint(0.5, 0.5),
                RenderTransform = group,
                Child = btn
            };
            Canvas.SetLeft(host, 0);
            Canvas.SetTop(host, 0);

            btn.ActionTriggered += OnArcItemTriggered;
            btn.DirectionPadRequested += (act, _) =>
            {
                var headDip = new WpfPoint(Left + _headPoint.X, Top + _headPoint.Y);
                CloseArcImmediate();
                DirectionPadRequestedFromArc?.Invoke(act, headDip);
            };

            _itemButtons.Add(btn);
            _itemScales.Add(scrollScale);
            _itemTranslates.Add(scrollTranslate);
            _itemsClipCanvas.Children.Add(host);
        }

        // 4. External Curved Scrollbar (hidden during unfurl, smoothly fades in once drawer finishes opening!)
        if (_maxScrollDeg > 1)
        {
            double grooveStart = Math.Max(4, _firstItemAngleDeg - _itemStepDeg * 0.45);
            var grooveGeo = CreateArcGeometry(_scrollOrbitRadius, grooveStart, _sweepEndDeg);
            grooveGeo.Freeze();

            _scrollGroovePath = new Path
            {
                Stroke = _palette.IsDark
                    ? new SolidColorBrush(MediaColor.FromArgb(145, 226, 232, 240))
                    : new SolidColorBrush(MediaColor.FromArgb(145, 148, 163, 184)),
                StrokeThickness = 5.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Opacity = 0.0,
                IsHitTestVisible = false,
                Data = grooveGeo
            };
            RootCanvas.Children.Add(_scrollGroovePath);

            _scrollIndicatorPath = new Path
            {
                Stroke = _palette.AccentBrush,
                StrokeThickness = 3.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Opacity = 0.0,
                IsHitTestVisible = false
            };
            RootCanvas.Children.Add(_scrollIndicatorPath);
        }
        else
        {
            _scrollGroovePath = null;
            _scrollIndicatorPath = null;
        }

        // 5. Independent miniature satellite Lock orb (fades in after drawer finishes opening)
        _lockOrbSize = 26;
        _lockIconHost = new ContentPresenter
        {
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        _lockButton = new Border
        {
            Width = _lockOrbSize,
            Height = _lockOrbSize,
            CornerRadius = new CornerRadius(_lockOrbSize / 2.0),
            BorderThickness = new Thickness(1),
            Opacity = 0.0,
            IsHitTestVisible = false,
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = Loc.T("锁定圆弧（点击功能后不自动收起）", "Pin arc drawer open"),
            Child = _lockIconHost
        };
        Win32.DisableTouchPressAndHold(_lockButton);
        _lockButton.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            _isLocked = !_isLocked;
            UpdateLockButtonVisual();
        };
        Canvas.SetLeft(_lockButton, _lockCenter.X - _lockOrbSize / 2.0);
        Canvas.SetTop(_lockButton, _lockCenter.Y - _lockOrbSize / 2.0);
        RootCanvas.Children.Add(_lockButton);
        UpdateLockButtonVisual();

        // 6. Head Close (✕) orb at 0° — opaque from frame 0 (zero flash!) with smooth rotation
        double closeSize = _sizing.ButtonSize;
        var closeIcon = VectorIconFactory.TryCreateIcon("close", "✕", Math.Max(14, closeSize * 0.36), System.Windows.Media.Brushes.White);
        _closeRotate = new RotateTransform(-45);
        _closeButton = new Border
        {
            Width = closeSize,
            Height = closeSize,
            CornerRadius = new CornerRadius(closeSize / 2.0),
            Background = _palette.CloseButtonBackground,
            BorderBrush = _palette.BarBorder,
            BorderThickness = new Thickness(1.1),
            Cursor = System.Windows.Input.Cursors.Hand,
            RenderTransformOrigin = new WpfPoint(0.5, 0.5),
            RenderTransform = _closeRotate,
            ToolTip = Loc.T("关闭分组", "Close folder"),
            Child = closeIcon ?? new TextBlock
            {
                Text = "✕",
                FontSize = Math.Max(14, closeSize * 0.36),
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.White,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Win32.DisableTouchPressAndHold(_closeButton);
        _closeButton.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            CloseArc();
        };
        Canvas.SetLeft(_closeButton, _headPoint.X - closeSize / 2.0);
        Canvas.SetTop(_closeButton, _headPoint.Y - closeSize / 2.0);
        RootCanvas.Children.Add(_closeButton);

        // Initial GPU transform layout for all items
        LayoutArcItems(interactive: false);
    }

    private void RevealAccessoriesAfterUnfurl(int token)
    {
        if (token != _animToken || _isClosingAnim) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(125);

        if (_lockButton != null)
        {
            _lockButton.IsHitTestVisible = true;
            _lockButton.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, dur) { EasingFunction = ease });
        }
        if (_scrollGroovePath != null)
        {
            _scrollGroovePath.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, dur) { EasingFunction = ease });
        }
        if (_scrollIndicatorPath != null)
        {
            _scrollIndicatorPath.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 0.96, dur) { EasingFunction = ease });
        }
    }

    private void HideAccessoriesImmediate()
    {
        if (_lockButton != null)
        {
            _lockButton.BeginAnimation(OpacityProperty, null);
            _lockButton.Opacity = 0.0;
            _lockButton.IsHitTestVisible = false;
        }
        if (_scrollGroovePath != null)
        {
            _scrollGroovePath.BeginAnimation(OpacityProperty, null);
            _scrollGroovePath.Opacity = 0.0;
        }
        if (_scrollIndicatorPath != null)
        {
            _scrollIndicatorPath.BeginAnimation(OpacityProperty, null);
            _scrollIndicatorPath.Opacity = 0.0;
        }
    }

    private void UpdateLockButtonVisual()
    {
        if (_lockButton == null || _lockIconHost == null) return;
        _lockButton.Background = _isLocked ? _palette.AccentSoftBrush : _palette.ButtonBackground;
        _lockButton.BorderBrush = _isLocked ? _palette.AccentBrush : _palette.ButtonBorder;
        var fg = _isLocked ? System.Windows.Media.Brushes.White : _palette.ForegroundPrimary;
        _lockIconHost.Content = VectorIconFactory.TryCreateIcon(null, _isLocked ? "🔒" : "🔓", 12, fg);
    }

    /// <summary>
    /// Zero-layout GPU positioning using TranslateTransform + ScaleTransform (never triggers Measure/Arrange!).
    /// </summary>
    private void LayoutArcItems(bool interactive = true)
    {
        if (_itemsClipCanvas == null) return;

        double halfBtn = _sizing.ArcButtonSize / 2.0;
        double visibleMin = _firstItemAngleDeg;
        double visibleMax = _sweepEndDeg;
        double fadeNear = Math.Max(10, _itemStepDeg * 0.78);
        double fadeFar = Math.Max(12, _itemStepDeg * 1.05);

        for (int i = 0; i < _itemButtons.Count; i++)
        {
            var btn = _itemButtons[i];
            var scale = _itemScales[i];
            var translate = _itemTranslates[i];
            if (_itemsClipCanvas.Children[i] is not FrameworkElement host) continue;

            double angle = _firstItemAngleDeg + i * _itemStepDeg - _scrollDeg;

            double t;
            if (angle < visibleMin)
            {
                double d = visibleMin - angle;
                if (d >= fadeNear) { host.Visibility = Visibility.Collapsed; continue; }
                t = 1.0 - (d / fadeNear);
            }
            else if (angle > visibleMax)
            {
                double d = angle - visibleMax;
                if (d >= fadeFar) { host.Visibility = Visibility.Collapsed; continue; }
                t = 1.0 - (d / fadeFar);
            }
            else
            {
                t = 1.0;
            }

            if (host.Visibility != Visibility.Visible) host.Visibility = Visibility.Visible;

            double eased = t * t * (3.0 - 2.0 * t);
            host.Opacity = eased;
            double s = 0.76 + 0.24 * eased;
            scale.ScaleX = s;
            scale.ScaleY = s;

            btn.IsHitTestVisible = interactive && !_hasMovedEnoughToScroll && eased > 0.52;

            var pt = ArcAngleToPoint(angle, _radius);
            translate.X = pt.X - halfBtn;
            translate.Y = pt.Y - halfBtn;
        }

        if (_scrollIndicatorPath != null && _maxScrollDeg > 1)
        {
            double grooveStart = Math.Max(4, _firstItemAngleDeg - _itemStepDeg * 0.45);
            double grooveSpan = Math.Max(12, _sweepEndDeg - grooveStart);
            double visSpan = Math.Max(10, _sweepEndDeg - _firstItemAngleDeg);
            double totalDeg = visSpan + _maxScrollDeg;
            double thumbFraction = Math.Clamp(visSpan / totalDeg, 0.20, 0.82);
            double thumbSpan = grooveSpan * thumbFraction;
            double progress = Math.Clamp(_scrollDeg / _maxScrollDeg, 0.0, 1.0);
            double indStart = grooveStart + progress * (grooveSpan - thumbSpan);
            double indEnd = indStart + thumbSpan;

            var indGeo = CreateArcGeometry(_scrollOrbitRadius, indStart, indEnd);
            indGeo.Freeze();
            _scrollIndicatorPath.Data = indGeo;
        }
    }

    private void OnArcItemTriggered(ActionItem item)
    {
        if (!_isLocked && item.Kind != ActionKind.DirectionTrackball && item.Kind != ActionKind.ModifierHoldLock)
        {
            CloseArc();
        }
    }

    public void CloseArc()
    {
        if (!_isArcShown || _isClosingAnim) return;

        CompositionTarget.Rendering -= OnInertiaFrame;
        _isArcDragging = false;
        _hasMovedEnoughToScroll = false;
        _isOpeningAnim = false;
        _isClosingAnim = true;
        int token = ++_animToken;

        HideAccessoriesImmediate();

        // Disable hits immediately so accidental clicks mid-close don't fire
        foreach (var btn in _itemButtons) btn.IsHitTestVisible = false;

        double startAngle = _drawerRotate?.Angle ?? 0.0;
        StartAnimProfiler("ArcClose");

        var closeEase = new CubicEase { EasingMode = EasingMode.EaseIn };
        var rotAnim = new DoubleAnimation(startAngle, _tuckedRotateDeg, TimeSpan.FromMilliseconds(CloseAnimMs))
        {
            EasingFunction = closeEase
        };
        rotAnim.Completed += (_, _) =>
        {
            if (token != _animToken) return;
            _isClosingAnim = false;
            StopAnimProfiler();
            if (_drawerRotator != null)
            {
                _drawerRotator.BeginAnimation(OpacityProperty, null);
            }
            _drawerRotate?.BeginAnimation(RotateTransform.AngleProperty, null);
            _closeRotate?.BeginAnimation(RotateTransform.AngleProperty, null);
            _closeButton?.BeginAnimation(OpacityProperty, null);
            ParkOffscreen();
            ClosedByUser?.Invoke();
        };

        _drawerRotate?.BeginAnimation(RotateTransform.AngleProperty, rotAnim);
        _drawerRotator?.BeginAnimation(OpacityProperty, new DoubleAnimation(_drawerRotator.Opacity, 0.0, TimeSpan.FromMilliseconds(CloseAnimMs - 10)) { EasingFunction = closeEase });
        _closeRotate?.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(_closeRotate.Angle, -45.0, TimeSpan.FromMilliseconds(CloseAnimMs)) { EasingFunction = closeEase });
        _closeButton?.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(105))
        {
            BeginTime = TimeSpan.FromMilliseconds(75),
            EasingFunction = closeEase
        });
    }

    public void CloseArcImmediate()
    {
        _animToken++;
        StopAllAnimations();
        HideAccessoriesImmediate();
        _isArcDragging = false;
        _hasMovedEnoughToScroll = false;
        ParkOffscreen();
        ClosedByUser?.Invoke();
    }

    /// <summary>
    /// Keeps the Win32 layered surface warm offscreen instead of calling Hide()/Show(),
    /// eliminating the 70-194ms layered-window recreation stall on every subsequent open in RDP!
    /// </summary>
    private void ParkOffscreen()
    {
        _isArcShown = false;
        _folder = null;
        RootCanvas.Visibility = Visibility.Collapsed;
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            Win32.SetWindowPos(hwnd, Win32.HWND_TOPMOST, -32000, -32000, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }
    }

    private void StopAllAnimations()
    {
        _isOpeningAnim = false;
        _isClosingAnim = false;
        StopAnimProfiler(logResult: false);
        CompositionTarget.Rendering -= OnInertiaFrame;
        _drawerRotate?.BeginAnimation(RotateTransform.AngleProperty, null);
        if (_drawerRotator != null)
        {
            _drawerRotator.BeginAnimation(OpacityProperty, null);
        }
        _closeRotate?.BeginAnimation(RotateTransform.AngleProperty, null);
        _closeButton?.BeginAnimation(OpacityProperty, null);
    }

    private void StartAnimProfiler(string name)
    {
        _animProfName = name;
        _animProfFrames = 0;
        _animProfFirstMs = -1;
        _animProfLastMs = 0;
        _animProfMaxGapMs = 0;
        _animProfWatch.Restart();
        CompositionTarget.Rendering -= OnAnimProfTick;
        CompositionTarget.Rendering += OnAnimProfTick;
    }

    private void OnAnimProfTick(object? sender, EventArgs e)
    {
        double now = _animProfWatch.Elapsed.TotalMilliseconds;
        if (_animProfFrames == 0) _animProfFirstMs = now;
        else
        {
            double gap = now - _animProfLastMs;
            if (gap > _animProfMaxGapMs) _animProfMaxGapMs = gap;
        }
        _animProfLastMs = now;
        _animProfFrames++;
    }

    private void StopAnimProfiler(bool logResult = true)
    {
        CompositionTarget.Rendering -= OnAnimProfTick;
        if (!_animProfWatch.IsRunning) return;
        double totalMs = _animProfWatch.Elapsed.TotalMilliseconds;
        _animProfWatch.Stop();
        if (logResult && totalMs > 0)
        {
            double avgFps = _animProfFrames / (totalMs / 1000.0);
            DebugLogger.Info("ANIM", $"{_animProfName}: frames={_animProfFrames} avgFps={avgFps:0.0} firstFrame={_animProfFirstMs:0.0}ms maxGap={_animProfMaxGapMs:0.0}ms total={totalMs:0.0}ms tier={RenderCapability.Tier >> 16} rdp={Win32.IsRemoteSession()}");
        }
    }

    // === Silky GPU Inertia Arc Scrolling ===

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_maxScrollDeg <= 0.5 || _isOpeningAnim || _isClosingAnim) return;

        var pt = e.GetPosition(RootCanvas);
        if ((pt - _headPoint).Length <= _sizing.ButtonSize * 0.58) return;
        if ((pt - _lockCenter).Length <= _lockOrbSize * 0.72) return;

        double dist = Math.Sqrt(Math.Pow(pt.X - _pivotCenter.X, 2) + Math.Pow(pt.Y - _pivotCenter.Y, 2));
        if (Math.Abs(dist - _radius) > _trackWidth * 0.85) return;

        _isArcDragging = true;
        _hasMovedEnoughToScroll = false;
        _dragStartPt = pt;
        _lastDragAngleDeg = PointToArcAngleDeg(pt);
        _angularVelocityDegPerFrame = 0;
        CompositionTarget.Rendering -= OnInertiaFrame;
    }

    private void OnCanvasMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isArcDragging || e.LeftButton != MouseButtonState.Pressed) return;

        var pt = e.GetPosition(RootCanvas);
        if (!_hasMovedEnoughToScroll)
        {
            double moveDist = (pt - _dragStartPt).Length;
            if (moveDist < 6.0) return;

            _hasMovedEnoughToScroll = true;
            foreach (var btn in _itemButtons)
            {
                btn.CancelArcPress();
                btn.IsHitTestVisible = false;
            }
            RootCanvas.CaptureMouse();
        }

        double currentAngle = PointToArcAngleDeg(pt);
        double delta = currentAngle - _lastDragAngleDeg;
        _lastDragAngleDeg = currentAngle;

        double newScroll = _scrollDeg - delta;
        if (newScroll < 0 || newScroll > _maxScrollDeg)
            newScroll = _scrollDeg - delta * 0.28;

        _angularVelocityDegPerFrame = _angularVelocityDegPerFrame * 0.35 + (-delta) * 0.65;
        _scrollDeg = Math.Clamp(newScroll, -14, _maxScrollDeg + 14);
        LayoutArcItems(interactive: false);
    }

    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isArcDragging) return;
        _isArcDragging = false;
        bool wasScrolling = _hasMovedEnoughToScroll;
        _hasMovedEnoughToScroll = false;

        if (RootCanvas.IsMouseCaptured) RootCanvas.ReleaseMouseCapture();
        LayoutArcItems(interactive: true);

        if (wasScrolling || _scrollDeg < 0 || _scrollDeg > _maxScrollDeg)
        {
            CompositionTarget.Rendering -= OnInertiaFrame;
            CompositionTarget.Rendering += OnInertiaFrame;
        }
    }

    private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_maxScrollDeg <= 0.5 || _isClosingAnim) return;
        _scrollDeg = Math.Clamp(_scrollDeg - Math.Sign(e.Delta) * (_itemStepDeg * 0.85), 0, _maxScrollDeg);
        LayoutArcItems(interactive: true);
        e.Handled = true;
    }

    private void OnInertiaFrame(object? sender, EventArgs e)
    {
        if (_isArcDragging || _isClosingAnim)
        {
            CompositionTarget.Rendering -= OnInertiaFrame;
            return;
        }

        _scrollDeg += _angularVelocityDegPerFrame;
        _angularVelocityDegPerFrame *= 0.91;

        if (_scrollDeg < 0)
        {
            _scrollDeg *= 0.74;
            _angularVelocityDegPerFrame *= 0.45;
            if (Math.Abs(_scrollDeg) < 0.15) _scrollDeg = 0;
        }
        else if (_scrollDeg > _maxScrollDeg)
        {
            _scrollDeg = _maxScrollDeg + (_scrollDeg - _maxScrollDeg) * 0.74;
            _angularVelocityDegPerFrame *= 0.45;
            if (Math.Abs(_scrollDeg - _maxScrollDeg) < 0.15) _scrollDeg = _maxScrollDeg;
        }

        LayoutArcItems(interactive: true);

        if (Math.Abs(_angularVelocityDegPerFrame) < 0.06 && _scrollDeg >= 0 && _scrollDeg <= _maxScrollDeg)
        {
            CompositionTarget.Rendering -= OnInertiaFrame;
        }
    }

    // === Head-Anchored Arc Math ===

    private WpfPoint ArcAngleToPoint(double ergonomicDeg, double r)
    {
        double rad = ergonomicDeg * Math.PI / 180.0;
        double inwardX = r * Math.Sin(rad);
        double verticalOffset = r * Math.Cos(rad);

        double x = _edge == DockEdge.Right
            ? _pivotCenter.X - inwardX
            : _pivotCenter.X + inwardX;
        double y = _curveUpward
            ? _pivotCenter.Y + verticalOffset
            : _pivotCenter.Y - verticalOffset;

        return new WpfPoint(x, y);
    }

    private double PointToArcAngleDeg(WpfPoint pt)
    {
        double inwardX = _edge == DockEdge.Right
            ? _pivotCenter.X - pt.X
            : pt.X - _pivotCenter.X;
        double verticalOffset = _curveUpward
            ? pt.Y - _pivotCenter.Y
            : _pivotCenter.Y - pt.Y;

        return Math.Atan2(inwardX, verticalOffset) * 180.0 / Math.PI;
    }

    private PathGeometry CreateArcGeometry(double r, double startDeg, double endDeg)
    {
        var p1 = ArcAngleToPoint(startDeg, r);
        var p2 = ArcAngleToPoint(endDeg, r);
        bool isCcw = (_edge == DockEdge.Right) ^ _curveUpward;
        var sweepDir = isCcw ? SweepDirection.Counterclockwise : SweepDirection.Clockwise;

        var fig = new PathFigure { StartPoint = p1, IsClosed = false };
        fig.Segments.Add(new ArcSegment
        {
            Point = p2,
            Size = new WpfSize(r, r),
            IsLargeArc = Math.Abs(endDeg - startDeg) > 180.0,
            SweepDirection = sweepDir
        });

        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        return geo;
    }

    private PathGeometry CreateSectorClipGeometry(double startDeg, double endDeg, double outerRadius)
    {
        var p1 = ArcAngleToPoint(startDeg, outerRadius);
        var p2 = ArcAngleToPoint(endDeg, outerRadius);
        bool isCcw = (_edge == DockEdge.Right) ^ _curveUpward;
        var sweepDir = isCcw ? SweepDirection.Counterclockwise : SweepDirection.Clockwise;

        var fig = new PathFigure { StartPoint = _pivotCenter, IsClosed = true };
        fig.Segments.Add(new LineSegment(p1, false));
        fig.Segments.Add(new ArcSegment
        {
            Point = p2,
            Size = new WpfSize(outerRadius, outerRadius),
            IsLargeArc = Math.Abs(endDeg - startDeg) > 180.0,
            SweepDirection = sweepDir
        });
        fig.Segments.Add(new LineSegment(_pivotCenter, false));

        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        return geo;
    }
}
