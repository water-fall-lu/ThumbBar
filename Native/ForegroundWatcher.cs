using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace ThumbBar.Native;

public sealed record ActiveAppInfo(string ProcessName, string WindowTitle, DateTime LastSeen);

/// <summary>
/// Watches foreground window changes via SetWinEventHook (zero polling)
/// and maintains a recent-apps history for one-click window picking.
/// </summary>
public sealed class ForegroundWatcher : IDisposable
{
    private IntPtr _hookHandle;
    private Win32.WinEventDelegate? _hookDelegate;
    private readonly string _ownProcessName;
    private readonly List<ActiveAppInfo> _recentApps = new();
    private readonly object _lock = new();

    public string CurrentProcessName { get; private set; } = string.Empty;
    public string CurrentWindowTitle { get; private set; } = string.Empty;

    public event Action<string, string>? ForegroundAppChanged;

    public ForegroundWatcher()
    {
        _ownProcessName = Process.GetCurrentProcess().ProcessName + ".exe";
    }

    public void Start()
    {
        if (_hookHandle != IntPtr.Zero) return;

        _hookDelegate = OnWinEvent;
        _hookHandle = Win32.SetWinEventHook(
            Win32.EVENT_SYSTEM_FOREGROUND,
            Win32.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _hookDelegate,
            0,
            0,
            Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS);

        // Seed with current foreground window
        var hwnd = Win32.GetForegroundWindow();
        ProcessForegroundHwnd(hwnd);
    }

    public IReadOnlyList<ActiveAppInfo> GetRecentApps()
    {
        lock (_lock)
        {
            return _recentApps.ToArray();
        }
    }

    private void OnWinEvent(
        IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (eventType == Win32.EVENT_SYSTEM_FOREGROUND && hwnd != IntPtr.Zero)
        {
            ProcessForegroundHwnd(hwnd);
        }
    }

    private void ProcessForegroundHwnd(IntPtr hwnd)
    {
        var procName = Win32.GetProcessNameFromHwnd(hwnd);
        if (string.IsNullOrWhiteSpace(procName)) return;

        // Ignore our own settings/calibration windows when switching scenes
        if (string.Equals(procName, _ownProcessName, StringComparison.OrdinalIgnoreCase))
            return;

        var title = Win32.GetWindowTitle(hwnd);
        bool changed = !string.Equals(CurrentProcessName, procName, StringComparison.OrdinalIgnoreCase);

        CurrentProcessName = procName;
        CurrentWindowTitle = title;

        lock (_lock)
        {
            _recentApps.RemoveAll(a => string.Equals(a.ProcessName, procName, StringComparison.OrdinalIgnoreCase));
            _recentApps.Insert(0, new ActiveAppInfo(procName, title, DateTime.Now));
            if (_recentApps.Count > 25)
                _recentApps.RemoveRange(25, _recentApps.Count - 25);
        }

        if (changed)
        {
            ForegroundAppChanged?.Invoke(procName, title);
        }
    }

    public void Dispose()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            Win32.UnhookWinEvent(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
        _hookDelegate = null;
    }
}
