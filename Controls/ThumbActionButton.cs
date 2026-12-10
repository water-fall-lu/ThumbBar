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
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;
using ThumbBar.Views;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ThumbBar.Controls;

/// <summary>
/// Refined floating circular glass orb button supporting:
/// - Crisp geometric vector icons (with text/emoji fallback)
/// - Shortcut / MouseClick (tap)
/// - AutoRepeatKey (tap + continuous hold repeat)
/// - ModifierHoldLock (tap + hold with animated circular progress ring -> sticky locked highlight)
/// - DirectionTrackball (liquid water-drop elastic stretch overlay + asymmetric edge-side sensitivity!)
/// - Arc Folder trigger (with subtle inner-edge micro chevron & open-state indicator)
/// </summary>
public sealed class ThumbActionButton : Border
{
    private readonly InputEngine _inputEngine;
    private readonly ActionItem? _action;
    private readonly SceneEntry? _folderEntry;
    private readonly bool _isFolder;
    private readonly bool _isInsideArc;
    private DockEdge _dockEdge;
    private readonly Func<double> _getDpiScale;

    private GlassPalette _palette;
    private readonly Grid _rootGrid;
    private readonly ContentPresenter _iconHost;
    private readonly TextBlock _labelText;
    private readonly Path _progressRingPath;
    private readonly Ellipse _lockDot;
    private readonly Border _specularGloss;
    private readonly Path? _folderChevron;
    private readonly ScaleTransform _scaleTransform;

    private bool _isPressed;
    private bool _isDraggingOut;
    private WpfPoint _pressOrigin;
    private WpfPoint _pressScreenDip;

    // Auto-repeat state
    private DispatcherTimer? _repeatDelayTimer;
    private DispatcherTimer? _repeatTickTimer;
    private bool _repeatAlreadyFired;

    // Modifier hold-lock state
    private readonly Stopwatch _holdStopwatch = new();
    private bool _isHoldingModifier;
    private bool _modifierLockedThisPress;

    public bool IsFolderOpen { get; private set; }
    public event Action<ActionItem>? ActionTriggered;
    public event Action<SceneEntry, ThumbActionButton>? FolderClicked;
    public event Action<ActionItem, ThumbActionButton>? DirectionPadRequested;
    /// <summary>Raised on outer-bar buttons when user drags >= 9 DIP before long-press activates.</summary>
    public event Action<WpfPoint>? BarDragRequested;

    public ThumbActionButton(
        InputEngine inputEngine,
        GlassPalette palette,
        double diameter,
        ActionItem? action = null,
        SceneEntry? folderEntry = null,
        bool isInsideArc = false,
        DockEdge dockEdge = DockEdge.Right,
        Func<double>? getDpiScale = null)
    {
        _inputEngine = inputEngine;
        _palette = palette;
        _action = action;
        _folderEntry = folderEntry;
        _isFolder = folderEntry != null;
        _isInsideArc = isInsideArc;
        _dockEdge = dockEdge;
        _getDpiScale = getDpiScale ?? (() => 1.0);

        Win32.DisableTouchPressAndHold(this);

        Width = diameter;
        Height = diameter;
        // Pure floating circular glass orb!
        CornerRadius = new CornerRadius(diameter / 2.0);
        BorderThickness = new Thickness(1.1);
        Cursor = System.Windows.Input.Cursors.Hand;
        RenderTransformOrigin = new WpfPoint(0.5, 0.5);
        _scaleTransform = new ScaleTransform(1.0, 1.0);
        RenderTransform = _scaleTransform;

        _rootGrid = new Grid { ClipToBounds = false };
        Child = _rootGrid;

        // Subtle top-half curved specular gloss for real frosted glass orb depth
        _specularGloss = new Border
        {
            CornerRadius = new CornerRadius(diameter / 2.0, diameter / 2.0, diameter * 0.25, diameter * 0.25),
            Height = diameter * 0.44,
            Margin = new Thickness(3, 2, 3, 0),
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Opacity = 0.55
        };
        _rootGrid.Children.Add(_specularGloss);

        // Content stack (crisp vector icon + compact label)
        var stack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            IsHitTestVisible = false
        };

        _iconHost = new ContentPresenter
        {
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        stack.Children.Add(_iconHost);

        string iconStr = _isFolder ? (_folderEntry?.FolderIcon ?? "❖") : (_action?.Icon ?? "⌨");
        string labelStr = _isFolder ? (_folderEntry?.FolderName ?? "分组") : (_action?.Label ?? "");

        _labelText = new TextBlock
        {
            Text = labelStr,
            FontSize = Math.Max(8.2, diameter * 0.175),
            FontWeight = FontWeights.Medium,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = diameter - 8,
            Margin = new Thickness(0, 1.5, 0, 0),
            Visibility = (string.IsNullOrWhiteSpace(labelStr) || string.Equals(labelStr, iconStr, StringComparison.OrdinalIgnoreCase))
                ? Visibility.Collapsed
                : Visibility.Visible
        };
        stack.Children.Add(_labelText);
        _rootGrid.Children.Add(stack);

        // Refined folder directional micro-chevron pointing inward toward where the arc will bloom
        if (_isFolder)
        {
            _folderChevron = new Path
            {
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 5.5,
                Height = 9,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            UpdateFolderChevronDirection();
            _rootGrid.Children.Add(_folderChevron);
        }

        // Circular progress ring for ModifierHoldLock
        _progressRingPath = new Path
        {
            StrokeThickness = 3.2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        _rootGrid.Children.Add(_progressRingPath);

        // Small status dot when modifier is locked
        _lockDot = new Ellipse
        {
            Width = 7.5,
            Height = 7.5,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 4, 0),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        _rootGrid.Children.Add(_lockDot);

        ApplyPalette(palette);

        if (_action?.Kind == ActionKind.ModifierHoldLock && _action.Keys.Count > 0)
        {
            _inputEngine.ModifierLockChanged += OnModifierLockChanged;
            Unloaded += (_, _) => _inputEngine.ModifierLockChanged -= OnModifierLockChanged;
            RefreshModifierVisual();
        }

        MouseEnter += (_, _) => UpdateVisualBrush();
        MouseLeave += (_, _) => UpdateVisualBrush();
        PreviewMouseLeftButtonDown += OnPointerDown;
        PreviewMouseMove += OnPointerMove;
        PreviewMouseLeftButtonUp += OnPointerUp;
        LostMouseCapture += (_, _) => CancelInteraction();
    }

    public void UpdateDockEdge(DockEdge edge)
    {
        _dockEdge = edge;
        UpdateFolderChevronDirection();
    }

    private void UpdateFolderChevronDirection()
    {
        if (_folderChevron == null) return;
        if (_dockEdge == DockEdge.Right)
        {
            _folderChevron.Data = Geometry.Parse("M4,1 L1,4.5 L4,8");
            _folderChevron.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            _folderChevron.Margin = new Thickness(3.5, 0, 0, 0);
        }
        else
        {
            _folderChevron.Data = Geometry.Parse("M1,1 L4,4.5 L1,8");
            _folderChevron.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            _folderChevron.Margin = new Thickness(0, 0, 3.5, 0);
        }
    }

    public void ApplyPalette(GlassPalette palette)
    {
        _palette = palette;
        _progressRingPath.Stroke = palette.AccentBrush;
        _lockDot.Fill = palette.AccentBrush;
        _specularGloss.Background = palette.SpecularHighlightBrush;
        if (_folderChevron != null) _folderChevron.Stroke = palette.FolderBadgeBrush;

        // Subtle individual orb shadow ONLY when hardware GPU acceleration is available (RenderTier > 0);
        // on RDP / software rendering (Tier 0), skip per-button DropShadowEffect shaders so sidebar slide stays 60fps!
        if (!_isInsideArc && (RenderCapability.Tier >> 16) > 0)
        {
            Effect = new DropShadowEffect
            {
                Color = palette.ShadowColor,
                BlurRadius = 10,
                ShadowDepth = 1.5,
                Opacity = palette.IsDark ? 0.36 : 0.22
            };
        }
        else
        {
            Effect = null;
        }

        UpdateVisualBrush();
    }

    public void SetFolderOpenState(bool isOpen)
    {
        IsFolderOpen = isOpen;
        UpdateVisualBrush();
    }

    /// <summary>
    /// Called by ArcFolderWindow the moment a scroll drag begins so no arc button stays highlighted or fires.
    /// </summary>
    public void CancelArcPress()
    {
        if (!_isPressed) return;
        _isDraggingOut = true;
        StopTimersAndRings(springBackTrackball: false);
        _isPressed = false;
        AnimateScale(1.0);
        UpdateVisualBrush();
    }

    private void OnModifierLockChanged(ushort vk, bool locked)
    {
        if (_action == null || _action.Keys.Count == 0 || _action.Keys[0] != vk) return;
        Dispatcher.BeginInvoke(RefreshModifierVisual);
    }

    private void RefreshModifierVisual()
    {
        if (_action == null || _action.Kind != ActionKind.ModifierHoldLock || _action.Keys.Count == 0) return;
        bool isLocked = _inputEngine.IsModifierLocked(_action.Keys[0]);
        _lockDot.Visibility = isLocked ? Visibility.Visible : Visibility.Collapsed;
        UpdateVisualBrush();
    }

    private void RebuildIconVisual(System.Windows.Media.Brush foreground)
    {
        string iconStr = _isFolder ? (_folderEntry?.FolderIcon ?? "svg:folder") : (_action?.Icon ?? "");
        string labelStr = _isFolder ? (_folderEntry?.FolderName ?? "分组") : (_action?.Label ?? "");

        // Text-only orb (when user deliberately leaves icon empty so e.g. "Win+V" displays cleanly centered!)
        if (string.IsNullOrWhiteSpace(iconStr))
        {
            _iconHost.Content = null;
            _iconHost.Visibility = Visibility.Collapsed;
            _labelText.Visibility = Visibility.Visible;
            _labelText.FontSize = labelStr.Length <= 4 ? Math.Max(10.5, Width * 0.24) : Math.Max(8.8, Width * 0.195);
            _labelText.FontWeight = FontWeights.SemiBold;
            _labelText.Foreground = foreground;
            _labelText.Margin = new Thickness(0);
            return;
        }

        _iconHost.Visibility = Visibility.Visible;
        _labelText.FontSize = Math.Max(8.2, Width * 0.175);
        _labelText.FontWeight = FontWeights.Medium;
        _labelText.Margin = new Thickness(0, 1.5, 0, 0);
        _labelText.Visibility = (string.IsNullOrWhiteSpace(labelStr) || string.Equals(labelStr, iconStr, StringComparison.OrdinalIgnoreCase))
            ? Visibility.Collapsed
            : Visibility.Visible;

        double iconSize = Math.Max(14, Width * 0.35);
        var vectorIcon = VectorIconFactory.TryCreateIcon(labelStr, iconStr, iconSize, foreground);
        if (vectorIcon != null)
        {
            _iconHost.Content = vectorIcon;
            return;
        }

        bool isTextIcon = iconStr.Length >= 3;
        _iconHost.Content = new TextBlock
        {
            Text = iconStr,
            FontSize = isTextIcon ? Math.Max(11, Width * 0.24) : Math.Max(14, Width * 0.34),
            FontWeight = isTextIcon ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = foreground,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            LineHeight = Math.Max(14, Width * 0.38)
        };
    }

    private void UpdateVisualBrush()
    {
        bool isModifierLocked = _action?.Kind == ActionKind.ModifierHoldLock &&
                                _action.Keys.Count > 0 &&
                                _inputEngine.IsModifierLocked(_action.Keys[0]);

        System.Windows.Media.Brush iconFg;

        if (isModifierLocked || (_isFolder && IsFolderOpen) || (_isPressed && !_isInsideArc && !_isFolder))
        {
            Background = _palette.AccentSoftBrush;
            BorderBrush = _palette.AccentBrush;
            iconFg = System.Windows.Media.Brushes.White;
            _labelText.Foreground = System.Windows.Media.Brushes.White;
            if (_folderChevron != null) _folderChevron.Stroke = System.Windows.Media.Brushes.White;
        }
        else
        {
            Background = (IsMouseOver && !_isFolder)
                ? _palette.ButtonHoverBackground
                : (_isFolder ? _palette.FolderTintBackground : _palette.ButtonBackground);
            BorderBrush = _palette.ButtonBorder;
            iconFg = _palette.ForegroundPrimary;
            _labelText.Foreground = _palette.ForegroundSecondary;
            if (_folderChevron != null) _folderChevron.Stroke = _palette.FolderBadgeBrush;
        }

        RebuildIconVisual(iconFg);
    }

    private void AnimateScale(double target)
    {
        var anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(95))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        _scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        _scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
    }

    private WpfPoint GetCursorDip()
    {
        Win32.GetCursorPos(out var pt);
        double dpi = Math.Max(0.5, _getDpiScale());
        return new WpfPoint(pt.X / dpi, pt.Y / dpi);
    }

    private void OnPointerDown(object sender, MouseButtonEventArgs e)
    {
        _isPressed = true;
        _isDraggingOut = false;
        _modifierLockedThisPress = false;
        _pressOrigin = e.GetPosition(this);
        _pressScreenDip = GetCursorDip();

        if (!_isInsideArc)
        {
            AnimateScale(0.92);
            UpdateVisualBrush();
        }

        if (_isFolder)
        {
            e.Handled = true;
            CaptureMouse();
            return;
        }

        if (_action == null) return;

        if (!_isInsideArc)
        {
            e.Handled = true;
            CaptureMouse();
        }

        if (_action.Kind == ActionKind.AutoRepeatKey)
        {
            StartAutoRepeat();
        }
        else if (_action.Kind == ActionKind.ModifierHoldLock && _action.Keys.Count > 0)
        {
            ushort vk = _action.Keys[0];
            if (!_inputEngine.IsModifierLocked(vk))
            {
                StartModifierHoldRing();
            }
        }
    }

    private void OnPointerMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isPressed) return;

        var pos = e.GetPosition(this);
        double dx = pos.X - _pressOrigin.X;
        double dy = pos.Y - _pressOrigin.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);

        // Inside scrollable arc: dragging > 6 DIP immediately cancels button tap so arc scrolls cleanly
        if (_isInsideArc && dist > 6.0)
        {
            _isDraggingOut = true;
            CancelInteraction();
            return;
        }

        // On outer bar (non-trackball): dragging >= 9 DIP before auto-repeat or lock triggers seamlessly drags the whole ThumbBar!
        if (!_isInsideArc && dist >= 9.0 && !_repeatAlreadyFired && !_modifierLockedThisPress)
        {
            // Also allow dragging away during early modifier hold (< 250ms) so dragging by Ctrl/Shift feels effortless
            bool modifierLockedIntoHold = _isHoldingModifier && _holdStopwatch.ElapsedMilliseconds > 260;
            if (!modifierLockedIntoHold)
            {
                var startScreen = _pressScreenDip;
                _isDraggingOut = true;
                CancelInteraction();
                BarDragRequested?.Invoke(startScreen);
            }
        }
    }

    private void OnPointerUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPressed) return;

        bool wasDraggingOut = _isDraggingOut;
        var pos = e.GetPosition(this);
        double dx = pos.X - _pressOrigin.X;
        double dy = pos.Y - _pressOrigin.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);

        StopTimersAndRings(springBackTrackball: true);
        _isPressed = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        AnimateScale(1.0);

        if (wasDraggingOut)
        {
            UpdateVisualBrush();
            return;
        }

        if (_isFolder && _folderEntry != null)
        {
            e.Handled = true;
            if (dist < Math.Max(Width, 44))
            {
                DebugLogger.Info("UI", $"FolderPointerUp '{_folderEntry.FolderName}' dist={dist:0.0}");
                // Invoke immediately without flashing bright hover/white background before ✕ orb mounts on top
                FolderClicked?.Invoke(_folderEntry, this);
            }
            else
            {
                UpdateVisualBrush();
            }
            return;
        }

        UpdateVisualBrush();

        if (_action == null) return;

        double maxTapDist = _isInsideArc ? 7.0 : 12.0;
        switch (_action.Kind)
        {
            case ActionKind.Shortcut:
                if (dist < maxTapDist)
                {
                    _ = _inputEngine.SendShortcutAsync(_action.Keys, _action.ComboHoldMs);
                    ActionTriggered?.Invoke(_action);
                }
                break;

            case ActionKind.MouseClick:
                if (dist < maxTapDist)
                {
                    _inputEngine.SendMouseClick(_action.MouseAction);
                    ActionTriggered?.Invoke(_action);
                }
                break;

            case ActionKind.AutoRepeatKey:
                // Fire single tap on clean release if auto-repeat hasn't already started (prevents accidental delete when dragging bar!)
                if (!_repeatAlreadyFired && dist < maxTapDist)
                {
                    FireActionOnce(_action);
                    ActionTriggered?.Invoke(_action);
                }
                else if (_repeatAlreadyFired)
                {
                    ActionTriggered?.Invoke(_action);
                }
                break;

            case ActionKind.ModifierHoldLock:
                if (!_modifierLockedThisPress && dist < maxTapDist && _action.Keys.Count > 0)
                {
                    ushort vk = _action.Keys[0];
                    if (_inputEngine.IsModifierLocked(vk))
                        _inputEngine.SetModifierLock(vk, false);
                    else
                        _inputEngine.SendSingleKeyTap(vk, 30);
                    ActionTriggered?.Invoke(_action);
                }
                break;

            case ActionKind.DirectionTrackball:
                if (dist < maxTapDist)
                {
                    DirectionPadRequested?.Invoke(_action, this);
                }
                break;
        }
    }

    private void CancelInteraction()
    {
        StopTimersAndRings(springBackTrackball: true);
        _isPressed = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        AnimateScale(1.0);
        UpdateVisualBrush();
    }

    private void StartAutoRepeat()
    {
        if (_action == null) return;
        _repeatAlreadyFired = false;

        // Wait RepeatInitialDelayMs before starting continuous repeat; clean short tap fires on release
        // so dragging the bar by Backspace/Delete NEVER accidentally deletes text!
        int initialDelay = Math.Max(160, _action.RepeatInitialDelayMs);
        int interval = Math.Max(28, _action.RepeatIntervalMs);

        _repeatDelayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(initialDelay) };
        _repeatDelayTimer.Tick += (_, _) =>
        {
            _repeatDelayTimer?.Stop();
            if (!_isPressed || _isDraggingOut) return;

            FireActionOnce(_action);
            _repeatAlreadyFired = true;

            _repeatTickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(interval) };
            _repeatTickTimer.Tick += (_, _) =>
            {
                if (!_isPressed || _isDraggingOut)
                {
                    _repeatTickTimer?.Stop();
                    return;
                }
                FireActionOnce(_action);
            };
            _repeatTickTimer.Start();
        };
        _repeatDelayTimer.Start();
    }

    private void FireActionOnce(ActionItem action)
    {
        if (action.Keys.Count == 1)
            _inputEngine.SendSingleKeyTap(action.Keys[0], 18);
        else if (action.Keys.Count > 1)
            _ = _inputEngine.SendShortcutAsync(action.Keys, 25);
    }

    // === Modifier Hold-to-Lock Progress Ring ===

    private void StartModifierHoldRing()
    {
        _isHoldingModifier = true;
        _holdStopwatch.Restart();
        _progressRingPath.Visibility = Visibility.Visible;

        // Show finger-safe floating HUD ~66 DIP above the button so small buttons are never blocked by the thumb!
        try
        {
            double dpi = Math.Max(0.5, _getDpiScale());
            var centerPx = PointToScreen(new WpfPoint(ActualWidth / 2.0, ActualHeight / 2.0));
            var centerDip = new WpfPoint(centerPx.X / dpi, centerPx.Y / dpi);
            ModifierHoldHudWindow.Instance.BeginHold(
                centerDip,
                Width,
                _action?.Label ?? "Mod",
                _dockEdge,
                _palette,
                dpi);
        }
        catch { }

        CompositionTarget.Rendering -= OnModifierRingFrame;
        CompositionTarget.Rendering += OnModifierRingFrame;
    }

    private void OnModifierRingFrame(object? sender, EventArgs e)
    {
        if (!_isHoldingModifier || !_isPressed || _action == null || _action.Keys.Count == 0)
        {
            StopModifierRing(completed: false);
            return;
        }

        double duration = Math.Max(350, _action.HoldLockDurationMs);
        double progress = Math.Clamp(_holdStopwatch.ElapsedMilliseconds / duration, 0.0, 1.0);
        UpdateProgressRingGeometry(progress);
        ModifierHoldHudWindow.Instance.UpdateProgress(progress);

        if (progress >= 1.0)
        {
            _modifierLockedThisPress = true;
            StopModifierRing(completed: true);
            _inputEngine.SetModifierLock(_action.Keys[0], true);
            AnimateScale(1.08);
            RefreshModifierVisual();
        }
    }

    private void UpdateProgressRingGeometry(double progress)
    {
        double w = ActualWidth > 0 ? ActualWidth : Width;
        double h = ActualHeight > 0 ? ActualHeight : Height;
        double r = Math.Min(w, h) / 2.0 - 2.2;
        double cx = w / 2.0;
        double cy = h / 2.0;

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
        _progressRingPath.Data = geo;
    }

    private void StopModifierRing(bool completed = false)
    {
        bool wasHolding = _isHoldingModifier;
        _isHoldingModifier = false;
        _holdStopwatch.Stop();
        CompositionTarget.Rendering -= OnModifierRingFrame;
        _progressRingPath.Visibility = Visibility.Collapsed;
        _progressRingPath.Data = null;

        if (wasHolding)
        {
            if (completed)
                ModifierHoldHudWindow.Instance.CompleteLocked();
            else
                ModifierHoldHudWindow.Instance.CancelImmediate();
        }
    }

    private void StopTimersAndRings(bool springBackTrackball = false)
    {
        _repeatDelayTimer?.Stop();
        _repeatDelayTimer = null;
        _repeatTickTimer?.Stop();
        _repeatTickTimer = null;

        StopModifierRing();
    }
}
