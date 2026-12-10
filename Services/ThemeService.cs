using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using ThumbBar.Models;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;
using MediaSolidBrush = System.Windows.Media.SolidColorBrush;
using AppThemeMode = ThumbBar.Models.ThemeMode;

namespace ThumbBar.Services;

public sealed class GlassPalette
{
    public bool IsDark { get; init; }
    public MediaBrush BarBackground { get; init; } = null!;
    public MediaBrush DockShellBackground { get; init; } = null!;
    public MediaBrush BarBorder { get; init; } = null!;
    public MediaBrush ButtonBackground { get; init; } = null!;
    public MediaBrush ButtonHoverBackground { get; init; } = null!;
    public MediaBrush ButtonPressedBackground { get; init; } = null!;
    public MediaBrush ButtonBorder { get; init; } = null!;
    public MediaBrush FolderTintBackground { get; init; } = null!;
    public MediaBrush FolderBadgeBrush { get; init; } = null!;
    public MediaBrush AccentBrush { get; init; } = null!;
    public MediaBrush AccentSoftBrush { get; init; } = null!;
    public MediaBrush ForegroundPrimary { get; init; } = null!;
    public MediaBrush ForegroundSecondary { get; init; } = null!;
    public MediaBrush GrabHandleBrush { get; init; } = null!;
    public MediaBrush ArcTrackBrush { get; init; } = null!;
    public MediaBrush CloseButtonBackground { get; init; } = null!;
    public MediaBrush SpecularHighlightBrush { get; init; } = null!;
    public MediaColor ShadowColor { get; init; }
    public MediaColor AccentColor { get; init; }
}

public sealed class ThemeService : IDisposable
{
    private AppThemeMode _mode = AppThemeMode.Auto;
    private double _opacity = 0.88;

    public GlassPalette Current { get; private set; } = null!;
    public event Action<GlassPalette>? ThemeChanged;

    public ThemeService()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        RebuildPalette();
    }

    public void Update(AppThemeMode mode, double opacity)
    {
        _mode = mode;
        _opacity = Math.Clamp(opacity, 0.45, 1.0);
        RebuildPalette();
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && _mode == AppThemeMode.Auto)
        {
            RebuildPalette();
        }
    }

    private void RebuildPalette()
    {
        bool isDark = _mode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => IsWindowsDarkTheme()
        };

        byte aOrb = (byte)Math.Round(255 * Math.Clamp(_opacity, 0.48, 0.95));
        byte aTrack = (byte)Math.Round(255 * Math.Clamp(_opacity * 0.72, 0.34, 0.82));
        byte aShell = (byte)Math.Round(255 * Math.Clamp(_opacity * 0.56, 0.24, 0.68));

        if (isDark)
        {
            // Refined visionOS / iPadOS frosted obsidian glass orb
            var orbBg = new LinearGradientBrush(
                MediaColor.FromArgb(aOrb, 64, 72, 90),
                MediaColor.FromArgb(aOrb, 32, 37, 48),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            orbBg.Freeze();

            var orbHover = new LinearGradientBrush(
                MediaColor.FromArgb(245, 82, 94, 118),
                MediaColor.FromArgb(245, 45, 52, 68),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            orbHover.Freeze();

            var folderBg = new LinearGradientBrush(
                MediaColor.FromArgb(aOrb, 58, 78, 114),
                MediaColor.FromArgb(aOrb, 30, 42, 64),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            folderBg.Freeze();

            var pressedBg = new LinearGradientBrush(
                MediaColor.FromArgb(250, 96, 165, 250),
                MediaColor.FromArgb(250, 37, 99, 235),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            pressedBg.Freeze();

            var rimBorder = new LinearGradientBrush(
                MediaColor.FromArgb(145, 255, 255, 255),
                MediaColor.FromArgb(35, 255, 255, 255),
                new System.Windows.Point(0.1, 0), new System.Windows.Point(0.9, 1));
            rimBorder.Freeze();

            var closeBg = new LinearGradientBrush(
                MediaColor.FromArgb(242, 244, 92, 102),
                MediaColor.FromArgb(242, 204, 54, 68),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            closeBg.Freeze();

            var shellBg = new LinearGradientBrush(
                MediaColor.FromArgb(aShell, 38, 44, 58),
                MediaColor.FromArgb(aShell, 20, 24, 34),
                new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
            shellBg.Freeze();

            Current = new GlassPalette
            {
                IsDark = true,
                BarBackground = orbBg,
                DockShellBackground = shellBg,
                BarBorder = rimBorder,
                ButtonBackground = orbBg,
                ButtonHoverBackground = orbHover,
                ButtonPressedBackground = pressedBg,
                ButtonBorder = rimBorder,
                FolderTintBackground = orbBg,
                FolderBadgeBrush = Freeze(MediaColor.FromRgb(147, 197, 253)),
                AccentBrush = Freeze(MediaColor.FromRgb(96, 165, 250)),
                AccentSoftBrush = pressedBg,
                ForegroundPrimary = Freeze(MediaColor.FromRgb(248, 250, 252)),
                ForegroundSecondary = Freeze(MediaColor.FromRgb(190, 202, 220)),
                GrabHandleBrush = Freeze(MediaColor.FromArgb(165, 226, 232, 240)),
                ArcTrackBrush = Freeze(MediaColor.FromArgb(aTrack, 24, 29, 40)),
                CloseButtonBackground = closeBg,
                SpecularHighlightBrush = Freeze(MediaColor.FromArgb(42, 255, 255, 255)),
                ShadowColor = MediaColor.FromArgb(165, 0, 0, 0),
                AccentColor = MediaColor.FromRgb(59, 130, 246)
            };
        }
        else
        {
            // Refined pearl / frosted crystal glass orb
            var orbBg = new LinearGradientBrush(
                MediaColor.FromArgb(aOrb, 255, 255, 255),
                MediaColor.FromArgb(aOrb, 232, 239, 249),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            orbBg.Freeze();

            var orbHover = new LinearGradientBrush(
                MediaColor.FromArgb(250, 255, 255, 255),
                MediaColor.FromArgb(250, 219, 234, 254),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            orbHover.Freeze();

            var folderBg = new LinearGradientBrush(
                MediaColor.FromArgb(aOrb, 238, 246, 255),
                MediaColor.FromArgb(aOrb, 212, 228, 252),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            folderBg.Freeze();

            var pressedBg = new LinearGradientBrush(
                MediaColor.FromArgb(250, 59, 130, 246),
                MediaColor.FromArgb(250, 29, 78, 216),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            pressedBg.Freeze();

            var rimBorder = new LinearGradientBrush(
                MediaColor.FromArgb(220, 255, 255, 255),
                MediaColor.FromArgb(90, 148, 163, 184),
                new System.Windows.Point(0.1, 0), new System.Windows.Point(0.9, 1));
            rimBorder.Freeze();

            var closeBg = new LinearGradientBrush(
                MediaColor.FromArgb(245, 248, 113, 113),
                MediaColor.FromArgb(245, 220, 38, 38),
                new System.Windows.Point(0.15, 0.05), new System.Windows.Point(0.85, 0.95));
            closeBg.Freeze();

            var shellBg = new LinearGradientBrush(
                MediaColor.FromArgb(aShell, 248, 251, 255),
                MediaColor.FromArgb(aShell, 224, 234, 248),
                new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
            shellBg.Freeze();

            Current = new GlassPalette
            {
                IsDark = false,
                BarBackground = orbBg,
                DockShellBackground = shellBg,
                BarBorder = rimBorder,
                ButtonBackground = orbBg,
                ButtonHoverBackground = orbHover,
                ButtonPressedBackground = pressedBg,
                ButtonBorder = rimBorder,
                FolderTintBackground = orbBg,
                FolderBadgeBrush = Freeze(MediaColor.FromRgb(37, 99, 235)),
                AccentBrush = Freeze(MediaColor.FromRgb(37, 99, 235)),
                AccentSoftBrush = pressedBg,
                ForegroundPrimary = Freeze(MediaColor.FromRgb(15, 23, 42)),
                ForegroundSecondary = Freeze(MediaColor.FromRgb(71, 85, 105)),
                GrabHandleBrush = Freeze(MediaColor.FromArgb(150, 51, 65, 85)),
                ArcTrackBrush = Freeze(MediaColor.FromArgb(aTrack, 241, 245, 252)),
                CloseButtonBackground = closeBg,
                SpecularHighlightBrush = Freeze(MediaColor.FromArgb(120, 255, 255, 255)),
                ShadowColor = MediaColor.FromArgb(95, 15, 23, 42),
                AccentColor = MediaColor.FromRgb(37, 99, 235)
            };
        }

        ThemeChanged?.Invoke(Current);
    }

    private static MediaSolidBrush Freeze(MediaColor color)
    {
        var b = new MediaSolidBrush(color);
        b.Freeze();
        return b;
    }

    private static bool IsWindowsDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val)
                return val == 0;
        }
        catch { }
        return true;
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
