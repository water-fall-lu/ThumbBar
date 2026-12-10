using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using FormsScreen = System.Windows.Forms.Screen;

namespace ThumbBar.Native;

public sealed class MonitorDescriptor
{
    public string Fingerprint { get; init; } = string.Empty;
    public string DeviceName { get; init; } = string.Empty;
    public string FriendlyName { get; init; } = string.Empty;
    public bool IsPrimary { get; init; }
    public bool IsRdpSession { get; init; }
    public bool IsPortrait => PhysicalBounds.Height > PhysicalBounds.Width;

    /// <summary>Physical pixels bounding rect of entire monitor.</summary>
    public Rect PhysicalBounds { get; init; }

    /// <summary>Physical pixels working area (excluding taskbar).</summary>
    public Rect PhysicalWorkArea { get; init; }

    /// <summary>Effective DPI scale factor (e.g. 1.0, 1.25, 1.5, 2.0).</summary>
    public double DpiScale { get; init; } = 1.0;

    /// <summary>WPF Device Independent Pixels (DIP) working area.</summary>
    public Rect DipWorkArea => new(
        PhysicalWorkArea.Left / DpiScale,
        PhysicalWorkArea.Top / DpiScale,
        PhysicalWorkArea.Width / DpiScale,
        PhysicalWorkArea.Height / DpiScale);

    /// <summary>WPF DIP full monitor bounds.</summary>
    public Rect DipBounds => new(
        PhysicalBounds.Left / DpiScale,
        PhysicalBounds.Top / DpiScale,
        PhysicalBounds.Width / DpiScale,
        PhysicalBounds.Height / DpiScale);
}

public sealed class DisplayManager : IDisposable
{
    public event Action? DisplaysChanged;
    public event Action? SessionChanged;

    public DisplayManager()
    {
        SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    private void OnSystemDisplaySettingsChanged(object? sender, EventArgs e)
    {
        ThumbBar.Services.DebugLogger.Info("DISP", $"DisplaySettingsChanged | IsRdp={Win32.IsRemoteSession()}");
        DisplaysChanged?.Invoke();
    }
    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        ThumbBar.Services.DebugLogger.Info("SESS", $"SystemEvents.SessionSwitch Reason={e.Reason} | IsRdp={Win32.IsRemoteSession()}");
        SessionChanged?.Invoke();
        DisplaysChanged?.Invoke();
    }

    public IReadOnlyList<MonitorDescriptor> GetMonitors()
    {
        bool isRdp = Win32.IsRemoteSession();
        var list = new List<MonitorDescriptor>();
        int idx = 1;

        foreach (var screen in FormsScreen.AllScreens)
        {
            var center = new Win32.POINT
            {
                X = screen.Bounds.Left + screen.Bounds.Width / 2,
                Y = screen.Bounds.Top + screen.Bounds.Height / 2
            };
            IntPtr hMon = Win32.MonitorFromPoint(center, 2);

            double dpiScale = 1.0;
            if (hMon != IntPtr.Zero && Win32.GetDpiForMonitor(hMon, Win32.MonitorDpiType.MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0 && dpiX > 0)
            {
                dpiScale = dpiX / 96.0;
            }

            string hwId = GetMonitorHardwareId(screen.DeviceName, out string monitorDesc);
            string sessionPrefix = isRdp ? "RDP" : "LOCAL";
            string fingerprint = !string.IsNullOrWhiteSpace(hwId)
                ? $"{sessionPrefix}:{hwId}"
                : $"{sessionPrefix}:{screen.DeviceName}:{Math.Max(screen.Bounds.Width, screen.Bounds.Height)}x{Math.Min(screen.Bounds.Width, screen.Bounds.Height)}";

            string friendly = isRdp
                ? $"远程桌面 (RDP) #{idx} ({screen.Bounds.Width}×{screen.Bounds.Height}, {(int)Math.Round(dpiScale * 100)}%)"
                : $"{(string.IsNullOrWhiteSpace(monitorDesc) ? $"显示器 #{idx}" : monitorDesc)} {(screen.Primary ? "[主屏]" : "[副屏]")} ({screen.Bounds.Width}×{screen.Bounds.Height}, {(int)Math.Round(dpiScale * 100)}%)";

            list.Add(new MonitorDescriptor
            {
                Fingerprint = fingerprint,
                DeviceName = screen.DeviceName,
                FriendlyName = friendly,
                IsPrimary = screen.Primary,
                IsRdpSession = isRdp,
                PhysicalBounds = new Rect(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height),
                PhysicalWorkArea = new Rect(screen.WorkingArea.X, screen.WorkingArea.Y, screen.WorkingArea.Width, screen.WorkingArea.Height),
                DpiScale = dpiScale
            });

            idx++;
        }

        return list;
    }

    public MonitorDescriptor? FindMonitorAtPhysicalPoint(double px, double py)
    {
        var monitors = GetMonitors();
        return monitors.FirstOrDefault(m =>
            px >= m.PhysicalBounds.Left && px < m.PhysicalBounds.Right &&
            py >= m.PhysicalBounds.Top && py < m.PhysicalBounds.Bottom)
            ?? monitors.FirstOrDefault(m => m.IsPrimary)
            ?? monitors.FirstOrDefault();
    }

    public MonitorDescriptor? FindMonitorByFingerprint(string? fingerprint)
    {
        var monitors = GetMonitors();
        if (!string.IsNullOrWhiteSpace(fingerprint))
        {
            var exact = monitors.FirstOrDefault(m => string.Equals(m.Fingerprint, fingerprint, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;
        }
        return monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault();
    }

    private static string GetMonitorHardwareId(string deviceName, out string monitorString)
    {
        monitorString = string.Empty;
        try
        {
            var dev = new Win32.DISPLAY_DEVICE { cb = Marshal.SizeOf<Win32.DISPLAY_DEVICE>() };
            if (Win32.EnumDisplayDevices(deviceName, 0, ref dev, 1))
            {
                monitorString = dev.DeviceString?.Trim() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(dev.DeviceID))
                {
                    // Trim volatile instance suffix while keeping EDID model code
                    var parts = dev.DeviceID.Split('#');
                    if (parts.Length >= 2) return $"{parts[0]}#{parts[1]}";
                    return dev.DeviceID;
                }
            }
        }
        catch { }
        return string.Empty;
    }

    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
    }
}
