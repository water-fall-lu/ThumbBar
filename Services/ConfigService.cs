using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ThumbBar.Models;

namespace ThumbBar.Services;

public sealed class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ConfigDirectory { get; }
    public string ConfigFilePath { get; }
    public AppConfig Config { get; private set; } = new();

    public event Action? ConfigChanged;

    public ConfigService()
    {
        ConfigDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ThumbBar");
        ConfigFilePath = Path.Combine(ConfigDirectory, "config.json");
    }

    public AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                var json = File.ReadAllText(ConfigFilePath);
                var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (loaded != null && loaded.Scenes.Count > 0)
                {
                    Config = loaded;
                    EnsureGlobalSceneExists();
                    if (Config.ConfigVersion < 2)
                    {
                        MigrateV1ToV2(Config);
                        Save();
                    }
                    if (Config.ConfigVersion < 3)
                    {
                        MigrateV2ToV3(Config);
                        Save();
                    }
                    return Config;
                }
            }
        }
        catch
        {
            // Fallback to default config if corrupted
        }

        Config = CreateDefaultConfig();
        Save();
        return Config;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            var tmpPath = ConfigFilePath + ".tmp";
            var json = JsonSerializer.Serialize(Config, JsonOptions);
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, ConfigFilePath, overwrite: true);
        }
        catch
        {
            // Ignore transient IO failures
        }
        ConfigChanged?.Invoke();
    }

    private static void MigrateV1ToV2(AppConfig cfg)
    {
        // Upgrade untouched v1 screen sizing to the new compact 5-item arc layout
        foreach (var sp in cfg.Screens)
        {
            if (Math.Abs(sp.Sizing.ArcButtonSize - 48) < 0.5 && Math.Abs(sp.Sizing.ArcItemStepDeg - 24) < 0.5)
            {
                sp.Sizing.ArcButtonSize = 38;
                sp.Sizing.ArcRadius = 168;
                sp.Sizing.ArcSweepAngleDeg = 78;
                sp.Sizing.ArcItemStepDeg = 15;
            }
        }

        // Update default Doubao Voice action to Right Alt + Space and add Ctrl+Alt+Tab window picker
        foreach (var scene in cfg.Scenes)
        {
            foreach (var entry in scene.Entries)
            {
                if (entry.Kind == SceneEntryKind.Action && entry.Action != null &&
                    entry.Action.Label == "豆包语音" &&
                    entry.Action.Keys.SequenceEqual(new ushort[] { Native.InputKeyInfo.VK_LMENU, Native.InputKeyInfo.VK_LWIN }))
                {
                    entry.Action.Keys = new List<ushort> { Native.InputKeyInfo.VK_RMENU, Native.InputKeyInfo.VK_SPACE };
                }

                if (entry.Kind == SceneEntryKind.Folder && entry.FolderName == "窗口")
                {
                    if (!entry.FolderItems.Any(a => a.Label == "选窗口"))
                    {
                        entry.FolderItems.Insert(0, PresetLibrary.CreateByLabel("选窗口"));
                    }
                }
            }
        }

        cfg.ConfigVersion = 2;
    }

    private static void MigrateV2ToV3(AppConfig cfg)
    {
        foreach (var scene in cfg.Scenes)
        {
            foreach (var entry in scene.Entries)
            {
                if (entry.Kind == SceneEntryKind.Action && entry.Action != null && entry.Action.Label == "方向球")
                    entry.Action.Label = "方向键";
                if (entry.Kind == SceneEntryKind.Folder)
                {
                    foreach (var act in entry.FolderItems)
                        if (act.Label == "方向球") act.Label = "方向键";
                }
            }
        }
        cfg.ConfigVersion = 3;
    }

    private void EnsureGlobalSceneExists()
    {
        if (!Config.Scenes.Any(s => s.Kind == SceneKind.GlobalDefault))
        {
            Config.Scenes.Insert(0, CreateDefaultGlobalScene());
        }
    }

    public static AppConfig CreateDefaultConfig()
    {
        var globalScene = CreateDefaultGlobalScene();

        var browserTemplate = new SceneProfile
        {
            Id = "tpl-browser",
            Name = "浏览器通用模板",
            Kind = SceneKind.SharedTemplate,
            Entries = new List<SceneEntry>
            {
                new()
                {
                    Kind = SceneEntryKind.Folder,
                    FolderName = "网页",
                    FolderIcon = "🌐",
                    FolderItems = new List<ActionItem>
                    {
                        PresetLibrary.CreateByLabel("新标签"),
                        PresetLibrary.CreateByLabel("关标签"),
                        PresetLibrary.CreateByLabel("刷新"),
                        PresetLibrary.CreateByLabel("查找"),
                        PresetLibrary.CreateByLabel("Esc")
                    }
                }
            }
        };

        // Example Browser app scene showcasing Synced Reference Block!
        var browserAppScene = new SceneProfile
        {
            Id = "app-browser",
            Name = "浏览器 (Edge/Chrome)",
            Kind = SceneKind.AppSpecific,
            ProcessNames = new List<string> { "msedge.exe", "chrome.exe" },
            Entries = new List<SceneEntry>
            {
                new() { Kind = SceneEntryKind.SceneReference, ReferencedSceneId = globalScene.Id },
                new() { Kind = SceneEntryKind.SceneReference, ReferencedSceneId = browserTemplate.Id }
            }
        };

        return new AppConfig
        {
            Scenes = new List<SceneProfile> { globalScene, browserTemplate, browserAppScene },
            Screens = new List<ScreenProfile>()
        };
    }

    private static SceneProfile CreateDefaultGlobalScene() => new()
    {
        Id = "global-default",
        Name = "全局默认",
        Kind = SceneKind.GlobalDefault,
        Entries = new List<SceneEntry>
        {
            new() { Kind = SceneEntryKind.Action, Action = PresetLibrary.CreateByLabel("豆包语音") },
            new() { Kind = SceneEntryKind.Action, Action = PresetLibrary.CreateByLabel("回车") },
            new() { Kind = SceneEntryKind.Action, Action = PresetLibrary.CreateByLabel("退格") },
            new() { Kind = SceneEntryKind.Action, Action = PresetLibrary.CreateByLabel("方向键") },
            new() { Kind = SceneEntryKind.Action, Action = PresetLibrary.CreateByLabel("选窗口") },
            new() { Kind = SceneEntryKind.Action, Action = PresetLibrary.CreateByLabel("回桌面") },
            new()
            {
                Kind = SceneEntryKind.Folder,
                FolderName = "编辑",
                FolderIcon = "✎",
                FolderItems = new List<ActionItem>
                {
                    PresetLibrary.CreateByLabel("复制"),
                    PresetLibrary.CreateByLabel("粘贴"),
                    PresetLibrary.CreateByLabel("全选"),
                    PresetLibrary.CreateByLabel("撤销"),
                    PresetLibrary.CreateByLabel("剪切"),
                    PresetLibrary.CreateByLabel("删除"),
                    PresetLibrary.CreateByLabel("Ctrl"),
                    PresetLibrary.CreateByLabel("Shift")
                }
            }
        }
    };
}
