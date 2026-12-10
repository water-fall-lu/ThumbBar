using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using ThumbBar.Native;

namespace ThumbBar.Models;

public enum ActionKind
{
    Shortcut,           // Single tap sends key combo
    AutoRepeatKey,      // Tap once; hold repeats continuously (e.g. Backspace, Delete)
    ModifierHoldLock,   // Tap once; hold fills progress ring to lock modifier pressed until tapped again
    DirectionTrackball, // Press and drag in 4 directions; speed scales with drag distance
    MouseClick          // Simulated right-click or middle-click
}

public enum SceneEntryKind
{
    Action,
    Folder,
    SceneReference
}

public enum SceneKind
{
    GlobalDefault,
    AppSpecific,
    SharedTemplate
}

public enum DockEdge
{
    Right,
    Left
}

public enum ThemeMode
{
    Auto,
    Light,
    Dark
}

public enum LanguageMode
{
    Auto,
    Chinese,
    English
}

public sealed class ActionItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Label { get; set; } = "按键";
    public string Icon { get; set; } = "⌨";
    public ActionKind Kind { get; set; } = ActionKind.Shortcut;

    /// <summary>Virtual key codes in order (e.g. [VK_LCONTROL, 'C']).</summary>
    public List<ushort> Keys { get; set; } = new();

    public MouseButtonAction MouseAction { get; set; } = MouseButtonAction.None;

    /// <summary>Auto-repeat delay before continuous firing (ms).</summary>
    public int RepeatInitialDelayMs { get; set; } = 320;

    /// <summary>Auto-repeat interval while held (ms).</summary>
    public int RepeatIntervalMs { get; set; } = 55;

    /// <summary>Hold duration to lock a sticky modifier key (ms).</summary>
    public int HoldLockDurationMs { get; set; } = 1200;

    /// <summary>Combo key hold duration (ms) for reliable IME/app detection.</summary>
    public int ComboHoldMs { get; set; } = 40;

    /// <summary>Trackball sensitivity multiplier (0.5 - 2.0).</summary>
    public double TrackballSensitivity { get; set; } = 1.0;

    public ActionItem Clone(bool newId = true) => new()
    {
        Id = newId ? Guid.NewGuid().ToString("N")[..8] : Id,
        Label = Label,
        Icon = Icon,
        Kind = Kind,
        Keys = new List<ushort>(Keys),
        MouseAction = MouseAction,
        RepeatInitialDelayMs = RepeatInitialDelayMs,
        RepeatIntervalMs = RepeatIntervalMs,
        HoldLockDurationMs = HoldLockDurationMs,
        ComboHoldMs = ComboHoldMs,
        TrackballSensitivity = TrackballSensitivity
    };
}

public sealed class SceneEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public SceneEntryKind Kind { get; set; } = SceneEntryKind.Action;

    // Used when Kind == Action
    public ActionItem? Action { get; set; }

    // Used when Kind == Folder (Arc Group)
    public string FolderName { get; set; } = "分组";
    public string FolderIcon { get; set; } = "❖";
    public List<ActionItem> FolderItems { get; set; } = new();

    // Used when Kind == SceneReference (Synced Reference Block)
    public string? ReferencedSceneId { get; set; }

    public SceneEntry Clone(bool newId = true) => new()
    {
        Id = newId ? Guid.NewGuid().ToString("N")[..8] : Id,
        Kind = Kind,
        Action = Action?.Clone(newId),
        FolderName = FolderName,
        FolderIcon = FolderIcon,
        FolderItems = FolderItems.Select(x => x.Clone(newId)).ToList(),
        ReferencedSceneId = ReferencedSceneId
    };
}

public sealed class SceneProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "新场景";
    public SceneKind Kind { get; set; } = SceneKind.AppSpecific;

    /// <summary>Executable names (case-insensitive), e.g. ["EXCEL.EXE", "et.exe"].</summary>
    public List<string> ProcessNames { get; set; } = new();

    /// <summary>Ordered outer-bar entries (Actions, Arc Folders, or Synced Scene References).</summary>
    public List<SceneEntry> Entries { get; set; } = new();

    public SceneProfile Clone(string newName, SceneKind kind) => new()
    {
        Id = Guid.NewGuid().ToString("N")[..8],
        Name = newName,
        Kind = kind,
        ProcessNames = kind == SceneKind.AppSpecific ? new List<string>(ProcessNames) : new List<string>(),
        Entries = Entries.Select(e => e.Clone(newId: true)).ToList()
    };
}

/// <summary>
/// Ergonomic sizing & arc parameters (all in WPF DIP units; scaled cleanly across DPIs).
/// </summary>
public sealed class SizingProfile
{
    /// <summary>Diameter of outer-bar buttons (DIP).</summary>
    public double ButtonSize { get; set; } = 46;

    /// <summary>Diameter of buttons inside the radial arc (DIP) — compact to fit 5 items cleanly per page.</summary>
    public double ArcButtonSize { get; set; } = 38;

    /// <summary>Arc radius from virtual thumb pivot to arc buttons (DIP).</summary>
    public double ArcRadius { get; set; } = 168;

    /// <summary>
    /// Start angle (head of arc = 0 deg where the folder/close orb sits).
    /// </summary>
    public double ArcStartAngleDeg { get; set; } = 0;

    /// <summary>
    /// Visible sweep angle of the ergonomic thumb arc (degrees).
    /// Fits 5 compact buttons across ~76°-78° right next to the Close head.
    /// </summary>
    public double ArcSweepAngleDeg { get; set; } = 78;

    /// <summary>Angular step between adjacent arc items (degrees).</summary>
    public double ArcItemStepDeg { get; set; } = 15;

    /// <summary>Surface opacity (0.45 - 1.0).</summary>
    public double SurfaceOpacity { get; set; } = 0.88;

    /// <summary>Gap from screen edge (DIP).</summary>
    public double EdgeMargin { get; set; } = 6;

    public SizingProfile Clone() => new()
    {
        ButtonSize = ButtonSize,
        ArcButtonSize = ArcButtonSize,
        ArcRadius = ArcRadius,
        ArcStartAngleDeg = ArcStartAngleDeg,
        ArcSweepAngleDeg = ArcSweepAngleDeg,
        ArcItemStepDeg = ArcItemStepDeg,
        SurfaceOpacity = SurfaceOpacity,
        EdgeMargin = EdgeMargin
    };
}

public sealed class ScreenProfile
{
    public string Fingerprint { get; set; } = string.Empty;
    public string Alias { get; set; } = "未命名屏幕";
    public bool AutoHideOnScreen { get; set; } = false;
    /// <summary>When true, bar rests as slim edge tab and auto-slides back after use (with temporary Pin orb).</summary>
    public bool AutoCollapseAfterUse { get; set; } = false;
    public DockEdge DockEdge { get; set; } = DockEdge.Right;

    /// <summary>Relative vertical center ratio on work area (0.08 - 0.92).</summary>
    public double VerticalRatio { get; set; } = 0.62;

    /// <summary>Primary (landscape / default) ergonomic sizing.</summary>
    public SizingProfile Sizing { get; set; } = new();

    /// <summary>Optional portrait-specific override (null = inherit main Sizing & ratio).</summary>
    public SizingProfile? PortraitSizingOverride { get; set; }
    public double? PortraitVerticalRatioOverride { get; set; }

    [JsonIgnore]
    public bool HasPortraitOverride => PortraitSizingOverride != null;

    public SizingProfile GetEffectiveSizing(bool isPortrait)
        => isPortrait && PortraitSizingOverride != null ? PortraitSizingOverride : Sizing;

    public double GetEffectiveVerticalRatio(bool isPortrait)
        => isPortrait && PortraitVerticalRatioOverride.HasValue ? PortraitVerticalRatioOverride.Value : VerticalRatio;
}

public sealed class AppConfig
{
    public int ConfigVersion { get; set; } = 3;
    public ThemeMode ThemeMode { get; set; } = ThemeMode.Auto;
    public LanguageMode LanguageMode { get; set; } = LanguageMode.Auto;
    public InputBackendMode InputBackend { get; set; } = InputBackendMode.HardwareScanCodeSendInput;
    /// <summary>0 = auto-select best HID/RDP keyboard slot; 1..10 = force specific Interception slot.</summary>
    public int PreferredInterceptionSlot { get; set; } = 0;
    public bool StartWithWindows { get; set; } = false;
    public bool AutoRunAsAdmin { get; set; } = false;

    /// <summary>Preferred monitor fingerprint when multiple monitors exist.</summary>
    public string? ActiveMonitorFingerprint { get; set; }

    public List<SceneProfile> Scenes { get; set; } = new();
    public List<ScreenProfile> Screens { get; set; } = new();
}
