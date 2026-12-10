using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ThumbBar.Controls;
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;
using WpfPoint = System.Windows.Point;

namespace ThumbBar.Views;

public partial class FloatingBarWindow : Window
{
    private const double ShellPadding = 6.0;
    private const double InwardShadowMargin = 14.0;
    private const double DetachThresholdDip = 4.5;

    private readonly ConfigService _configService;
    private readonly SceneResolver _sceneResolver;
    private readonly InputEngine _inputEngine;
    private readonly DisplayManager _displayManager;
    private readonly ThemeService _themeService;
    private readonly OutsideTapHook _outsideTapHook = new();
    private readonly ArcFolderWindow _arcWindow;
    private readonly DirectionPadWindow _directionPadWindow;
    private readonly DispatcherTimer _autoCollapseTimer;

    private MonitorDescriptor? _currentMonitor;
    private ScreenProfile? _currentScreenProfile;
    private SceneProfile? _currentScene;
    private ThumbActionButton? _activeFolderButton;
    private ThumbActionButton? _activeDirectionButton;
    private readonly List<ThumbActionButton> _barButtons = new();

    private bool _isHalfHidden;
    private bool _isAnimatingHide;
    private int _hideAnimToken;
    private bool _isAutoHidePinned;
    private bool _hasInitializedAutoCollapseState;
    private bool _hasPrewarmedArc;

    // Bar drag & liquid edge-peel state
    private bool _isDraggingBar;
    private bool _isShellPendingDrag;
    private bool _hasDetachedFromEdge;
    private DockEdge _dragOriginEdge;
    private double _dragOriginBezelDipX;
    private WpfPoint _dragStartScreenDip;
    private double _dragStartLeft;
    private double _dragStartTop;
    private double _renderedBtnSize = 46;

    public MonitorDescriptor? CurrentMonitor => _currentMonitor;
    public ScreenProfile? CurrentScreenProfile => _currentScreenProfile;
    public bool IsHalfHidden => _isHalfHidden;
    public bool IsAutoCollapseEnabled => _currentScreenProfile?.AutoCollapseAfterUse ?? false;

    public event Action? OpenSettingsRequested;
    public event Action? OpenCalibrationRequested;
    public event Action? ExitRequested;

    public FloatingBarWindow(
        ConfigService configService,
        SceneResolver sceneResolver,
        InputEngine inputEngine,
        DisplayManager displayManager,
        ThemeService themeService)
    {
        InitializeComponent();
        _configService = configService;
        _sceneResolver = sceneResolver;
        _inputEngine = inputEngine;
        _displayManager = displayManager;
        _themeService = themeService;

        Win32.DisableTouchPressAndHold(this);
        Win32.DisableTouchPressAndHold(BarShell);
        Win32.DisableTouchPressAndHold(HalfHidePill);
        Win32.DisableTouchPressAndHold(AutoHidePinOrb);

        _arcWindow = new ArcFolderWindow(_inputEngine, _themeService.Current);
        _arcWindow.ClosedByUser += OnArcClosed;
        _arcWindow.DirectionPadRequestedFromArc += OnDirectionPadRequestedFromArc;

        _directionPadWindow = new DirectionPadWindow(_inputEngine, _themeService.Current);
        _directionPadWindow.ClosedByUser += OnDirectionPadClosed;

        // Mode B forgiving idle auto-collapse timer (1.45s after last key press)
        _autoCollapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1450) };
        _autoCollapseTimer.Tick += (_, _) =>
        {
            _autoCollapseTimer.Stop();
            if (ShouldAutoCollapseNow())
            {
                SetHalfHidden(true, animate: true);
            }
        };

        SourceInitialized += (_, _) =>
        {
            Win32.MakeNoActivateTopmost(this);
            var source = System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            source?.AddHook(DisplayWndProc);
            RefreshDisplayAndLayout();
        };

        SizeChanged += (_, _) =>
        {
            if (!_isDraggingBar && !_isAnimatingHide && IsLoaded)
            {
                PositionOnCurrentMonitor();
            }
        };

        BarShell.MouseLeftButtonDown += OnShellEmptyDown;
        BarShell.MouseMove += OnShellDragMove;
        BarShell.MouseLeftButtonUp += OnShellDragUp;
        BarShell.LostMouseCapture += (_, _) => EndBarDrag(commit: false);
        BarShell.MouseRightButtonUp += OnBarRightClick;

        AutoHidePinOrb.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            _isAutoHidePinned = !_isAutoHidePinned;
            if (_isAutoHidePinned) _autoCollapseTimer.Stop();
            UpdateAutoHidePinVisual();
            RefreshOutsideTapWatcher();
        };

        HalfHidePill.PreviewMouseLeftButtonDown += OnHalfHidePointerDown;
        HalfHidePill.PreviewMouseMove += OnHalfHidePointerMove;
        HalfHidePill.PreviewMouseLeftButtonUp += OnHalfHidePointerUp;
        HalfHidePill.MouseRightButtonUp += OnBarRightClick;

        _themeService.ThemeChanged += palette => Dispatcher.BeginInvoke(() => ApplyPalette(palette));
        _configService.ConfigChanged += () => Dispatcher.BeginInvoke(RefreshAll);
        _displayManager.DisplaysChanged += () => Dispatcher.BeginInvoke(RefreshDisplayAndLayout);

        ApplyPalette(_themeService.Current);
    }

    public void OnForegroundProcessChanged(string processName)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var nextScene = _sceneResolver.ResolveSceneForProcess(_configService.Config, processName);
            if (_currentScene == null || _currentScene.Id != nextScene.Id)
            {
                _currentScene = nextScene;
                CloseOpenPopups();
                RebuildButtons();
                PositionOnCurrentMonitor();
            }
        });
    }

    public void RefreshAll()
    {
        _inputEngine.PreferredMode = _configService.Config.InputBackend;
        _inputEngine.SetPreferredInterceptionSlot(_configService.Config.PreferredInterceptionSlot);
        EnsureCurrentScreenProfile();
        var sizing = GetActiveSizing();
        _themeService.Update(_configService.Config.ThemeMode, sizing.SurfaceOpacity);

        if (_currentScene != null)
        {
            _currentScene = _configService.Config.Scenes.FirstOrDefault(s => s.Id == _currentScene.Id)
                         ?? _configService.Config.Scenes.FirstOrDefault(s => s.Kind == SceneKind.GlobalDefault)
                         ?? _configService.Config.Scenes.First();
        }
        else
        {
            _currentScene = _configService.Config.Scenes.FirstOrDefault(s => s.Kind == SceneKind.GlobalDefault)
                         ?? _configService.Config.Scenes.First();
        }

        CloseOpenPopups();
        RebuildButtons();
        RefreshDisplayAndLayout();
    }

    public void ToggleAutoCollapseMode()
    {
        EnsureCurrentScreenProfile();
        if (_currentScreenProfile == null) return;

        _currentScreenProfile.AutoCollapseAfterUse = !_currentScreenProfile.AutoCollapseAfterUse;
        _isAutoHidePinned = false;
        _configService.Save();

        if (_currentScreenProfile.AutoCollapseAfterUse && !_isHalfHidden)
        {
            SetHalfHidden(true, animate: true);
        }
        else if (!_currentScreenProfile.AutoCollapseAfterUse && _isHalfHidden)
        {
            SetHalfHidden(false, animate: true);
        }
        UpdateAutoHidePinVisual();
    }

    public void ToggleHalfHide() => SetHalfHidden(!_isHalfHidden, animate: true);

    /// <summary>
    /// Smoothly retracts the intact bar straight into the screen bezel (or slides it cleanly out),
    /// keeping the Win32 layered window at a constant size (Visibility.Hidden instead of Collapsed)
    /// so ZERO layered-surface reallocation or abrupt disappearance ever happens!
    /// </summary>
    public void SetHalfHidden(bool hidden, bool animate = true)
    {
        _autoCollapseTimer.Stop();
        if (hidden) CloseOpenPopups();

        var edge = _currentScreenProfile?.DockEdge ?? DockEdge.Right;
        double shellW = BarShell.Width > 0 && !double.IsNaN(BarShell.Width) ? BarShell.Width : (_renderedBtnSize + ShellPadding * 2.0 + 4.0);
        double offscreenX = edge == DockEdge.Right ? (shellW + 6.0) : -(shellW + 6.0);
        double pillOffscreenX = edge == DockEdge.Right ? 14.0 : -14.0;
        int token = ++_hideAnimToken;

        BarSlideTransform.BeginAnimation(TranslateTransform.XProperty, null);
        ExpandedRoot.BeginAnimation(OpacityProperty, null);
        PillSlideTransform.BeginAnimation(TranslateTransform.XProperty, null);
        HalfHidePill.BeginAnimation(OpacityProperty, null);

        if (hidden)
        {
            _isHalfHidden = true;
            _outsideTapHook.Stop();

            if (!animate || !IsVisible)
            {
                ExpandedRoot.Visibility = Visibility.Hidden;
                BarSlideTransform.X = offscreenX;
                ExpandedRoot.Opacity = 1.0;
                HalfHidePill.Visibility = Visibility.Visible;
                PillSlideTransform.X = 0;
                HalfHidePill.Opacity = 1.0;
                UpdateShellDockGeometry();
                return;
            }

            _isAnimatingHide = true;
            ExpandedRoot.Visibility = Visibility.Visible;
            ExpandedRoot.Opacity = 1.0;
            HalfHidePill.Visibility = Visibility.Hidden;

            var profWatch = System.Diagnostics.Stopwatch.StartNew();
            int frames = 0;
            void OnTick(object? s, EventArgs e) => frames++;
            CompositionTarget.Rendering += OnTick;

            // Pure physical slide straight into the screen bezel (NO premature fade-to-invisible!)
            var slideOut = new DoubleAnimation(BarSlideTransform.X, offscreenX, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            slideOut.Completed += (_, _) =>
            {
                CompositionTarget.Rendering -= OnTick;
                if (token != _hideAnimToken) return;
                _isAnimatingHide = false;
                double ms = profWatch.Elapsed.TotalMilliseconds;
                DebugLogger.Info("ANIM", $"BarSlideOut: frames={frames} avgFps={(ms > 0 ? frames / (ms / 1000.0) : 0):0.0} total={ms:0.0}ms");

                if (!_isHalfHidden) return;

                BarSlideTransform.BeginAnimation(TranslateTransform.XProperty, null);
                BarSlideTransform.X = offscreenX;
                ExpandedRoot.Visibility = Visibility.Hidden;

                // Gently slide the slim edge tab out of the bezel
                HalfHidePill.Visibility = Visibility.Visible;
                PillSlideTransform.X = pillOffscreenX;
                HalfHidePill.Opacity = 1.0;
                var pillIn = new DoubleAnimation(pillOffscreenX, 0.0, TimeSpan.FromMilliseconds(120))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                PillSlideTransform.BeginAnimation(TranslateTransform.XProperty, pillIn);
            };
            BarSlideTransform.BeginAnimation(TranslateTransform.XProperty, slideOut);
        }
        else
        {
            _isHalfHidden = false;
            HalfHidePill.Visibility = Visibility.Hidden;
            PillSlideTransform.X = pillOffscreenX;
            UpdateAutoHidePinVisual();
            UpdateShellDockGeometry();

            if (!animate || !IsVisible)
            {
                _isAnimatingHide = false;
                ExpandedRoot.Visibility = Visibility.Visible;
                BarSlideTransform.X = 0.0;
                ExpandedRoot.Opacity = 1.0;
                RefreshOutsideTapWatcher();
                return;
            }

            _isAnimatingHide = true;
            ExpandedRoot.Visibility = Visibility.Visible;
            ExpandedRoot.Opacity = 1.0;
            BarSlideTransform.X = offscreenX;

            var profWatch = System.Diagnostics.Stopwatch.StartNew();
            int frames = 0;
            void OnTick(object? s, EventArgs e) => frames++;
            CompositionTarget.Rendering += OnTick;

            // Smoothly glide the entire intact bar straight out of the screen bezel (zero window resize!)
            var slideIn = new DoubleAnimation(offscreenX, 0.0, TimeSpan.FromMilliseconds(230))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            slideIn.Completed += (_, _) =>
            {
                CompositionTarget.Rendering -= OnTick;
                if (token != _hideAnimToken) return;
                _isAnimatingHide = false;
                double ms = profWatch.Elapsed.TotalMilliseconds;
                DebugLogger.Info("ANIM", $"BarSlideIn: frames={frames} avgFps={(ms > 0 ? frames / (ms / 1000.0) : 0):0.0} total={ms:0.0}ms");

                BarSlideTransform.BeginAnimation(TranslateTransform.XProperty, null);
                BarSlideTransform.X = 0.0;
                ExpandedRoot.Opacity = 1.0;
                RefreshOutsideTapWatcher();
            };
            BarSlideTransform.BeginAnimation(TranslateTransform.XProperty, slideIn);
        }
    }

    private bool ShouldAutoCollapseNow()
    {
        return (_currentScreenProfile?.AutoCollapseAfterUse ?? false)
            && !_isAutoHidePinned
            && !_isHalfHidden
            && !_isDraggingBar
            && !_arcWindow.IsOpen
            && !_directionPadWindow.IsOpen;
    }

    private void OnOuterBarActionTriggered(ActionItem action)
    {
        // If user opens a drawer/direction-pad and then taps another outer-bar key (e.g. Doubao Voice / Enter / Backspace),
        // smoothly tuck the unlocked drawer/pad back in!
        if (_arcWindow.IsOpen && !_arcWindow.IsLocked)
        {
            _arcWindow.CloseArc();
        }
        if (_directionPadWindow.IsOpen)
        {
            _directionPadWindow.ClosePad();
        }

        // Mode B: forgiving 1.45s idle buffer after tapping any bar key so multi-taps (Backspace x3, Ctrl+A -> Ctrl+C) feel effortless!
        if (ShouldAutoCollapseNow())
        {
            _autoCollapseTimer.Stop();
            _autoCollapseTimer.Start();
        }
    }

    public void RefreshDisplayAndLayout()
    {
        _inputEngine.SetPreferredInterceptionSlot(_configService.Config.PreferredInterceptionSlot);
        var monitors = _displayManager.GetMonitors();
        if (monitors.Count == 0) return;

        bool addedNew = false;
        foreach (var mon in monitors)
        {
            if (!_configService.Config.Screens.Any(s => string.Equals(s.Fingerprint, mon.Fingerprint, StringComparison.OrdinalIgnoreCase)))
            {
                _configService.Config.Screens.Add(new ScreenProfile
                {
                    Fingerprint = mon.Fingerprint,
                    Alias = mon.FriendlyName,
                    AutoHideOnScreen = false,
                    AutoCollapseAfterUse = false,
                    DockEdge = DockEdge.Right,
                    VerticalRatio = 0.62,
                    Sizing = new SizingProfile()
                });
                addedNew = true;
            }
        }
        if (addedNew) _configService.Save();

        MonitorDescriptor? chosen = null;
        if (!string.IsNullOrWhiteSpace(_configService.Config.ActiveMonitorFingerprint))
        {
            chosen = monitors.FirstOrDefault(m =>
                string.Equals(m.Fingerprint, _configService.Config.ActiveMonitorFingerprint, StringComparison.OrdinalIgnoreCase));
        }

        if (chosen == null)
        {
            chosen = monitors.FirstOrDefault(m =>
            {
                var sp = _configService.Config.Screens.FirstOrDefault(s => s.Fingerprint == m.Fingerprint);
                return sp == null || !sp.AutoHideOnScreen;
            }) ?? monitors.First();
        }

        _currentMonitor = chosen;
        EnsureCurrentScreenProfile();

        if (_currentScreenProfile != null && _currentScreenProfile.AutoHideOnScreen)
        {
            CloseOpenPopups();
            Hide();
            return;
        }

        var sizing = GetActiveSizing();
        _themeService.Update(_configService.Config.ThemeMode, sizing.SurfaceOpacity);

        // Start collapsed as slim tab if AutoCollapseAfterUse is enabled on first boot
        if (!_hasInitializedAutoCollapseState && _currentScreenProfile != null)
        {
            _hasInitializedAutoCollapseState = true;
            if (_currentScreenProfile.AutoCollapseAfterUse)
            {
                _isHalfHidden = true;
                ExpandedRoot.Visibility = Visibility.Hidden;
                HalfHidePill.Visibility = Visibility.Visible;
            }
        }

        UpdateAutoHidePinVisual();
        if (!IsVisible) Show();
        RebuildButtons();
        PositionOnCurrentMonitor();
        RefreshOutsideTapWatcher();

        // Pre-warm ArcFolderWindow layered surface silently offscreen ONCE so even the very first tap has 0ms Show()!
        if (!_hasPrewarmedArc && _currentMonitor != null)
        {
            _hasPrewarmedArc = true;
            double warmDpi = _currentMonitor.DpiScale;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => _arcWindow.PrewarmOffscreen(warmDpi));
        }

        if (_currentMonitor != null)
        {
            DebugLogger.Info("DISP", $"Layout mon={_currentMonitor.Fingerprint} phys={_currentMonitor.PhysicalBounds.Width:0}x{_currentMonitor.PhysicalBounds.Height:0} dpi={_currentMonitor.DpiScale:0.##} barWin={ActualWidth:0}x{ActualHeight:0} shellW={BarShell.Width:0.0} btn={_renderedBtnSize:0}");
        }
    }

    private void EnsureCurrentScreenProfile()
    {
        if (_currentMonitor == null) return;
        _currentScreenProfile = _configService.Config.Screens.FirstOrDefault(s =>
            string.Equals(s.Fingerprint, _currentMonitor.Fingerprint, StringComparison.OrdinalIgnoreCase));

        if (_currentScreenProfile == null)
        {
            _currentScreenProfile = new ScreenProfile
            {
                Fingerprint = _currentMonitor.Fingerprint,
                Alias = _currentMonitor.FriendlyName
            };
            _configService.Config.Screens.Add(_currentScreenProfile);
        }
    }

    private SizingProfile GetActiveSizing()
    {
        if (_currentScreenProfile == null || _currentMonitor == null)
            return new SizingProfile();
        return _currentScreenProfile.GetEffectiveSizing(_currentMonitor.IsPortrait);
    }

    private void UpdateAutoHidePinVisual()
    {
        bool showPin = (_currentScreenProfile?.AutoCollapseAfterUse ?? false) && !_isHalfHidden;
        AutoHidePinOrb.Visibility = showPin ? Visibility.Visible : Visibility.Collapsed;
        if (!showPin) return;

        var palette = _themeService.Current;
        AutoHidePinOrb.Background = _isAutoHidePinned ? palette.AccentSoftBrush : palette.ButtonBackground;
        AutoHidePinOrb.BorderBrush = _isAutoHidePinned ? palette.AccentBrush : palette.ButtonBorder;
        AutoHidePinOrb.Effect = new DropShadowEffect
        {
            Color = palette.ShadowColor,
            BlurRadius = 10,
            ShadowDepth = 1.5,
            Opacity = 0.38
        };
        var fg = _isAutoHidePinned ? System.Windows.Media.Brushes.White : palette.ForegroundPrimary;
        AutoHidePinIconHost.Content = VectorIconFactory.TryCreateIcon(null, _isAutoHidePinned ? "🔒" : "🔓", 12, fg);
        AutoHidePinOrb.ToolTip = _isAutoHidePinned
            ? Loc.T("已临时锁定（点击恢复自动收起）", "Pinned open (tap to resume auto-collapse)")
            : Loc.T("锁定侧边栏（临时关闭自动收起）", "Pin open temporarily");
    }

    /// <summary>
    /// Configures either the flush concentric edge-docked glass wing (detached=false)
    /// OR a clean symmetrical all-around rounded floating glass capsule while dragging away from the bezel (detached=true).
    /// Explicitly locks exact concentric Width so 100%/125% DPI screens never stretch the glass shell!
    /// </summary>
    private void UpdateShellDockGeometry(bool detachedCapsule = false)
    {
        var edge = _currentScreenProfile?.DockEdge ?? DockEdge.Right;
        double concentricR = _renderedBtnSize / 2.0 + ShellPadding + 1.1;
        double exactShellWidth = Math.Ceiling(_renderedBtnSize + ShellPadding * 2.0 + 2.2);

        if (detachedCapsule)
        {
            BarShell.Width = exactShellWidth;
            BarShell.CornerRadius = new CornerRadius(concentricR);
            BarShell.BorderThickness = new Thickness(1.1);
            BarShell.Padding = new Thickness(ShellPadding);
            return;
        }

        if (edge == DockEdge.Right)
        {
            ExpandedRoot.Margin = new Thickness(InwardShadowMargin, 12, 0, 12);
            ExpandedRoot.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            BarShell.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            BarShell.Width = exactShellWidth;
            BarShell.CornerRadius = new CornerRadius(concentricR, 0, 0, concentricR);
            BarShell.BorderThickness = new Thickness(1.1, 1.1, 0, 1.1);
            BarShell.Padding = new Thickness(ShellPadding, ShellPadding, ShellPadding + 1.1, ShellPadding);

            HalfHidePill.CornerRadius = new CornerRadius(5.5, 0, 0, 5.5);
            HalfHidePill.BorderThickness = new Thickness(1, 1, 0, 1);
            HalfHidePill.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
        }
        else
        {
            ExpandedRoot.Margin = new Thickness(0, 12, InwardShadowMargin, 12);
            ExpandedRoot.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            BarShell.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            BarShell.Width = exactShellWidth;
            BarShell.CornerRadius = new CornerRadius(0, concentricR, concentricR, 0);
            BarShell.BorderThickness = new Thickness(0, 1.1, 1.1, 1.1);
            BarShell.Padding = new Thickness(ShellPadding + 1.1, ShellPadding, ShellPadding, ShellPadding);

            HalfHidePill.CornerRadius = new CornerRadius(0, 5.5, 5.5, 0);
            HalfHidePill.BorderThickness = new Thickness(0, 1, 1, 1);
            HalfHidePill.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        }
    }

    private void ApplyPalette(GlassPalette palette)
    {
        BarShell.Background = palette.DockShellBackground;
        BarShell.BorderBrush = palette.BarBorder;
        if ((RenderCapability.Tier >> 16) > 0)
        {
            BarShell.Effect = new DropShadowEffect
            {
                Color = palette.ShadowColor,
                BlurRadius = 16,
                ShadowDepth = 2,
                Opacity = palette.IsDark ? 0.42 : 0.25
            };
        }
        else
        {
            BarShell.Effect = null;
        }

        HalfHidePill.Background = palette.BarBackground;
        HalfHidePill.BorderBrush = palette.BarBorder;
        HalfHideInnerBar.Background = palette.AccentBrush;

        UpdateAutoHidePinVisual();

        foreach (var btn in _barButtons)
        {
            btn.ApplyPalette(palette);
        }
        _arcWindow.ApplyPalette(palette);
        _directionPadWindow.ApplyPalette(palette);
    }

    private void RebuildButtons()
    {
        ButtonsPanel.Children.Clear();
        _barButtons.Clear();
        _activeFolderButton = null;

        if (_currentScene == null)
        {
            _currentScene = _configService.Config.Scenes.FirstOrDefault(s => s.Kind == SceneKind.GlobalDefault)
                         ?? _configService.Config.Scenes.FirstOrDefault();
        }
        if (_currentScene == null) return;

        var resolved = _sceneResolver.FlattenEntries(_configService.Config, _currentScene);
        var sizing = GetActiveSizing();
        var edge = _currentScreenProfile?.DockEdge ?? DockEdge.Right;

        double btnSize = sizing.ButtonSize;
        double spacing = 7;
        if (_currentMonitor != null && resolved.Count > 0)
        {
            double maxBarHeight = _currentMonitor.DipWorkArea.Height * 0.84 - 44;
            double needed = resolved.Count * btnSize + Math.Max(0, resolved.Count - 1) * spacing + ShellPadding * 2;
            if (needed > maxBarHeight && maxBarHeight > 120)
            {
                double scale = maxBarHeight / needed;
                btnSize = Math.Max(34, Math.Floor(btnSize * scale));
                spacing = Math.Max(4, Math.Floor(spacing * scale));
            }
        }

        _renderedBtnSize = btnSize;
        UpdateShellDockGeometry();

        for (int i = 0; i < resolved.Count; i++)
        {
            var item = resolved[i];
            ThumbActionButton btn;
            if (item.Entry.Kind == SceneEntryKind.Folder)
            {
                btn = new ThumbActionButton(
                    _inputEngine,
                    _themeService.Current,
                    btnSize,
                    folderEntry: item.Entry,
                    dockEdge: edge,
                    getDpiScale: () => _currentMonitor?.DpiScale ?? 1.0);
                btn.FolderClicked += OnFolderButtonClicked;
            }
            else
            {
                btn = new ThumbActionButton(
                    _inputEngine,
                    _themeService.Current,
                    btnSize,
                    action: item.Entry.Action,
                    dockEdge: edge,
                    getDpiScale: () => _currentMonitor?.DpiScale ?? 1.0);
                btn.DirectionPadRequested += OnDirectionButtonClicked;
                btn.ActionTriggered += OnOuterBarActionTriggered;
            }

            btn.BarDragRequested += StartBarDragFromButton;
            btn.Margin = new Thickness(0, i == 0 ? 0 : spacing, 0, 0);
            _barButtons.Add(btn);
            ButtonsPanel.Children.Add(btn);
        }

        UpdateLayout();
    }

    private IntPtr DisplayWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WM_GETMINMAXINFO && lParam != IntPtr.Zero)
        {
            // Override Windows' ~136px default SM_CXMINTRACK so 100%/125% DPI screens never inflate window width!
            var mmi = System.Runtime.InteropServices.Marshal.PtrToStructure<Win32.MINMAXINFO>(lParam);
            mmi.ptMinTrackSize.X = 1;
            mmi.ptMinTrackSize.Y = 1;
            System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, lParam, true);
            handled = true;
            return IntPtr.Zero;
        }
        if (msg == Win32.WM_DISPLAYCHANGE)
        {
            Dispatcher.BeginInvoke(RefreshDisplayAndLayout);
        }
        return IntPtr.Zero;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            RefreshDisplayAndLayout();
            InvalidateVisual();
        });
    }

    private void PositionOnCurrentMonitor()
    {
        if (_currentMonitor == null || _currentScreenProfile == null) return;

        double ratio = _currentScreenProfile.GetEffectiveVerticalRatio(_currentMonitor.IsPortrait);
        double dpi = _currentMonitor.DpiScale;

        double actualW = ActualWidth > 0 ? ActualWidth : (_renderedBtnSize + ShellPadding * 2 + InwardShadowMargin + 2);
        double actualH = ActualHeight > 0 ? ActualHeight : 280;

        var physWork = _currentMonitor.PhysicalWorkArea;
        int physW = (int)Math.Round(actualW * dpi);
        int physH = (int)Math.Round(actualH * dpi);

        int physLeft = _currentScreenProfile.DockEdge == DockEdge.Right
            ? (int)Math.Round(physWork.Right) - physW
            : (int)Math.Round(physWork.Left);

        int physCenterY = (int)Math.Round(physWork.Top + physWork.Height * ratio);
        int physTop = Math.Clamp(
            physCenterY - physH / 2,
            (int)Math.Round(physWork.Top) + 2,
            Math.Max((int)Math.Round(physWork.Top) + 2, (int)Math.Round(physWork.Bottom) - physH - 2));

        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            if (WindowState == WindowState.Minimized || Win32.IsIconic(hwnd))
            {
                WindowState = WindowState.Normal;
                Win32.ShowWindow(hwnd, Win32.SW_SHOWNOACTIVATE);
            }
            Win32.SetWindowPos(
                hwnd,
                Win32.HWND_TOPMOST,
                physLeft,
                physTop,
                0,
                0,
                Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }
        else
        {
            Left = physLeft / dpi;
            Top = physTop / dpi;
        }
    }

    // === Arc Folder & Direction Pad Popups + Outside-Tap Watcher ===

    private void OnFolderButtonClicked(SceneEntry folderEntry, ThumbActionButton button)
    {
        DebugLogger.Info("UI", $"FolderClicked '{folderEntry.FolderName}' id={folderEntry.Id} arcOpen={_arcWindow.IsOpen}");
        if (_currentMonitor == null || _currentScreenProfile == null) return;
        _autoCollapseTimer.Stop();

        if (_arcWindow.IsOpen && _arcWindow.OpenFolderId == folderEntry.Id)
        {
            CloseOpenPopups();
            return;
        }

        CloseOpenPopups(immediate: true);

        // Keep underlying button calm (no blue flash!) while rotational drawer smoothly blooms out with ✕ on top!
        _activeFolderButton = button;

        double dpi = _currentMonitor.DpiScale;
        var btnCenterPx = button.PointToScreen(new WpfPoint(button.ActualWidth / 2.0, button.ActualHeight / 2.0));
        var headCenterDip = new WpfPoint(btnCenterPx.X / dpi, btnCenterPx.Y / dpi);

        _arcWindow.ShowForFolder(
            folderEntry,
            headCenterDip,
            _currentMonitor,
            _currentScreenProfile.DockEdge,
            GetActiveSizing(),
            _themeService.Current);

        RefreshOutsideTapWatcher();
    }

    private void OnDirectionButtonClicked(ActionItem action, ThumbActionButton button)
    {
        if (_currentMonitor == null || _currentScreenProfile == null) return;
        _autoCollapseTimer.Stop();

        if (_directionPadWindow.IsVisible && _directionPadWindow.OpenActionId == action.Id)
        {
            CloseOpenPopups();
            return;
        }

        CloseOpenPopups(immediate: true);
        _activeDirectionButton = button;

        double dpi = _currentMonitor.DpiScale;
        var btnCenterPx = button.PointToScreen(new WpfPoint(button.ActualWidth / 2.0, button.ActualHeight / 2.0));
        var headCenterDip = new WpfPoint(btnCenterPx.X / dpi, btnCenterPx.Y / dpi);

        _directionPadWindow.ShowForAction(
            action,
            headCenterDip,
            _currentMonitor,
            _currentScreenProfile.DockEdge,
            GetActiveSizing(),
            _themeService.Current);

        RefreshOutsideTapWatcher();
    }

    private void OnDirectionPadRequestedFromArc(ActionItem action, WpfPoint headCenterDip)
    {
        if (_currentMonitor == null || _currentScreenProfile == null) return;
        _autoCollapseTimer.Stop();
        CloseOpenPopups(immediate: true);

        _directionPadWindow.ShowForAction(
            action,
            headCenterDip,
            _currentMonitor,
            _currentScreenProfile.DockEdge,
            GetActiveSizing(),
            _themeService.Current);

        RefreshOutsideTapWatcher();
    }

    private void RefreshOutsideTapWatcher()
    {
        bool needForPopup = _arcWindow.IsOpen || _directionPadWindow.IsOpen;
        bool needForAutoCollapse = (_currentScreenProfile?.AutoCollapseAfterUse ?? false) && !_isAutoHidePinned && !_isHalfHidden;

        if (!needForPopup && !needForAutoCollapse)
        {
            _outsideTapHook.Stop();
            return;
        }

        if (_currentMonitor == null) return;
        double dpi = _currentMonitor.DpiScale;
        var barHwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;

        _outsideTapHook.Start(
            isInsideOwnUi: (px, py) =>
            {
                if (_arcWindow.IsOpen && _arcWindow.IsLocked) return true;

                if (barHwnd != IntPtr.Zero && Win32.GetWindowRect(barHwnd, out var barRect))
                {
                    if (px >= barRect.Left && px <= barRect.Right &&
                        py >= barRect.Top && py <= barRect.Bottom)
                        return true;
                }

                if (_arcWindow.IsOpen && _arcWindow.HitTestScreenPoint(px, py, dpi))
                    return true;
                if (_directionPadWindow.IsOpen && _directionPadWindow.HitTestScreenPoint(px, py, dpi))
                    return true;

                return false;
            },
            onOutsideDown: () => Dispatcher.BeginInvoke(() =>
            {
                bool hadPopup = _arcWindow.IsOpen || _directionPadWindow.IsOpen;
                if (hadPopup) CloseOpenPopups();

                if ((_currentScreenProfile?.AutoCollapseAfterUse ?? false) && !_isAutoHidePinned && !_isHalfHidden)
                {
                    SetHalfHidden(true, animate: true);
                }
            }));
    }

    private void CloseOpenPopups(bool immediate = false)
    {
        if (_activeFolderButton != null)
        {
            _activeFolderButton.SetFolderOpenState(false);
            _activeFolderButton = null;
        }
        if (_activeDirectionButton != null)
        {
            _activeDirectionButton.SetFolderOpenState(false);
            _activeDirectionButton = null;
        }
        if (_arcWindow.IsArcShown)
        {
            if (immediate) _arcWindow.CloseArcImmediate();
            else _arcWindow.CloseArc();
        }
        if (_directionPadWindow.IsVisible)
        {
            if (immediate) _directionPadWindow.ClosePadImmediate();
            else _directionPadWindow.ClosePad();
        }

        RefreshOutsideTapWatcher();
    }

    private void OnArcClosed()
    {
        if (_activeFolderButton != null)
        {
            _activeFolderButton.SetFolderOpenState(false);
            _activeFolderButton = null;
        }
        RefreshOutsideTapWatcher();
        if (ShouldAutoCollapseNow())
        {
            _autoCollapseTimer.Stop();
            _autoCollapseTimer.Start();
        }
    }

    private void OnDirectionPadClosed()
    {
        if (_activeDirectionButton != null)
        {
            _activeDirectionButton.SetFolderOpenState(false);
            _activeDirectionButton = null;
        }
        RefreshOutsideTapWatcher();
        if (ShouldAutoCollapseNow())
        {
            _autoCollapseTimer.Stop();
            _autoCollapseTimer.Start();
        }
    }

    // === Direct Bar Dragging + Liquid Edge-Peel -> Snap into Complete Capsule ===

    private WpfPoint GetCursorDip()
    {
        Win32.GetCursorPos(out var pt);
        double dpi = _currentMonitor?.DpiScale ?? 1.0;
        return new WpfPoint(pt.X / dpi, pt.Y / dpi);
    }

    private void BeginDragGeometrySnapshot(WpfPoint startScreenDip)
    {
        _autoCollapseTimer.Stop();
        CloseOpenPopups(immediate: true);
        _dragStartScreenDip = startScreenDip;
        _dragStartLeft = Left;
        _dragStartTop = Top;
        _hasDetachedFromEdge = false;
        _dragOriginEdge = _currentScreenProfile?.DockEdge ?? DockEdge.Right;

        if (_currentMonitor != null)
        {
            var work = _currentMonitor.DipWorkArea;
            _dragOriginBezelDipX = _dragOriginEdge == DockEdge.Right ? work.Right : work.Left;
        }
    }

    private void StartBarDragFromButton(WpfPoint initialPressScreenDip)
    {
        BeginDragGeometrySnapshot(initialPressScreenDip);
        _isDraggingBar = true;
        _isShellPendingDrag = false;
        BarShell.CaptureMouse();

        UpdateBarDragPosition(GetCursorDip());
    }

    private void OnShellEmptyDown(object sender, MouseButtonEventArgs e)
    {
        BeginDragGeometrySnapshot(GetCursorDip());
        _isShellPendingDrag = true;
        BarShell.CaptureMouse();
    }

    private void OnShellDragMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;

        var cur = GetCursorDip();
        if (_isShellPendingDrag && !_isDraggingBar)
        {
            if ((cur - _dragStartScreenDip).Length >= 6.0)
                _isDraggingBar = true;
        }

        if (_isDraggingBar)
        {
            UpdateBarDragPosition(cur);
        }
    }

    private void UpdateBarDragPosition(WpfPoint cur)
    {
        Left = _dragStartLeft + (cur.X - _dragStartScreenDip.X);
        Top = _dragStartTop + (cur.Y - _dragStartScreenDip.Y);

        double dpi = _currentMonitor?.DpiScale ?? 1.0;
        var shellTopLeftPx = BarShell.PointToScreen(new WpfPoint(0, 0));
        double shellLeftDip = shellTopLeftPx.X / dpi;
        double shellRightDip = shellLeftDip + BarShell.ActualWidth;

        double barBezelSideX = _dragOriginEdge == DockEdge.Right ? shellRightDip : shellLeftDip;
        double pullInward = _dragOriginEdge == DockEdge.Right
            ? (_dragOriginBezelDipX - barBezelSideX)
            : (barBezelSideX - _dragOriginBezelDipX);

        if (!_hasDetachedFromEdge && pullInward >= DetachThresholdDip)
        {
            // Cleanly morph straight into a complete symmetrical rounded glass capsule!
            _hasDetachedFromEdge = true;
            UpdateShellDockGeometry(detachedCapsule: true);
        }
        else if (_hasDetachedFromEdge && pullInward <= 1.5)
        {
            // Sliding back flush against the bezel restores the docked wing seamlessly
            _hasDetachedFromEdge = false;
            UpdateShellDockGeometry(detachedCapsule: false);
        }
    }

    private void OnShellDragUp(object sender, MouseButtonEventArgs e) => EndBarDrag(commit: true);

    private void EndBarDrag(bool commit)
    {
        bool wasDragging = _isDraggingBar;
        _isDraggingBar = false;
        _isShellPendingDrag = false;
        _hasDetachedFromEdge = false;

        if (BarShell.IsMouseCaptured) BarShell.ReleaseMouseCapture();
        if (!wasDragging) return;

        if (!commit)
        {
            UpdateShellDockGeometry(detachedCapsule: false);
            PositionOnCurrentMonitor();
            return;
        }

        var cur = GetCursorDip();
        double dx = cur.X - _dragStartScreenDip.X;

        // Flick outward toward docked screen bezel -> Silky slide-out Half-Hide!
        if (_currentScreenProfile != null)
        {
            bool flickedOutward =
                (_currentScreenProfile.DockEdge == DockEdge.Right && dx > 24) ||
                (_currentScreenProfile.DockEdge == DockEdge.Left && dx < -24);

            if (flickedOutward)
            {
                UpdateShellDockGeometry(detachedCapsule: false);
                SetHalfHidden(true, animate: true);
                return;
            }
        }

        Win32.GetCursorPos(out var physPt);
        var dropMonitor = _displayManager.FindMonitorAtPhysicalPoint(physPt.X, physPt.Y);
        if (dropMonitor != null)
        {
            _currentMonitor = dropMonitor;
            _configService.Config.ActiveMonitorFingerprint = dropMonitor.Fingerprint;
            EnsureCurrentScreenProfile();
        }

        if (_currentMonitor != null && _currentScreenProfile != null)
        {
            var work = _currentMonitor.DipWorkArea;
            double dpi = _currentMonitor.DpiScale;
            var centerPx = PointToScreen(new WpfPoint(ActualWidth / 2.0, ActualHeight / 2.0));
            double barCenterX = centerPx.X / dpi;
            double barCenterY = centerPx.Y / dpi;

            var newEdge = (barCenterX < work.Left + work.Width / 2.0) ? DockEdge.Left : DockEdge.Right;
            _currentScreenProfile.DockEdge = newEdge;

            UpdateShellDockGeometry(detachedCapsule: false);
            foreach (var btn in _barButtons)
                btn.UpdateDockEdge(newEdge);

            double newRatio = Math.Clamp((barCenterY - work.Top) / Math.Max(1, work.Height), 0.10, 0.90);
            if (_currentMonitor.IsPortrait && _currentScreenProfile.PortraitVerticalRatioOverride.HasValue)
                _currentScreenProfile.PortraitVerticalRatioOverride = newRatio;
            else
                _currentScreenProfile.VerticalRatio = newRatio;

            _configService.Save();
            PositionOnCurrentMonitor();
        }
    }

    // === Half-Hide Edge Tab Tap / Swipe-In ===

    private WpfPoint _halfHidePressStart;
    private bool _halfHidePressed;

    private void OnHalfHidePointerDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _halfHidePressed = true;
        _halfHidePressStart = GetCursorDip();
        HalfHidePill.CaptureMouse();
    }

    private void OnHalfHidePointerMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_halfHidePressed || _currentScreenProfile == null) return;
        var cur = GetCursorDip();
        double dx = cur.X - _halfHidePressStart.X;
        bool swipedIn =
            (_currentScreenProfile.DockEdge == DockEdge.Right && dx < -12) ||
            (_currentScreenProfile.DockEdge == DockEdge.Left && dx > 12);
        if (swipedIn)
        {
            _halfHidePressed = false;
            if (HalfHidePill.IsMouseCaptured) HalfHidePill.ReleaseMouseCapture();
            SetHalfHidden(false, animate: true);
        }
    }

    private void OnHalfHidePointerUp(object sender, MouseButtonEventArgs e)
    {
        if (!_halfHidePressed) return;
        _halfHidePressed = false;
        if (HalfHidePill.IsMouseCaptured) HalfHidePill.ReleaseMouseCapture();
        SetHalfHidden(false, animate: true);
    }

    private void OnBarRightClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var items = new List<GlassMenuItemSpec>
        {
            new(Loc.T("打开 ThumbBar 设置", "Open ThumbBar Settings"), "settings", () => OpenSettingsRequested?.Invoke()),
            new(Loc.T("拇指舒适区一笔画校准", "1-Stroke Thumb Calibration"), "calibrate", () => OpenCalibrationRequested?.Invoke()),
            new(IsAutoCollapseEnabled
                    ? Loc.T("关闭自动收起（改为常驻侧边）", "Disable Auto-Collapse (Stay Docked)")
                    : Loc.T("开启自动收起模式（贴边小条）", "Enable Auto-Collapse Mode"),
                IsAutoCollapseEnabled ? "unlock" : "lock", ToggleAutoCollapseMode),
            new(_isHalfHidden
                    ? Loc.T("展开悬浮条", "Expand Floating Bar")
                    : Loc.T("贴边半隐藏", "Snap-Hide to Edge"),
                "dockhide", ToggleHalfHide),
            new(Loc.T("释放所有锁定修饰键", "Release Locked Modifiers"), "unlock", () => _inputEngine.ReleaseAllLockedModifiers()),
            new("", null, null, IsSeparator: true),
            new(Loc.T("退出 ThumbBar", "Exit ThumbBar"), "exit", () => ExitRequested?.Invoke(), IsDanger: true)
        };
        GlassMenuWindow.ShowAtCursor(_themeService.Current, _displayManager, items);
    }

    protected override void OnClosed(EventArgs e)
    {
        _autoCollapseTimer.Stop();
        _outsideTapHook.Dispose();
        _arcWindow.Close();
        _directionPadWindow.Close();
        base.OnClosed(e);
    }
}
