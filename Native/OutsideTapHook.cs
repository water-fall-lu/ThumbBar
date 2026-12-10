using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using ThumbBar.Services;

namespace ThumbBar.Native;

/// <summary>
/// Lightweight, zero-stall outside-interaction detector active ONLY while an unlocked Arc Folder,
/// Direction Pad, or Auto-Collapse bar is open.
/// Combines:
///  1. WH_MOUSE_LL (mouse clicks + wheel)
///  2. Persistent lazy Raw Input sink (Touch Screen + Pen ONLY — never floods UI thread with mouse-move packets!)
///  3. EVENT_SYSTEM_CAPTURESTART WinEventHook (catches pointer/mouse capture in already-focused Electron/Antigravity)
///  4. 50ms fallback checking Foreground HWND change & GetAsyncKeyState low-bit (0x0001)
/// </summary>
public sealed class OutsideTapHook : IDisposable
{
    private const int RawBufSize = 2048;

    private IntPtr _hookId;
    private Win32.LowLevelMouseProc? _proc;

    private IntPtr _captureEventHook;
    private Win32.WinEventDelegate? _captureEventProc;

    // Persistent message-only window created ONCE lazily (zero HwndSource creation lag on folder tap!)
    private HwndSource? _rawInputSource;
    private IntPtr _rawBuf = IntPtr.Zero;
    private bool _rawInputRegistered;
    private bool _isListening;
    private DispatcherTimer? _touchCheckTimer;

    private DispatcherTimer? _fallbackTimer;
    private IntPtr _initialForegroundHwnd;
    private readonly Stopwatch _armWatch = new();
    private bool _wasLeftDown;
    private bool _wasRightDown;

    private Func<int, int, bool>? _isInsideOwnUi;
    private Action? _onOutsideDown;

    public bool IsActive => _isListening;

    public void Start(Func<int, int, bool> isInsideOwnUi, Action onOutsideDown)
    {
        Stop();
        var sw = Stopwatch.StartNew();
        _isInsideOwnUi = isInsideOwnUi;
        _onOutsideDown = onOutsideDown;
        _initialForegroundHwnd = Win32.GetForegroundWindow();
        _armWatch.Restart();
        _isListening = true;

        // Clear any stale 0x0001 "pressed since last call" flags from the tap that just opened our popup
        short initL = Win32.GetAsyncKeyState(0x01);
        short initR = Win32.GetAsyncKeyState(0x02);
        _wasLeftDown = (initL & 0x8000) != 0;
        _wasRightDown = (initR & 0x8000) != 0;

        // 1. Low-level mouse hook
        _proc = HookCallback;
        IntPtr hMod = Win32.GetModuleHandle(null);
        _hookId = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, _proc, hMod, 0);
        if (_hookId == IntPtr.Zero)
        {
            _hookId = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, _proc, IntPtr.Zero, 0);
        }

        // 2. Register Touch/Pen Raw Input ONLY while listening (unregistered immediately in Stop() so ZERO hooks remain when idle!)
        RegisterRawTouchSink();

        // 3. WinEventHook for capture start in other apps
        _captureEventProc = OnCaptureStartEvent;
        _captureEventHook = Win32.SetWinEventHook(
            Win32.EVENT_SYSTEM_CAPTURESTART,
            Win32.EVENT_SYSTEM_CAPTURESTART,
            IntPtr.Zero,
            _captureEventProc,
            0,
            0,
            Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS);

        // 4. 50ms fallback timer
        _fallbackTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _fallbackTimer.Tick += OnFallbackTick;
        _fallbackTimer.Start();

        sw.Stop();
        if (sw.ElapsedMilliseconds > 5)
        {
            DebugLogger.Info("HOOK", $"OutsideTapHook.Start took {sw.ElapsedMilliseconds}ms | mouseHook={_hookId != IntPtr.Zero} rawTouch={_rawInputRegistered} captureHook={_captureEventHook != IntPtr.Zero}");
        }
    }

    public void Stop()
    {
        _isListening = false;
        if (_touchCheckTimer != null)
        {
            _touchCheckTimer.Stop();
            _touchCheckTimer = null;
        }
        if (_fallbackTimer != null)
        {
            _fallbackTimer.Stop();
            _fallbackTimer.Tick -= OnFallbackTick;
            _fallbackTimer = null;
        }
        if (_captureEventHook != IntPtr.Zero)
        {
            Win32.UnhookWinEvent(_captureEventHook);
            _captureEventHook = IntPtr.Zero;
        }
        _captureEventProc = null;

        if (_hookId != IntPtr.Zero)
        {
            Win32.UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
        UnregisterRawTouchSink();
        _proc = null;
        _isInsideOwnUi = null;
        _onOutsideDown = null;
    }

    private void RegisterRawTouchSink()
    {
        try
        {
            if (_rawInputSource == null)
            {
                _rawBuf = Marshal.AllocHGlobal(RawBufSize);
                var p = new HwndSourceParameters("ThumbBarTouchRawSink")
                {
                    Width = 0,
                    Height = 0,
                    PositionX = 0,
                    PositionY = 0,
                    ParentWindow = new IntPtr(-3), // HWND_MESSAGE
                    WindowStyle = 0
                };
                _rawInputSource = new HwndSource(p);
                _rawInputSource.AddHook(RawInputWndProc);
            }

            if (!_rawInputRegistered)
            {
                var hwnd = _rawInputSource.Handle;
                var devices = new[]
                {
                    // Touch Screen + Pen ONLY while popup is active
                    new Win32.RAWINPUTDEVICE { usUsagePage = 0x0D, usUsage = 0x04, dwFlags = Win32.RIDEV_INPUTSINK, hwndTarget = hwnd },
                    new Win32.RAWINPUTDEVICE { usUsagePage = 0x0D, usUsage = 0x02, dwFlags = Win32.RIDEV_INPUTSINK, hwndTarget = hwnd }
                };

                _rawInputRegistered = Win32.RegisterRawInputDevices(
                    devices,
                    (uint)devices.Length,
                    (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICE>());
            }
        }
        catch (Exception ex)
        {
            _rawInputRegistered = false;
            DebugLogger.Warn("HOOK", $"RawInput register failed: {ex.Message}");
        }
    }

    private void UnregisterRawTouchSink()
    {
        if (!_rawInputRegistered) return;
        try
        {
            var devices = new[]
            {
                new Win32.RAWINPUTDEVICE { usUsagePage = 0x0D, usUsage = 0x04, dwFlags = Win32.RIDEV_REMOVE, hwndTarget = IntPtr.Zero },
                new Win32.RAWINPUTDEVICE { usUsagePage = 0x0D, usUsage = 0x02, dwFlags = Win32.RIDEV_REMOVE, hwndTarget = IntPtr.Zero }
            };
            Win32.RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICE>());
        }
        catch { }
        _rawInputRegistered = false;
    }

    private IntPtr RawInputWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (!_isListening || msg != Win32.WM_INPUT || _armWatch.ElapsedMilliseconds < 140 || _rawBuf == IntPtr.Zero)
            return IntPtr.Zero;

        uint headerSize = (uint)Marshal.SizeOf<Win32.RAWINPUTHEADER>();
        uint size = RawBufSize;
        uint res = Win32.GetRawInputData(lParam, Win32.RID_INPUT, _rawBuf, ref size, headerSize);
        if (res != unchecked((uint)-1) && res >= headerSize)
        {
            var header = Marshal.PtrToStructure<Win32.RAWINPUTHEADER>(_rawBuf);
            if (header.dwType == Win32.RIM_TYPEHID)
            {
                ScheduleDeferredCursorCheck("RAW_TOUCH");
            }
        }
        return IntPtr.Zero;
    }

    private void ScheduleDeferredCursorCheck(string source)
    {
        if (_touchCheckTimer != null) return;
        _touchCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(22) };
        _touchCheckTimer.Tick += (_, _) =>
        {
            if (_touchCheckTimer != null)
            {
                _touchCheckTimer.Stop();
                _touchCheckTimer = null;
            }
            if (_isListening && _armWatch.ElapsedMilliseconds >= 140)
            {
                CheckCursorOutsideAndNotify(source);
            }
        };
        _touchCheckTimer.Start();
    }

    private void OnCaptureStartEvent(
        IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (!_isListening || _armWatch.ElapsedMilliseconds < 140) return;
        CheckCursorOutsideAndNotify("CAPTURE_START");
    }

    private void CheckCursorOutsideAndNotify(string source)
    {
        if (!_isListening) return;
        if (Win32.GetCursorPos(out var pt))
        {
            bool inside = _isInsideOwnUi?.Invoke(pt.X, pt.Y) ?? false;
            if (!inside)
            {
                DebugLogger.Info("HOOK", $"OutsideDismiss trigger={source} cursor=({pt.X},{pt.Y})");
                _onOutsideDown?.Invoke();
            }
        }
    }

    private void OnFallbackTick(object? sender, EventArgs e)
    {
        if (!_isListening) return;
        if (_armWatch.ElapsedMilliseconds < 120)
        {
            Win32.GetAsyncKeyState(0x01);
            Win32.GetAsyncKeyState(0x02);
            return;
        }

        // 1. Foreground window changed (taskbar / another app / IME)
        IntPtr currentFg = Win32.GetForegroundWindow();
        if (currentFg != IntPtr.Zero && _initialForegroundHwnd != IntPtr.Zero && currentFg != _initialForegroundHwnd)
        {
            DebugLogger.Info("HOOK", $"OutsideDismiss trigger=FG_CHANGE newFg={Win32.GetProcessNameFromHwnd(currentFg)}");
            _onOutsideDown?.Invoke();
            return;
        }

        // 2. Mouse click polling (both current down 0x8000 and pressed-since-last 0x0001)
        short stateL = Win32.GetAsyncKeyState(0x01);
        short stateR = Win32.GetAsyncKeyState(0x02);
        bool leftDown = (stateL & 0x8000) != 0;
        bool rightDown = (stateR & 0x8000) != 0;
        bool leftPressedSinceLast = (stateL & 0x0001) != 0 || (leftDown && !_wasLeftDown);
        bool rightPressedSinceLast = (stateR & 0x0001) != 0 || (rightDown && !_wasRightDown);

        _wasLeftDown = leftDown;
        _wasRightDown = rightDown;

        if (leftPressedSinceLast || rightPressedSinceLast)
        {
            CheckCursorOutsideAndNotify("ASYNC_KEY");
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (_isListening && nCode >= 0 && _armWatch.ElapsedMilliseconds >= 110)
        {
            int msg = wParam.ToInt32();
            if (msg is Win32.WM_LBUTTONDOWN or Win32.WM_LBUTTONUP or Win32.WM_RBUTTONDOWN or Win32.WM_MBUTTONDOWN or Win32.WM_MOUSEWHEEL)
            {
                var hookStruct = Marshal.PtrToStructure<Win32.MSLLHOOKSTRUCT>(lParam);
                bool inside = _isInsideOwnUi?.Invoke(hookStruct.pt.X, hookStruct.pt.Y) ?? false;
                if (!inside)
                {
                    DebugLogger.Info("HOOK", $"OutsideDismiss trigger=WH_MOUSE_LL(0x{msg:X}) pt=({hookStruct.pt.X},{hookStruct.pt.Y})");
                    _onOutsideDown?.Invoke();
                }
            }
        }
        return Win32.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        Stop();
        if (_rawInputSource != null)
        {
            try
            {
                _rawInputSource.RemoveHook(RawInputWndProc);
                _rawInputSource.Dispose();
            }
            catch { }
            _rawInputSource = null;
        }
        if (_rawBuf != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_rawBuf);
            _rawBuf = IntPtr.Zero;
        }
    }
}
