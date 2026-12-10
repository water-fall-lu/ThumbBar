using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;

namespace ThumbBar.Services;

/// <summary>
/// Lightweight, non-blocking diagnostic logger that writes directly into the same directory
/// as ThumbBar.exe (thumbbar-debug.log) so issues like RDP HID slots, touch hooks, and
/// animation frame timings can be inspected directly without guessing.
/// </summary>
public static class DebugLogger
{
    private const long MaxLogBytes = 2 * 1024 * 1024; // 2 MB auto-trim
    private static readonly ConcurrentQueue<string> Queue = new();
    private static readonly AutoResetEvent Signal = new(false);
    private static readonly object InitLock = new();

    private static string _logPath = string.Empty;
    private static bool _initialized;
    private static volatile bool _shutdown;

    public static string LogFilePath => _logPath;

    public static void Initialize()
    {
        lock (InitLock)
        {
            if (_initialized) return;
            _initialized = true;

            _logPath = ResolveWritableLogPath();

            // Rotate if oversized
            try
            {
                if (File.Exists(_logPath) && new FileInfo(_logPath).Length > MaxLogBytes)
                {
                    string oldPath = _logPath + ".old";
                    if (File.Exists(oldPath)) File.Delete(oldPath);
                    File.Move(_logPath, oldPath);
                }
            }
            catch { }

            var writerThread = new Thread(WriterLoop)
            {
                IsBackground = true,
                Name = "ThumbBarDebugLogger",
                Priority = ThreadPriority.BelowNormal
            };
            writerThread.Start();

            Info("BOOT", $"================ ThumbBar Session Start ({DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}) ================");
            Info("BOOT", $"Exe={Environment.ProcessPath ?? AppContext.BaseDirectory} | Log={_logPath} | OS={Environment.OSVersion}");
        }
    }

    private static string ResolveWritableLogPath()
    {
        // Primary: exact folder where ThumbBar.exe lives (requested by user for easy inspection)
        string? exeDir = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(Environment.ProcessPath))
                exeDir = Path.GetDirectoryName(Environment.ProcessPath);
        }
        catch { }

        exeDir ??= AppContext.BaseDirectory;
        string primary = Path.Combine(exeDir, "thumbbar-debug.log");
        try
        {
            File.AppendAllText(primary, "", Encoding.UTF8);
            return primary;
        }
        catch
        {
            string fallbackDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ThumbBar");
            Directory.CreateDirectory(fallbackDir);
            return Path.Combine(fallbackDir, "thumbbar-debug.log");
        }
    }

    public static void Info(string category, string message) => Enqueue("INFO", category, message);
    public static void Warn(string category, string message) => Enqueue("WARN", category, message);
    public static void Error(string category, string message, Exception? ex = null)
    {
        string text = ex == null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}";
        Enqueue("ERR ", category, text);
    }

    private static void Enqueue(string level, string category, string message)
    {
        if (!_initialized) Initialize();
        string line = $"{DateTime.Now:HH:mm:ss.fff} [{level}] [{category,-6}] {message}";
        Queue.Enqueue(line);
        Signal.Set();
    }

    public static void FlushAndShutdown()
    {
        Info("BOOT", "================ ThumbBar Session Exit ================");
        _shutdown = true;
        Signal.Set();
        Thread.Sleep(40);
        DrainToFile();
    }

    private static void WriterLoop()
    {
        while (!_shutdown)
        {
            Signal.WaitOne(250);
            DrainToFile();
        }
        DrainToFile();
    }

    private static void DrainToFile()
    {
        if (Queue.IsEmpty || string.IsNullOrEmpty(_logPath)) return;
        var sb = new StringBuilder();
        while (Queue.TryDequeue(out var line))
        {
            sb.AppendLine(line);
        }
        if (sb.Length == 0) return;

        try
        {
            File.AppendAllText(_logPath, sb.ToString(), Encoding.UTF8);
        }
        catch { }
    }
}
