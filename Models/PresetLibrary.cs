using System.Collections.Generic;
using ThumbBar.Native;

namespace ThumbBar.Models;

public sealed record PresetDefinition(string Category, ActionItem Template);

public static class PresetLibrary
{
    public static IReadOnlyList<PresetDefinition> GetAll() => new List<PresetDefinition>
    {
        // === 核心输入与豆包 ===
        new("常用编辑", new ActionItem
        {
            Label = "退格", Icon = "⌫", Kind = ActionKind.AutoRepeatKey,
            Keys = new() { InputKeyInfo.VK_BACK }, RepeatInitialDelayMs = 300, RepeatIntervalMs = 50
        }),
        new("常用编辑", new ActionItem
        {
            Label = "删除", Icon = "⌦", Kind = ActionKind.AutoRepeatKey,
            Keys = new() { InputKeyInfo.VK_DELETE }, RepeatInitialDelayMs = 300, RepeatIntervalMs = 55
        }),
        new("常用编辑", new ActionItem
        {
            Label = "删词", Icon = "⇤", Kind = ActionKind.AutoRepeatKey,
            Keys = new() { InputKeyInfo.VK_LCONTROL, InputKeyInfo.VK_BACK }, RepeatInitialDelayMs = 350, RepeatIntervalMs = 80
        }),
        new("常用编辑", new ActionItem
        {
            Label = "豆包语音", Icon = "🎤", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_RMENU, InputKeyInfo.VK_SPACE }, ComboHoldMs = 55
        }),
        new("常用编辑", new ActionItem
        {
            Label = "语音(左Alt+Win)", Icon = "🎙", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LMENU, InputKeyInfo.VK_LWIN }, ComboHoldMs = 55
        }),
        new("常用编辑", new ActionItem
        {
            Label = "回车", Icon = "↵", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_RETURN }
        }),
        new("常用编辑", new ActionItem
        {
            Label = "Esc", Icon = "⎋", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_ESCAPE }
        }),
        new("常用编辑", new ActionItem
        {
            Label = "方向键", Icon = "✥", Kind = ActionKind.DirectionTrackball,
            TrackballSensitivity = 1.0
        }),

        // === 剪贴板与撤销 ===
        new("剪贴板", new ActionItem
        {
            Label = "全选", Icon = "▣", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'A' }
        }),
        new("剪贴板", new ActionItem
        {
            Label = "复制", Icon = "⧉", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'C' }
        }),
        new("剪贴板", new ActionItem
        {
            Label = "粘贴", Icon = "📋", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'V' }
        }),
        new("剪贴板", new ActionItem
        {
            Label = "剪切", Icon = "✂", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'X' }
        }),
        new("剪贴板", new ActionItem
        {
            Label = "撤销", Icon = "↩", Kind = ActionKind.AutoRepeatKey,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'Z' }, RepeatInitialDelayMs = 380, RepeatIntervalMs = 110
        }),
        new("剪贴板", new ActionItem
        {
            Label = "重做", Icon = "↪", Kind = ActionKind.AutoRepeatKey,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'Y' }, RepeatInitialDelayMs = 380, RepeatIntervalMs = 110
        }),
        new("剪贴板", new ActionItem
        {
            Label = "保存", Icon = "💾", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'S' }
        }),
        new("剪贴板", new ActionItem
        {
            Label = "查找", Icon = "🔍", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'F' }
        }),

        // === 单手修饰键锁定 ===
        new("修饰键锁定", new ActionItem
        {
            Label = "Ctrl", Icon = "Ctrl", Kind = ActionKind.ModifierHoldLock,
            Keys = new() { InputKeyInfo.VK_LCONTROL }, HoldLockDurationMs = 1200
        }),
        new("修饰键锁定", new ActionItem
        {
            Label = "Shift", Icon = "⇧", Kind = ActionKind.ModifierHoldLock,
            Keys = new() { InputKeyInfo.VK_LSHIFT }, HoldLockDurationMs = 1200
        }),
        new("修饰键锁定", new ActionItem
        {
            Label = "Alt", Icon = "Alt", Kind = ActionKind.ModifierHoldLock,
            Keys = new() { InputKeyInfo.VK_LMENU }, HoldLockDurationMs = 1200
        }),

        // === 窗口与浏览器 ===
        new("窗口系统", new ActionItem
        {
            Label = "选窗口", Icon = "⊞", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, InputKeyInfo.VK_LMENU, InputKeyInfo.VK_TAB }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "切最近", Icon = "⇄", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LMENU, InputKeyInfo.VK_TAB }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "任务视图", Icon = "⧉", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LWIN, InputKeyInfo.VK_TAB }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "截屏", Icon = "⬚", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LWIN, InputKeyInfo.VK_LSHIFT, (ushort)'S' }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "关标签", Icon = "✕", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'W' }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "新标签", Icon = "＋", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LCONTROL, (ushort)'T' }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "刷新", Icon = "↻", Kind = ActionKind.Shortcut,
            Keys = new() { 0x74 } // F5
        }),
        new("窗口系统", new ActionItem
        {
            Label = "回桌面", Icon = "svg:desktop", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LWIN, (ushort)'D' }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "最大化", Icon = "⤢", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LWIN, InputKeyInfo.VK_UP }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "最小化", Icon = "⤡", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LWIN, InputKeyInfo.VK_DOWN }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "关程序", Icon = "⊗", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LMENU, 0x73 } // Alt+F4
        }),
        new("窗口系统", new ActionItem
        {
            Label = "切换输入法", Icon = "中", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_LWIN, InputKeyInfo.VK_SPACE }
        }),
        new("窗口系统", new ActionItem
        {
            Label = "右键", Icon = "◫", Kind = ActionKind.MouseClick,
            MouseAction = MouseButtonAction.RightClick
        }),
        new("窗口系统", new ActionItem
        {
            Label = "中键", Icon = "◉", Kind = ActionKind.MouseClick,
            MouseAction = MouseButtonAction.MiddleClick
        }),

        // === 媒体与音量 ===
        new("媒体控制", new ActionItem
        {
            Label = "播放/停", Icon = "⏯", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_MEDIA_PLAY_PAUSE }
        }),
        new("媒体控制", new ActionItem
        {
            Label = "音量+", Icon = "🔊", Kind = ActionKind.AutoRepeatKey,
            Keys = new() { InputKeyInfo.VK_VOLUME_UP }, RepeatInitialDelayMs = 260, RepeatIntervalMs = 80
        }),
        new("媒体控制", new ActionItem
        {
            Label = "音量-", Icon = "🔉", Kind = ActionKind.AutoRepeatKey,
            Keys = new() { InputKeyInfo.VK_VOLUME_DOWN }, RepeatInitialDelayMs = 260, RepeatIntervalMs = 80
        }),
        new("媒体控制", new ActionItem
        {
            Label = "静音", Icon = "🔇", Kind = ActionKind.Shortcut,
            Keys = new() { InputKeyInfo.VK_VOLUME_MUTE }
        })
    };

    public static ActionItem CreateByLabel(string label)
    {
        foreach (var p in GetAll())
        {
            if (p.Template.Label == label)
                return p.Template.Clone(newId: true);
        }
        return new ActionItem { Label = label };
    }
}
