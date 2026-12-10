using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ThumbBar.Services;

namespace ThumbBar.Native;

public enum InputBackendMode
{
    HardwareScanCodeSendInput,
    InterceptionHidDriver
}

public enum MouseButtonAction
{
    None,
    RightClick,
    MiddleClick
}

public interface IInputBackend : IDisposable
{
    string Name { get; }
    bool IsAvailable { get; }
    void SendKeyDown(ushort vk);
    void SendKeyUp(ushort vk);
    void SendMouseClick(MouseButtonAction action);
}

/// <summary>
/// Default zero-driver input backend using SendInput with full hardware scan codes
/// and proper extended-key flags (supports left/right modifier distinction).
/// </summary>
public sealed class ScanCodeSendInputBackend : IInputBackend
{
    public string Name => "标准硬件扫描码引擎 (SendInput)";
    public bool IsAvailable => true;

    public void SendKeyDown(ushort vk)
    {
        var input = BuildKeyInput(vk, keyUp: false);
        Win32.SendInput(1, new[] { input }, Marshal.SizeOf<Win32.INPUT>());
    }

    public void SendKeyUp(ushort vk)
    {
        var input = BuildKeyInput(vk, keyUp: true);
        Win32.SendInput(1, new[] { input }, Marshal.SizeOf<Win32.INPUT>());
    }

    public void SendMouseClick(MouseButtonAction action)
    {
        uint downFlag = 0, upFlag = 0;
        switch (action)
        {
            case MouseButtonAction.RightClick:
                downFlag = Win32.MOUSEEVENTF_RIGHTDOWN;
                upFlag = Win32.MOUSEEVENTF_RIGHTUP;
                break;
            case MouseButtonAction.MiddleClick:
                downFlag = Win32.MOUSEEVENTF_MIDDLEDOWN;
                upFlag = Win32.MOUSEEVENTF_MIDDLEUP;
                break;
            default:
                return;
        }

        var inputs = new[]
        {
            new Win32.INPUT { type = Win32.INPUT_MOUSE, U = new Win32.InputUnion { mi = new Win32.MOUSEINPUT { dwFlags = downFlag } } },
            new Win32.INPUT { type = Win32.INPUT_MOUSE, U = new Win32.InputUnion { mi = new Win32.MOUSEINPUT { dwFlags = upFlag } } }
        };
        Win32.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Win32.INPUT>());
    }

    private static Win32.INPUT BuildKeyInput(ushort vk, bool keyUp)
    {
        uint scanEx = Win32.MapVirtualKey(vk, Win32.MAPVK_VK_TO_VSC_EX);
        ushort scan = (ushort)(scanEx & 0xFF);
        bool isExtended = ((scanEx & 0xFF00) == 0xE000) || InputKeyInfo.IsExtendedKey(vk);

        uint flags = 0;
        if (isExtended) flags |= Win32.KEYEVENTF_EXTENDEDKEY;
        if (keyUp) flags |= Win32.KEYEVENTF_KEYUP;

        return new Win32.INPUT
        {
            type = Win32.INPUT_KEYBOARD,
            U = new Win32.InputUnion
            {
                ki = new Win32.KEYBDINPUT
                {
                    wVk = vk,
                    wScan = scan,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
    }

    public void Dispose() { }
}

public sealed record InterceptionSlotInfo(int Slot, string HardwareId, string FriendlyLabel, int Priority);

/// <summary>
/// Optional kernel-driver HID keyboard backend via Interception (interception.dll).
/// Produces genuine hardware keyboard events without LLKHF_INJECTED flags.
/// </summary>
public sealed class InterceptionHidBackend : IInputBackend
{
    // Padded to 20 bytes to match InterceptionStroke union size safely
    [StructLayout(LayoutKind.Sequential, Size = 20)]
    private struct InterceptionKeyStroke
    {
        public ushort code;
        public ushort state;
        public uint information;
    }

    private const ushort INTERCEPTION_KEY_DOWN = 0x00;
    private const ushort INTERCEPTION_KEY_UP = 0x01;
    private const ushort INTERCEPTION_KEY_E0 = 0x02;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr CreateContextDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DestroyContextDelegate(IntPtr context);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SendDelegate(IntPtr context, int device, ref InterceptionKeyStroke stroke, uint nstroke);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint GetHardwareIdDelegate(IntPtr context, int device, IntPtr buffer, uint bufferSize);

    private readonly object _sync = new();
    private IntPtr _dllHandle;
    private IntPtr _context;
    private int _keyboardDevice = 1;
    private int _preferredSlot = 0; // 0 = auto
    private readonly List<InterceptionSlotInfo> _detectedSlots = new();
    private DestroyContextDelegate? _destroyContext;
    private SendDelegate? _send;
    private readonly ScanCodeSendInputBackend _mouseFallback = new();

    public string Name => "驱动级 HID 引擎 (Interception)";
    public bool IsAvailable => _context != IntPtr.Zero && _send != null;
    public int ActiveSlot => _keyboardDevice;
    public IReadOnlyList<InterceptionSlotInfo> DetectedSlots => _detectedSlots;
    public string StatusMessage { get; private set; } = "未检测到 interception.dll 驱动库";

    public InterceptionHidBackend()
    {
        TryInitialize();
    }

    public static string DriverCacheDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ThumbBar",
        "driver");

    public static bool EnsureEmbeddedResourceExtracted(string resourceLogicalName, string destinationPath)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            if (File.Exists(destinationPath) && new FileInfo(destinationPath).Length > 0)
                return true;

            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream(resourceLogicalName);
            if (stream == null) return false;

            using var fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            stream.CopyTo(fs);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static (bool Started, int ExitCode, string Message) RunEmbeddedDriverInstaller(bool install)
    {
        string installerPath = Path.Combine(DriverCacheDir, "install-interception.exe");
        string dllPath = Path.Combine(DriverCacheDir, "interception.dll");
        EnsureEmbeddedResourceExtracted("ThumbBar.Driver.interception.dll", dllPath);

        if (!EnsureEmbeddedResourceExtracted("ThumbBar.Driver.install-interception.exe", installerPath))
        {
            return (false, -1, "未在程序内置资源中找到 install-interception.exe。");
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = install ? "/install" : "/uninstall",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Normal
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (false, -1, "无法启动驱动安装程序。");
            proc.WaitForExit();
            return (true, proc.ExitCode, install
                ? "驱动安装命令已执行完成！请【重启电脑】使驱动级 HID 生效（重启后 ThumbBar 将自动识别）。"
                : "驱动卸载命令已执行完成！请【重启电脑】彻底移除驱动。");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (false, -1, "已取消管理员授权。");
        }
        catch (Exception ex)
        {
            return (false, -1, $"执行失败：{ex.Message}");
        }
    }

    public bool TryInitialize()
    {
        lock (_sync)
        {
            return TryInitializeUnsafe();
        }
    }

    private bool TryInitializeUnsafe()
    {
        if (IsAvailable) return true;

        try
        {
            if (_dllHandle == IntPtr.Zero)
            {
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                string localDll = Path.Combine(appDir, "interception.dll");
                string cachedDll = Path.Combine(DriverCacheDir, "interception.dll");

                // Automatically extract embedded interception.dll into %AppData%\ThumbBar\driver\
                EnsureEmbeddedResourceExtracted("ThumbBar.Driver.interception.dll", cachedDll);

                bool loaded = false;
                if (File.Exists(cachedDll))
                    loaded = NativeLibrary.TryLoad(cachedDll, out _dllHandle);
                if (!loaded && File.Exists(localDll))
                    loaded = NativeLibrary.TryLoad(localDll, out _dllHandle);
                if (!loaded)
                    loaded = NativeLibrary.TryLoad("interception.dll", out _dllHandle);

                if (!loaded || _dllHandle == IntPtr.Zero)
                {
                    StatusMessage = "无法加载内置 interception.dll（请检查杀毒软件是否拦截）";
                    return false;
                }
            }

            var createPtr = NativeLibrary.GetExport(_dllHandle, "interception_create_context");
            var destroyPtr = NativeLibrary.GetExport(_dllHandle, "interception_destroy_context");
            var sendPtr = NativeLibrary.GetExport(_dllHandle, "interception_send");

            var create = Marshal.GetDelegateForFunctionPointer<CreateContextDelegate>(createPtr);
            _destroyContext = Marshal.GetDelegateForFunctionPointer<DestroyContextDelegate>(destroyPtr);
            _send = Marshal.GetDelegateForFunctionPointer<SendDelegate>(sendPtr);

            _context = create();
            if (_context == IntPtr.Zero)
            {
                StatusMessage = "内置 DLL 已就绪，内核驱动尚未安装（点击下方「⚡ 一键安装驱动」并重启电脑即可启用）";
                return false;
            }

            // Scan ALL keyboard slots 1..10 and classify Hardware IDs (USB HID / RDP TS_KBD / ACPI)
            RefreshDetectedSlotsUnsafe();
            ApplyPreferredSlotUnsafe(_preferredSlot);
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Interception 初始化失败: {ex.Message}";
            return false;
        }
    }

    public void Reinitialize()
    {
        lock (_sync)
        {
            DisposeContextOnlyUnsafe();
            TryInitializeUnsafe();
        }
    }

    private void DisposeContextOnlyUnsafe()
    {
        if (_context != IntPtr.Zero && _destroyContext != null)
        {
            try { _destroyContext(_context); } catch { }
            _context = IntPtr.Zero;
        }
    }

    public void RefreshDetectedSlots()
    {
        lock (_sync)
        {
            RefreshDetectedSlotsUnsafe();
        }
    }

    private void RefreshDetectedSlotsUnsafe()
    {
        _detectedSlots.Clear();
        if (_context == IntPtr.Zero || _dllHandle == IntPtr.Zero) return;

        if (NativeLibrary.TryGetExport(_dllHandle, "interception_get_hardware_id", out var hwPtr))
        {
            var getHwId = Marshal.GetDelegateForFunctionPointer<GetHardwareIdDelegate>(hwPtr);
            bool isRdp = Win32.IsRemoteSession();
            IntPtr buf = Marshal.AllocHGlobal(1024);
            try
            {
                for (int dev = 1; dev <= 10; dev++)
                {
                    uint bytes = getHwId(_context, dev, buf, 1024);
                    if (bytes == 0) continue;

                    byte[] raw = new byte[bytes];
                    Marshal.Copy(buf, raw, 0, (int)bytes);
                    string hwid = System.Text.Encoding.Unicode.GetString(raw).Replace('\0', ' ').Trim();
                    string upper = hwid.ToUpperInvariant();

                    // Session-aware priority:
                    // - In RDP sessions, Windows routes Doubao IME shortcuts via the active session's TS_INPT\TS_KBD slot
                    //   (whose slot number increments across Phone <-> Tablet reconnects, e.g. #3 -> #9 -> #10!).
                    // - Locally (e.g. Type-C direct display), genuine physical USB/HID keyboard is #1 priority.
                    int priority;
                    string tag;
                    if (upper.Contains("TS_INPT") || upper.Contains("TS_KBD"))
                    {
                        priority = isRdp ? 100 : 25;
                        tag = isRdp ? "远程桌面虚拟键盘 (RDP) [推荐]" : "远程桌面虚拟键盘 (RDP)";
                    }
                    else if (upper.Contains("HID_DEVICE_SYSTEM_KEYBOARD") || upper.Contains("HID\\VID_"))
                    {
                        priority = isRdp ? 85 : 100;
                        tag = isRdp ? "物理 USB/HID 键盘" : "物理 USB/HID 键盘 [推荐]";
                    }
                    else if (upper.Contains("HID\\"))
                    {
                        priority = 75;
                        tag = "HID 键盘设备";
                    }
                    else if (upper.Contains("PNP0303") || upper.Contains("PS2"))
                    {
                        priority = 60;
                        tag = "PS/2 标准键盘";
                    }
                    else if (upper.Contains("ACPI\\"))
                    {
                        priority = 40;
                        tag = "内置 ACPI 键盘";
                    }
                    else
                    {
                        priority = 15;
                        tag = "其他键盘设备";
                    }

                    string shortHw = hwid.Length > 34 ? hwid[..34] + "..." : hwid;
                    _detectedSlots.Add(new InterceptionSlotInfo(dev, hwid, $"槽位 #{dev} · {tag} ({shortHw})", priority));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        _detectedSlots.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        var summary = string.Join(" ; ", _detectedSlots.Select(s => $"#{s.Slot}(P{s.Priority}):{s.HardwareId}"));
        DebugLogger.Info("HID", $"DetectedSlots[{_detectedSlots.Count}] (IsRdp={Win32.IsRemoteSession()}): {summary}");
    }

    public void ApplyPreferredSlot(int preferredSlot)
    {
        lock (_sync)
        {
            ApplyPreferredSlotUnsafe(preferredSlot);
        }
    }

    private void ApplyPreferredSlotUnsafe(int preferredSlot)
    {
        _preferredSlot = Math.Clamp(preferredSlot, 0, 10);
        if (!IsAvailable) return;

        if (_preferredSlot >= 1 && _preferredSlot <= 10)
        {
            _keyboardDevice = _preferredSlot;
            var match = _detectedSlots.FirstOrDefault(s => s.Slot == _preferredSlot);
            StatusMessage = $"驱动级 HID 已就绪（手动绑定：{match?.FriendlyLabel ?? $"槽位 #{_preferredSlot}"}）";
        }
        else if (_detectedSlots.Count > 0)
        {
            var best = _detectedSlots[0];
            _keyboardDevice = best.Slot;
            StatusMessage = $"驱动级 HID 已就绪（自动优选：{best.FriendlyLabel}）";
        }
        else
        {
            _keyboardDevice = 1;
            StatusMessage = "驱动级 HID 已就绪（未枚举到键盘 ID，默认槽位 #1）";
        }
        DebugLogger.Info("HID", $"ApplyPreferredSlot(pref={_preferredSlot}) -> ActiveSlot=#{_keyboardDevice} | {StatusMessage}");
    }

    public void SendKeyDown(ushort vk) => SendStroke(vk, keyUp: false);
    public void SendKeyUp(ushort vk) => SendStroke(vk, keyUp: true);

    private void SendStroke(ushort vk, bool keyUp)
    {
        uint scanEx = Win32.MapVirtualKey(vk, Win32.MAPVK_VK_TO_VSC_EX);
        ushort scan = (ushort)(scanEx & 0xFF);
        bool isExtended = ((scanEx & 0xFF00) == 0xE000) || InputKeyInfo.IsExtendedKey(vk);

        ushort state = keyUp ? INTERCEPTION_KEY_UP : INTERCEPTION_KEY_DOWN;
        if (isExtended) state |= INTERCEPTION_KEY_E0;

        var stroke = new InterceptionKeyStroke
        {
            code = scan,
            state = state,
            information = 0
        };

        bool fallbackToSendInput = false;
        int sent = 0;
        int usedSlot = _keyboardDevice;
        bool didReinit = false;
        lock (_sync)
        {
            if (!IsAvailable || _send == null)
            {
                fallbackToSendInput = true;
            }
            else
            {
                usedSlot = _keyboardDevice;
                sent = _send(_context, _keyboardDevice, ref stroke, 1);

                // If injection returns 0 (e.g. stale handle after RDP/session switch),
                // re-create Interception context once and retry active + fallback slots!
                if (sent == 0)
                {
                    didReinit = true;
                    DebugLogger.Warn("HID", $"interception_send returned 0 on slot #{_keyboardDevice} (vk=0x{vk:X2}, scan=0x{scan:X2}, up={keyUp}); reinitializing...");
                    DisposeContextOnlyUnsafe();
                    if (TryInitializeUnsafe() && _send != null)
                    {
                        usedSlot = _keyboardDevice;
                        sent = _send(_context, _keyboardDevice, ref stroke, 1);
                    }
                }

                if (sent == 0 && IsAvailable && _send != null && _detectedSlots.Count > 1)
                {
                    foreach (var alt in _detectedSlots)
                    {
                        if (alt.Slot == _keyboardDevice) continue;
                        if (_send(_context, alt.Slot, ref stroke, 1) > 0)
                        {
                            _keyboardDevice = alt.Slot;
                            usedSlot = alt.Slot;
                            StatusMessage = $"驱动级 HID 已就绪（自动切换至：{alt.FriendlyLabel}）";
                            DebugLogger.Warn("HID", $"Auto-switched slot to #{alt.Slot} ({alt.HardwareId})");
                            sent = 1;
                            break;
                        }
                    }
                }

                if (sent == 0) fallbackToSendInput = true;
            }
        }

        if (fallbackToSendInput)
        {
            DebugLogger.Warn("HID", $"Fallback to SendInput for vk=0x{vk:X2} ({InputKeyInfo.GetKeyDisplayName(vk)}) up={keyUp} (reinit={didReinit})");
            if (keyUp) _mouseFallback.SendKeyUp(vk);
            else _mouseFallback.SendKeyDown(vk);
        }
        else if (!keyUp)
        {
            DebugLogger.Info("KEY", $"HID Down vk=0x{vk:X2}({InputKeyInfo.GetKeyDisplayName(vk)}) scan=0x{scan:X2} e0={isExtended} slot=#{usedSlot} sent={sent} reinit={didReinit}");
        }
    }

    public void SendMouseClick(MouseButtonAction action) => _mouseFallback.SendMouseClick(action);

    public void Dispose()
    {
        lock (_sync)
        {
            DisposeContextOnlyUnsafe();
            if (_dllHandle != IntPtr.Zero)
            {
                try { NativeLibrary.Free(_dllHandle); } catch { }
                _dllHandle = IntPtr.Zero;
            }
        }
    }
}

public sealed class InputEngine : IDisposable
{
    private readonly ScanCodeSendInputBackend _sendInputBackend = new();
    private readonly InterceptionHidBackend _interceptionBackend = new();
    private readonly HashSet<ushort> _lockedModifiers = new();
    private readonly object _lock = new();

    public InputBackendMode PreferredMode { get; set; } = InputBackendMode.HardwareScanCodeSendInput;
    public bool IsInterceptionAvailable => _interceptionBackend.IsAvailable;
    public string InterceptionStatus => _interceptionBackend.StatusMessage;
    public IReadOnlyList<InterceptionSlotInfo> InterceptionSlots => _interceptionBackend.DetectedSlots;

    public void SetPreferredInterceptionSlot(int slot)
    {
        _interceptionBackend.RefreshDetectedSlots();
        _interceptionBackend.ApplyPreferredSlot(slot);
    }

    public void RefreshInterceptionAfterSessionChange(int preferredSlot)
    {
        if (PreferredMode != InputBackendMode.InterceptionHidDriver) return;
        _interceptionBackend.Reinitialize();
        _interceptionBackend.ApplyPreferredSlot(preferredSlot);
    }

    public event Action<ushort, bool>? ModifierLockChanged;

    private IInputBackend ActiveBackend =>
        PreferredMode == InputBackendMode.InterceptionHidDriver && _interceptionBackend.IsAvailable
            ? _interceptionBackend
            : _sendInputBackend;

    public bool IsModifierLocked(ushort vk)
    {
        lock (_lock) return _lockedModifiers.Contains(vk);
    }

    public void SetModifierLock(ushort vk, bool locked)
    {
        bool changed = false;
        lock (_lock)
        {
            if (locked)
            {
                if (_lockedModifiers.Add(vk))
                {
                    ActiveBackend.SendKeyDown(vk);
                    changed = true;
                }
            }
            else
            {
                if (_lockedModifiers.Remove(vk))
                {
                    ActiveBackend.SendKeyUp(vk);
                    changed = true;
                }
            }
        }
        if (changed) ModifierLockChanged?.Invoke(vk, locked);
    }

    public void ToggleModifierLock(ushort vk)
    {
        bool isLocked = IsModifierLocked(vk);
        SetModifierLock(vk, !isLocked);
    }

    public void ReleaseAllLockedModifiers()
    {
        List<ushort> toRelease;
        lock (_lock)
        {
            toRelease = _lockedModifiers.ToList();
            _lockedModifiers.Clear();
        }
        foreach (var vk in toRelease)
        {
            ActiveBackend.SendKeyUp(vk);
            ModifierLockChanged?.Invoke(vk, false);
        }
    }

    public void SendSingleKeyTap(ushort vk, int holdMs = 25)
    {
        var backend = ActiveBackend;
        DebugLogger.Info("KEY", $"Tap {InputKeyInfo.GetKeyDisplayName(vk)}(0x{vk:X2}) hold={holdMs}ms backend={backend.Name} fg={Win32.GetProcessNameFromHwnd(Win32.GetForegroundWindow())}");
        Task.Run(() =>
        {
            backend.SendKeyDown(vk);
            if (holdMs > 0) Thread.Sleep(holdMs);
            backend.SendKeyUp(vk);
        });
    }

    public void SendKeyDownImmediate(ushort vk) => ActiveBackend.SendKeyDown(vk);
    public void SendKeyUpImmediate(ushort vk) => ActiveBackend.SendKeyUp(vk);

    /// <summary>
    /// Sends a full shortcut combination with proper modifier ordering and safe Win-key release.
    /// Respects any currently sticky-locked modifiers so they stay held down.
    /// </summary>
    public Task SendShortcutAsync(IReadOnlyList<ushort> keys, int holdMs = 40)
    {
        if (keys == null || keys.Count == 0) return Task.CompletedTask;

        var backend = ActiveBackend;
        DebugLogger.Info("KEY", $"Shortcut [{InputKeyInfo.FormatCombo(keys)}] hold={holdMs}ms backend={backend.Name} fg={Win32.GetProcessNameFromHwnd(Win32.GetForegroundWindow())}");
        return Task.Run(() =>
        {
            // Order: non-Win modifiers first (Ctrl, Shift, Alt), then Win modifiers, then normal keys.
            // This prevents LWin from popping the Start Menu when combined with LAlt (e.g. Doubao voice).
            var nonWinMods = new List<ushort>();
            var winMods = new List<ushort>();
            var normalKeys = new List<ushort>();

            foreach (var k in keys)
            {
                if (k == InputKeyInfo.VK_LWIN || k == InputKeyInfo.VK_RWIN)
                    winMods.Add(k);
                else if (InputKeyInfo.IsModifierKey(k))
                    nonWinMods.Add(k);
                else
                    normalKeys.Add(k);
            }

            var orderedDown = new List<ushort>();
            orderedDown.AddRange(nonWinMods);
            orderedDown.AddRange(winMods);
            orderedDown.AddRange(normalKeys);

            var pressedByUs = new List<ushort>();
            foreach (var vk in orderedDown)
            {
                if (!IsModifierLocked(vk))
                {
                    backend.SendKeyDown(vk);
                    pressedByUs.Add(vk);
                    if (orderedDown.Count > 1) Thread.Sleep(12);
                }
            }

            Thread.Sleep(Math.Max(15, holdMs));

            // Release in reverse order so Win key releases BEFORE Alt/Ctrl/Shift
            for (int i = pressedByUs.Count - 1; i >= 0; i--)
            {
                backend.SendKeyUp(pressedByUs[i]);
                if (i > 0) Thread.Sleep(12);
            }
        });
    }

    public void SendMouseClick(MouseButtonAction action)
    {
        if (action == MouseButtonAction.None) return;
        ActiveBackend.SendMouseClick(action);
    }

    public void Dispose()
    {
        ReleaseAllLockedModifiers();
        _sendInputBackend.Dispose();
        _interceptionBackend.Dispose();
    }
}

public static class InputKeyInfo
{
    public const ushort VK_BACK = 0x08;
    public const ushort VK_TAB = 0x09;
    public const ushort VK_RETURN = 0x0D;
    public const ushort VK_SHIFT = 0x10;
    public const ushort VK_CONTROL = 0x11;
    public const ushort VK_MENU = 0x12;
    public const ushort VK_ESCAPE = 0x1B;
    public const ushort VK_SPACE = 0x20;
    public const ushort VK_PRIOR = 0x21; // PageUp
    public const ushort VK_NEXT = 0x22;  // PageDown
    public const ushort VK_END = 0x23;
    public const ushort VK_HOME = 0x24;
    public const ushort VK_LEFT = 0x25;
    public const ushort VK_UP = 0x26;
    public const ushort VK_RIGHT = 0x27;
    public const ushort VK_DOWN = 0x28;
    public const ushort VK_SNAPSHOT = 0x2C;
    public const ushort VK_INSERT = 0x2D;
    public const ushort VK_DELETE = 0x2E;
    public const ushort VK_LWIN = 0x5B;
    public const ushort VK_RWIN = 0x5C;
    public const ushort VK_LSHIFT = 0xA0;
    public const ushort VK_RSHIFT = 0xA1;
    public const ushort VK_LCONTROL = 0xA2;
    public const ushort VK_RCONTROL = 0xA3;
    public const ushort VK_LMENU = 0xA4;
    public const ushort VK_RMENU = 0xA5;
    public const ushort VK_VOLUME_MUTE = 0xAD;
    public const ushort VK_VOLUME_DOWN = 0xAE;
    public const ushort VK_VOLUME_UP = 0xAF;
    public const ushort VK_MEDIA_NEXT_TRACK = 0xB0;
    public const ushort VK_MEDIA_PREV_TRACK = 0xB1;
    public const ushort VK_MEDIA_PLAY_PAUSE = 0xB3;

    public static bool IsModifierKey(ushort vk) => vk is
        VK_SHIFT or VK_LSHIFT or VK_RSHIFT or
        VK_CONTROL or VK_LCONTROL or VK_RCONTROL or
        VK_MENU or VK_LMENU or VK_RMENU or
        VK_LWIN or VK_RWIN;

    public static bool IsExtendedKey(ushort vk) => vk is
        VK_RCONTROL or VK_RMENU or VK_LWIN or VK_RWIN or
        VK_INSERT or VK_DELETE or VK_HOME or VK_END or
        VK_PRIOR or VK_NEXT or VK_LEFT or VK_UP or VK_RIGHT or VK_DOWN or
        VK_SNAPSHOT or 0x90 or 0x6F; // NumLock, Divide

    public static string GetKeyDisplayName(ushort vk)
    {
        return vk switch
        {
            VK_BACK => "Backspace",
            VK_TAB => "Tab",
            VK_RETURN => "Enter",
            VK_ESCAPE => "Esc",
            VK_SPACE => "Space",
            VK_PRIOR => "PgUp",
            VK_NEXT => "PgDn",
            VK_END => "End",
            VK_HOME => "Home",
            VK_LEFT => "←",
            VK_UP => "↑",
            VK_RIGHT => "→",
            VK_DOWN => "↓",
            VK_INSERT => "Ins",
            VK_DELETE => "Del",
            VK_SNAPSHOT => "PrtSc",
            VK_LWIN => "LWin",
            VK_RWIN => "RWin",
            VK_SHIFT => "Shift",
            VK_LSHIFT => "LShift",
            VK_RSHIFT => "RShift",
            VK_CONTROL => "Ctrl",
            VK_LCONTROL => "LCtrl",
            VK_RCONTROL => "RCtrl",
            VK_MENU => "Alt",
            VK_LMENU => "LAlt",
            VK_RMENU => "RAlt",
            VK_VOLUME_MUTE => "静音",
            VK_VOLUME_DOWN => "音量-",
            VK_VOLUME_UP => "音量+",
            VK_MEDIA_PLAY_PAUSE => "播放/暂停",
            VK_MEDIA_NEXT_TRACK => "下一曲",
            VK_MEDIA_PREV_TRACK => "上一曲",
            >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
            >= 0x30 and <= 0x39 => ((char)vk).ToString(),
            >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            0xBA => ";",
            0xBB => "=",
            0xBC => ",",
            0xBD => "-",
            0xBE => ".",
            0xBF => "/",
            0xC0 => "`",
            0xDB => "[",
            0xDC => "\\",
            0xDD => "]",
            0xDE => "'",
            _ => $"0x{vk:X2}"
        };
    }

    public static string FormatCombo(IReadOnlyList<ushort> keys)
    {
        if (keys == null || keys.Count == 0) return Services.Loc.T("未设置", "Not Set");
        return string.Join(" + ", keys.Select(GetKeyDisplayName));
    }

    /// <summary>
    /// Produces clean, compact button display labels like "Win+V", "Ctrl+S", "RAlt+Space".
    /// </summary>
    public static string FormatShortLabel(IReadOnlyList<ushort> keys)
    {
        if (keys == null || keys.Count == 0) return "";
        return string.Join("+", keys.Select(vk => vk switch
        {
            VK_LWIN or VK_RWIN => "Win",
            VK_LCONTROL or VK_CONTROL => "Ctrl",
            VK_RCONTROL => "RCtrl",
            VK_LSHIFT or VK_SHIFT => "Shift",
            VK_RSHIFT => "RShift",
            VK_LMENU or VK_MENU => "Alt",
            VK_RMENU => "RAlt",
            VK_BACK => "Back",
            VK_DELETE => "Del",
            VK_RETURN => "Enter",
            VK_ESCAPE => "Esc",
            VK_SPACE => "Space",
            _ => GetKeyDisplayName(vk)
        }));
    }
}
