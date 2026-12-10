using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows;
using ThumbBar.Native;
using ThumbBar.Services;
using ThumbBar.Views;
using Forms = System.Windows.Forms;

namespace ThumbBar;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private ConfigService? _configService;
    private SceneResolver? _sceneResolver;
    private InputEngine? _inputEngine;
    private DisplayManager? _displayManager;
    private ForegroundWatcher? _foregroundWatcher;
    private ThemeService? _themeService;
    private FloatingBarWindow? _floatingBar;
    private SettingsWindow? _settingsWindow;
    private Forms.NotifyIcon? _trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Lock PerMonitorV2 BEFORE any WPF/WinForms handle or NotifyIcon is initialized!
        Win32.EnablePerMonitorV2Dpi();
        try { Forms.Application.SetHighDpiMode(Forms.HighDpiMode.PerMonitorV2); } catch { }

        base.OnStartup(e);
        DebugLogger.Initialize();
        int renderTier = System.Windows.Media.RenderCapability.Tier >> 16;
        DebugLogger.Info("ENV", $"RenderTier={renderTier} (0=SW/RDP,1=Partial,2=FullHW) | IsRdp={Win32.IsRemoteSession()} | IsAdmin={Win32.IsRunningAsAdministrator()}");

        DispatcherUnhandledException += (_, exArgs) =>
        {
            LogCrash(exArgs.Exception);
            System.Windows.MessageBox.Show(
                Loc.T(
                    $"ThumbBar 遇到未处理异常：\n{exArgs.Exception.Message}\n\n详情已保存到 %AppData%\\ThumbBar\\crash.log",
                    $"ThumbBar encountered an unexpected error:\n{exArgs.Exception.Message}\n\nDetails logged to %AppData%\\ThumbBar\\crash.log"),
                "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Error);
            exArgs.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, exArgs) =>
        {
            if (exArgs.ExceptionObject is Exception ex) LogCrash(ex);
        };

        _singleInstanceMutex = new Mutex(true, "ThumbBar_SingleInstance_Mutex_v1", out bool isNew);
        if (!isNew)
        {
            System.Windows.MessageBox.Show(
                Loc.T("ThumbBar 已在后台运行，请在系统托盘或屏幕边缘查看。", "ThumbBar is already running in the background. Check the system tray or screen edge."),
                "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _configService = new ConfigService();
        _configService.Load();
        Loc.SetMode(_configService.Config.LanguageMode);

        _sceneResolver = new SceneResolver();
        _inputEngine = new InputEngine { PreferredMode = _configService.Config.InputBackend };
        _inputEngine.SetPreferredInterceptionSlot(_configService.Config.PreferredInterceptionSlot);
        DebugLogger.Info("CFG", $"Backend={_configService.Config.InputBackend} | PreferredSlot={_configService.Config.PreferredInterceptionSlot} | InterceptionAvail={_inputEngine.IsInterceptionAvailable} | Status={_inputEngine.InterceptionStatus}");
        _displayManager = new DisplayManager();
        _displayManager.SessionChanged += () =>
        {
            int slot = _configService?.Config.PreferredInterceptionSlot ?? 0;
            DebugLogger.Info("SESS", $"SessionChanged -> IsRdp={Win32.IsRemoteSession()} | RenderTier={System.Windows.Media.RenderCapability.Tier >> 16} | PreferredSlot={slot}");
            System.Threading.Tasks.Task.Run(async () =>
            {
                _inputEngine?.RefreshInterceptionAfterSessionChange(slot);
                // Re-scan once more after Windows finishes settling RDP/USB keyboard slots
                await System.Threading.Tasks.Task.Delay(900);
                _inputEngine?.RefreshInterceptionAfterSessionChange(slot);
            });
        };
        _foregroundWatcher = new ForegroundWatcher();
        _themeService = new ThemeService();

        _floatingBar = new FloatingBarWindow(
            _configService,
            _sceneResolver,
            _inputEngine,
            _displayManager,
            _themeService);

        _floatingBar.OpenSettingsRequested += ShowSettingsWindow;
        _floatingBar.OpenCalibrationRequested += ShowCalibrationWizard;
        _floatingBar.ExitRequested += ExitApplication;

        _foregroundWatcher.ForegroundAppChanged += (proc, _) => _floatingBar.OnForegroundProcessChanged(proc);
        _foregroundWatcher.Start();

        SetupTrayIcon();

        _floatingBar.RefreshAll();
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Text = Loc.T("ThumbBar — 触屏侧边圆弧快捷键", "ThumbBar — Radial Touch Shortcut Bar"),
            Icon = LoadEmbeddedAppIcon(),
            Visible = true
        };

        // Use our gorgeous frosted-glass WPF popup menu on right-click instead of the ugly WinForms ContextMenuStrip!
        _trayIcon.MouseUp += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Right)
            {
                Dispatcher.BeginInvoke(ShowGlassTrayMenu);
            }
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(ShowSettingsWindow);
    }

    private void ShowGlassTrayMenu()
    {
        if (_themeService == null || _displayManager == null || _floatingBar == null) return;
        var items = new List<GlassMenuItemSpec>
        {
            new(Loc.T("打开 ThumbBar 设置", "Open ThumbBar Settings"), "settings", ShowSettingsWindow),
            new(Loc.T("拇指舒适区一笔画校准", "1-Stroke Thumb Calibration"), "calibrate", ShowCalibrationWizard),
            new(_floatingBar.IsAutoCollapseEnabled
                    ? Loc.T("关闭自动收起（改为常驻侧边）", "Disable Auto-Collapse (Stay Docked)")
                    : Loc.T("开启自动收起模式（贴边小条）", "Enable Auto-Collapse Mode"),
                _floatingBar.IsAutoCollapseEnabled ? "unlock" : "lock", () => _floatingBar.ToggleAutoCollapseMode()),
            new(_floatingBar.IsHalfHidden
                    ? Loc.T("展开悬浮条", "Expand Floating Bar")
                    : Loc.T("贴边半隐藏", "Snap-Hide to Edge"),
                "dockhide", () => _floatingBar.ToggleHalfHide()),
            new(Loc.T("释放所有锁定修饰键", "Release Locked Modifiers"), "unlock", () => _inputEngine?.ReleaseAllLockedModifiers()),
            new("", null, null, IsSeparator: true),
            new(Loc.T("退出 ThumbBar", "Exit ThumbBar"), "exit", ExitApplication, IsDanger: true)
        };
        GlassMenuWindow.ShowAtCursor(_themeService.Current, _displayManager, items);
    }

    private static Icon LoadEmbeddedAppIcon()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("ThumbBar.Assets.ThumbBar.ico");
            if (stream != null)
            {
                return new Icon(stream, 32, 32);
            }
        }
        catch { }
        return SystemIcons.Application;
    }

    private void ShowSettingsWindow()
    {
        if (_configService == null || _sceneResolver == null || _inputEngine == null ||
            _displayManager == null || _foregroundWatcher == null || _floatingBar == null)
            return;

        if (_settingsWindow != null && _settingsWindow.IsLoaded)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _configService,
            _sceneResolver,
            _inputEngine,
            _displayManager,
            _foregroundWatcher,
            _floatingBar);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ShowCalibrationWizard()
    {
        if (_floatingBar == null || _configService == null) return;
        var mon = _floatingBar.CurrentMonitor;
        var sp = _floatingBar.CurrentScreenProfile;
        if (mon == null || sp == null) return;

        var cal = new CalibrationWindow(mon, sp);
        cal.ShowDialog();
        if (cal.Saved)
        {
            sp.DockEdge = cal.ResultEdge;
            if (cal.SaveAsPortraitOverride)
            {
                sp.PortraitSizingOverride = cal.ResultSizing;
                sp.PortraitVerticalRatioOverride = cal.ResultVerticalRatio;
            }
            else
            {
                sp.Sizing = cal.ResultSizing;
                sp.VerticalRatio = cal.ResultVerticalRatio;
            }
            _configService.Save();
        }
    }

    private void ExitApplication()
    {
        _inputEngine?.ReleaseAllLockedModifiers();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        _floatingBar?.Close();
        _settingsWindow?.Close();
        ModifierHoldHudWindow.CloseIfCreated();
        _foregroundWatcher?.Dispose();
        _displayManager?.Dispose();
        _themeService?.Dispose();
        _inputEngine?.Dispose();
        _singleInstanceMutex?.Dispose();
        DebugLogger.FlushAndShutdown();
        Shutdown();
    }

    private static void LogCrash(Exception ex)
    {
        DebugLogger.Error("CRASH", "Unhandled exception", ex);
        try
        {
            var dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ThumbBar");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(dir, "crash.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\n{ex}\n\n");
        }
        catch { }
    }
}
