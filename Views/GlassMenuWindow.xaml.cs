using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using ThumbBar.Controls;
using ThumbBar.Native;
using ThumbBar.Services;
using MediaColor = System.Windows.Media.Color;

namespace ThumbBar.Views;

public sealed record GlassMenuItemSpec(
    string Label,
    string? IconKey,
    Action? OnClick,
    bool IsSeparator = false,
    bool IsDanger = false);

/// <summary>
/// Modern rounded frosted-glass context menu shared by BOTH the System Tray icon
/// and the FloatingBar right-click action (replaces dated WinForms/Win32 menus).
/// </summary>
public partial class GlassMenuWindow : Window
{
    private static GlassMenuWindow? _activeInstance;
    private readonly GlassPalette _palette;

    private GlassMenuWindow(GlassPalette palette, IReadOnlyList<GlassMenuItemSpec> items)
    {
        InitializeComponent();
        _palette = palette;

        MenuCard.Background = palette.ButtonBackground;
        MenuCard.BorderBrush = palette.BarBorder;
        MenuCard.Effect = new DropShadowEffect
        {
            Color = palette.ShadowColor,
            BlurRadius = 22,
            ShadowDepth = 4,
            Opacity = palette.IsDark ? 0.55 : 0.28
        };

        var dangerFg = new SolidColorBrush(palette.IsDark
            ? MediaColor.FromRgb(252, 129, 129)
            : MediaColor.FromRgb(220, 38, 38));

        var hoverBg = new SolidColorBrush(palette.IsDark
            ? MediaColor.FromArgb(46, 255, 255, 255)
            : MediaColor.FromArgb(24, 37, 99, 235));

        var dangerHoverBg = new SolidColorBrush(palette.IsDark
            ? MediaColor.FromArgb(55, 239, 68, 68)
            : MediaColor.FromArgb(28, 220, 38, 38));

        foreach (var item in items)
        {
            if (item.IsSeparator)
            {
                ItemsStack.Children.Add(new Border
                {
                    Height = 1,
                    Margin = new Thickness(10, 5, 10, 5),
                    Background = palette.IsDark
                        ? new SolidColorBrush(MediaColor.FromArgb(35, 255, 255, 255))
                        : new SolidColorBrush(MediaColor.FromArgb(28, 15, 23, 42))
                });
                continue;
            }

            var fg = item.IsDanger ? dangerFg : palette.ForegroundPrimary;
            var rowGrid = new Grid { Margin = new Thickness(10, 8, 12, 8) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (!string.IsNullOrEmpty(item.IconKey))
            {
                var icon = VectorIconFactory.TryCreateIcon(item.IconKey, null, 15, fg);
                if (icon != null)
                {
                    if (icon is FrameworkElement fe)
                    {
                        fe.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                        fe.VerticalAlignment = VerticalAlignment.Center;
                    }
                    Grid.SetColumn(icon, 0);
                    rowGrid.Children.Add(icon);
                }
            }

            var txt = new TextBlock
            {
                Text = item.Label,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(txt, 1);
            rowGrid.Children.Add(txt);

            var rowBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = System.Windows.Media.Brushes.Transparent,
                Cursor = System.Windows.Input.Cursors.Hand,
                Child = rowGrid
            };

            rowBorder.MouseEnter += (_, _) => rowBorder.Background = item.IsDanger ? dangerHoverBg : hoverBg;
            rowBorder.MouseLeave += (_, _) => rowBorder.Background = System.Windows.Media.Brushes.Transparent;
            rowBorder.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                var action = item.OnClick;
                CloseMenu();
                action?.Invoke();
            };

            ItemsStack.Children.Add(rowBorder);
        }

        Deactivated += (_, _) => CloseMenu();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) CloseMenu(); };
    }

    public static void ShowAtCursor(GlassPalette palette, DisplayManager displayManager, IReadOnlyList<GlassMenuItemSpec> items)
    {
        _activeInstance?.CloseMenu();

        var menu = new GlassMenuWindow(palette, items);
        _activeInstance = menu;

        Win32.GetCursorPos(out var pt);
        var monitor = displayManager.FindMonitorAtPhysicalPoint(pt.X, pt.Y);
        double dpi = monitor?.DpiScale ?? 1.0;

        menu.Measure(new System.Windows.Size(400, 500));
        double w = menu.DesiredSize.Width > 0 ? menu.DesiredSize.Width : 248;
        double h = menu.DesiredSize.Height > 0 ? menu.DesiredSize.Height : 230;

        double curDipX = pt.X / dpi;
        double curDipY = pt.Y / dpi;
        double left = curDipX;
        double top = curDipY;

        if (monitor != null)
        {
            var work = monitor.DipWorkArea;
            if (left + w > work.Right + 8) left = curDipX - w + 10;
            if (top + h > work.Bottom + 8) top = curDipY - h + 6;
            left = Math.Clamp(left, work.Left - 8, Math.Max(work.Left - 8, work.Right - w + 8));
            top = Math.Clamp(top, work.Top - 8, Math.Max(work.Top - 8, work.Bottom - h + 8));
        }

        menu.Left = left;
        menu.Top = top;
        menu.MenuCard.Opacity = 0;
        menu.Show();

        // Position via exact physical pixels on the target monitor, then let WPF adapt its PerMonitorV2 DPI cleanly
        var hwnd = new System.Windows.Interop.WindowInteropHelper(menu).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var visualDpi = VisualTreeHelper.GetDpi(menu);
            double curDpi = visualDpi.DpiScaleX > 0 ? visualDpi.DpiScaleX : dpi;
            Win32.SetWindowPos(
                hwnd, Win32.HWND_TOPMOST,
                (int)Math.Round(left * dpi),
                (int)Math.Round(top * dpi),
                0, 0, Win32.SWP_NOSIZE);
            menu.InvalidateVisual();
        }

        menu.Activate();

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(115))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        menu.MenuCard.BeginAnimation(OpacityProperty, fade);
    }

    private void CloseMenu()
    {
        if (_activeInstance == this) _activeInstance = null;
        try { Close(); } catch { }
    }
}
