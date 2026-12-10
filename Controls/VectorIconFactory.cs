using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using ThumbBar.Models;
using ThumbBar.Native;

namespace ThumbBar.Controls;

public sealed record SvgIconEntry(
    string Key,
    string CategoryZh,
    string CategoryEn,
    string NameZh,
    string NameEn,
    string Keywords,
    string PathData);

/// <summary>
/// Built-in MIT-style pure vector 24x24 SVG icon library (Lucide / Tabler inspired, 90+ icons).
/// Infinitely sharp at every DPI (100%–400%) with zero bitmap stretching.
/// Supports explicit "svg:<key>" values as well as automatic legacy emoji/label matching.
/// </summary>
public static class VectorIconFactory
{
    public const string SvgPrefix = "svg:";

    public static IReadOnlyList<SvgIconEntry> AllIcons { get; } = new List<SvgIconEntry>
    {
        // === 输入与语音 (Input & Voice) ===
        new("mic", "输入与语音", "Input & Voice", "麦克风", "Microphone", "voice mic 语音 豆包 说话",
            "M12,2 A3,3 0 0,0 9,5 V11 A3,3 0 0,0 15,11 V5 A3,3 0 0,0 12,2 Z M6,10.5 A6,6 0 0,0 18,10.5 M12,16.5 V20.5 M8.5,20.5 H15.5"),
        new("mic-off", "输入与语音", "Input & Voice", "静音麦", "Mic Off", "mute mic 闭麦 静音",
            "M9,5 V11 A3,3 0 0,0 14.5,12.6 M15,8 V5 A3,3 0 0,0 9.8,3 M6,10.5 A6,6 0 0,0 16.2,14.8 M12,16.5 V20.5 M8.5,20.5 H15.5 M3,3 L21,21"),
        new("audio-lines", "输入与语音", "Input & Voice", "声波语音", "Audio Wave", "voice wave 声波 语音输入",
            "M4,10 V14 M8,6 V18 M12,3 V21 M16,8 V16 M20,10 V14"),
        new("backspace", "输入与语音", "Input & Voice", "退格", "Backspace", "back delete 退格 删除",
            "M9,5 H19 A2,2 0 0,1 21,7 V17 A2,2 0 0,1 19,19 H9 L3.5,12 Z M12,9.5 L16.5,14.5 M16.5,9.5 L12,14.5"),
        new("delete", "输入与语音", "Input & Voice", "向前删除", "Delete", "del forward 删除",
            "M15,5 H5 A2,2 0 0,0 3,7 V17 A2,2 0 0,0 5,19 H15 L20.5,12 Z M7.5,9.5 L12,14.5 M12,9.5 L7.5,14.5"),
        new("enter", "输入与语音", "Input & Voice", "回车", "Enter", "return enter 回车 确认",
            "M19,6 V13 A2,2 0 0,1 17,15 H6 M10,11 L5.5,15 L10,19"),
        new("keyboard", "输入与语音", "Input & Voice", "键盘", "Keyboard", "key keyboard 键盘 按键",
            "M3,6 A2,2 0 0,1 5,4 H19 A2,2 0 0,1 21,6 V18 A2,2 0 0,1 19,20 H5 A2,2 0 0,1 3,18 Z M7,9 H7.01 M11,9 H11.01 M15,9 H15.01 M17,13 H17.01 M7,13 H7.01 M9,16 H15"),
        new("trackball", "输入与语音", "Input & Voice", "方向键", "Direction Pad", "arrow move dpad 方向 光标",
            "M12,3.5 L9.5,6.5 H14.5 Z M12,20.5 L9.5,17.5 H14.5 Z M3.5,12 L6.5,9.5 V14.5 Z M20.5,12 L17.5,9.5 V14.5 Z M12,9.5 A2.5,2.5 0 1,1 11.99,9.5 Z"),
        new("languages", "输入与语音", "Input & Voice", "中英翻译", "Languages", "ime translate 中英 输入法 翻译",
            "M4,6 H12 M8,4 V6 M10,6 C9.5,10 7,13 4,15 M6,9 C7.5,11.5 9.5,13.5 11.5,14.5 M13,19 L16.5,10 L20,19 M14.2,16.5 H18.8"),
        new("text-cursor", "输入与语音", "Input & Voice", "文本光标", "Text Cursor", "cursor text 输入 光标",
            "M9,4 H15 M9,20 H15 M12,4 V20"),
        new("space", "输入与语音", "Input & Voice", "空格", "Space", "space 空格",
            "M4,13 V16 A1.5,1.5 0 0,0 5.5,17.5 H18.5 A1.5,1.5 0 0,0 20,16 V13"),
        new("tab", "输入与语音", "Input & Voice", "Tab 缩进", "Tab", "tab indent 缩进 制表",
            "M4,8 H16 M12,4 L16,8 L12,12 M19,4 V12 M20,16 H8 M12,12 L8,16 L12,20 M5,12 V20"),

        // === 编辑与剪贴板 (Edit & Clipboard) ===
        new("clipboard-list", "编辑与剪贴板", "Edit & Clipboard", "剪贴板历史", "Clipboard History", "win+v clipboard history 剪贴板 历史 粘贴板",
            "M8,5 H6 A1.5,1.5 0 0,0 4.5,6.5 V19.5 A1.5,1.5 0 0,0 6,21 H18 A1.5,1.5 0 0,0 19.5,19.5 V6.5 A1.5,1.5 0 0,0 18,5 H16 M9,3.5 H15 A1,1 0 0,1 16,4.5 V6.5 A1,1 0 0,1 15,7.5 H9 A1,1 0 0,1 8,6.5 V4.5 A1,1 0 0,1 9,3.5 Z M8.5,11.5 H15.5 M8.5,15.5 H13.5"),
        new("copy", "编辑与剪贴板", "Edit & Clipboard", "复制", "Copy", "copy ctrl+c 复制 拷贝",
            "M9,9 H18 A1.5,1.5 0 0,1 19.5,10.5 V19.5 A1.5,1.5 0 0,1 18,21 H9 A1.5,1.5 0 0,1 7.5,19.5 V10.5 A1.5,1.5 0 0,1 9,9 Z M6,15 H5 A1.5,1.5 0 0,1 3.5,13.5 V4.5 A1.5,1.5 0 0,1 5,3 H14 A1.5,1.5 0 0,1 15.5,4.5 V6"),
        new("paste", "编辑与剪贴板", "Edit & Clipboard", "粘贴", "Paste", "paste ctrl+v 粘贴",
            "M8,5 H6 A1.5,1.5 0 0,0 4.5,6.5 V19.5 A1.5,1.5 0 0,0 6,21 H18 A1.5,1.5 0 0,0 19.5,19.5 V6.5 A1.5,1.5 0 0,0 18,5 H16 M9,3.5 H15 A1,1 0 0,1 16,4.5 V6.5 A1,1 0 0,1 15,7.5 H9 A1,1 0 0,1 8,6.5 V4.5 A1,1 0 0,1 9,3.5 Z"),
        new("cut", "编辑与剪贴板", "Edit & Clipboard", "剪切", "Cut", "cut scissors ctrl+x 剪切",
            "M7,17 A2.5,2.5 0 1,1 6.99,17 Z M17,17 A2.5,2.5 0 1,1 16.99,17 Z M8.8,15.2 L17.5,5 M15.2,15.2 L6.5,5"),
        new("selectall", "编辑与剪贴板", "Edit & Clipboard", "全选", "Select All", "select all ctrl+a 全选",
            "M4,7 V5 A1,1 0 0,1 5,4 H7 M17,4 H19 A1,1 0 0,1 20,5 V7 M20,17 V19 A1,1 0 0,1 19,20 H17 M7,20 H5 A1,1 0 0,1 4,19 V17 M8,8 H16 V16 H8 Z"),
        new("undo", "编辑与剪贴板", "Edit & Clipboard", "撤销", "Undo", "undo ctrl+z 撤销 返回",
            "M9,7 L4,12 L9,17 M4.5,12 H15 A5,5 0 0,1 15,21 H12"),
        new("redo", "编辑与剪贴板", "Edit & Clipboard", "重做", "Redo", "redo ctrl+y 重做 恢复",
            "M15,7 L20,12 L15,17 M19.5,12 H9 A5,5 0 0,0 9,21 H12"),
        new("edit", "编辑与剪贴板", "Edit & Clipboard", "编辑/笔", "Pencil", "edit pencil write 编辑 笔",
            "M4,20 L8.5,19 L19.5,8 A1.8,1.8 0 0,0 19.5,5.5 L18.5,4.5 A1.8,1.8 0 0,0 16,4.5 L5,15.5 Z M14,6.5 L17.5,10"),
        new("save", "编辑与剪贴板", "Edit & Clipboard", "保存", "Save", "save ctrl+s 保存 磁盘",
            "M5,4 H16 L20,8 V19 A1.5,1.5 0 0,1 18.5,20.5 H5.5 A1.5,1.5 0 0,1 4,19 V5.5 A1.5,1.5 0 0,1 5.5,4 Z M8,4 V9 H15 V4 M8,20.5 V14 H16 V20.5"),
        new("search", "编辑与剪贴板", "Edit & Clipboard", "查找", "Search", "search find ctrl+f 查找 搜索",
            "M11,4 A7,7 0 1,0 11,18 A7,7 0 1,0 11,4 Z M16.2,16.2 L20.5,20.5"),
        new("trash", "编辑与剪贴板", "Edit & Clipboard", "清空/回收站", "Trash", "trash delete remove 删除 垃圾桶",
            "M4,7 H20 M9,7 V4.5 A1,1 0 0,1 10,3.5 H14 A1,1 0 0,1 15,4.5 V7 M6.5,7 L7.5,19.5 A1.5,1.5 0 0,0 9,21 H15 A1.5,1.5 0 0,0 16.5,19.5 L17.5,7 M10,11 V17 M14,11 V17"),
        new("eraser", "编辑与剪贴板", "Edit & Clipboard", "橡皮擦", "Eraser", "eraser clear 橡皮 清除",
            "M7,20 L3.5,16.5 A2,2 0 0,1 3.5,13.7 L12.7,4.5 A2,2 0 0,1 15.5,4.5 L20.5,9.5 A2,2 0 0,1 20.5,12.3 L12.8,20 Z M10,7.5 L16.5,14 M12.8,20 H21"),
        new("bold", "编辑与剪贴板", "Edit & Clipboard", "加粗", "Bold", "bold format 加粗 格式",
            "M7,4 H13.5 A3.5,3.5 0 0,1 13.5,11 H7 Z M7,11 H14.5 A4,4 0 0,1 14.5,19 H7 Z"),
        new("code", "编辑与剪贴板", "Edit & Clipboard", "代码", "Code", "code dev 编程 代码",
            "M8,7 L3,12 L8,17 M16,7 L21,12 L16,17 M14,4 L10,20"),
        new("link", "编辑与剪贴板", "Edit & Clipboard", "链接", "Link", "link url 链接 网址",
            "M10,13 A4.5,4.5 0 0,0 16.5,13.5 L19,11 A4.5,4.5 0 0,0 12.6,4.6 L11,6.2 M14,11 A4.5,4.5 0 0,0 7.5,10.5 L5,13 A4.5,4.5 0 0,0 11.4,19.4 L13,17.8"),
        new("sparkles", "编辑与剪贴板", "Edit & Clipboard", "AI/魔法", "AI / Sparkles", "ai magic sparkles 智能 魔法 润色",
            "M12,3 L13.8,8.2 L19,10 L13.8,11.8 L12,17 L10.2,11.8 L5,10 L10.2,8.2 Z M18.5,15 L19.3,17.2 L21.5,18 L19.3,18.8 L18.5,21 L17.7,18.8 L15.5,18 L17.7,17.2 Z"),
        new("check", "编辑与剪贴板", "Edit & Clipboard", "勾选/完成", "Check", "check ok done 确定 完成",
            "M4.5,12.5 L9.5,17.5 L19.5,6.5"),
        new("plus", "编辑与剪贴板", "Edit & Clipboard", "新建/加号", "Plus", "plus add new 新建 添加",
            "M12,5 V19 M5,12 H19"),
        new("minus", "编辑与剪贴板", "Edit & Clipboard", "减号/折叠", "Minus", "minus sub 减号 折叠",
            "M5,12 H19"),

        // === 窗口与系统 (Window & System) ===
        new("window", "窗口与系统", "Window & System", "选窗口/网格", "Window Grid", "window grid 窗口 选窗口 任务视图",
            "M4,5 A1.5,1.5 0 0,1 5.5,3.5 H10.5 V10.5 H4 Z M13.5,3.5 H18.5 A1.5,1.5 0 0,1 20,5 V10.5 H13.5 Z M4,13.5 H10.5 V20.5 H5.5 A1.5,1.5 0 0,1 4,19 Z M13.5,13.5 H20 V19 A1.5,1.5 0 0,1 18.5,20.5 H13.5 Z"),
        new("switchwin", "窗口与系统", "Window & System", "切换窗口", "Switch Window", "alt+tab switch 切换 切屏",
            "M4,9 H18 L14.5,5.5 M20,15 H6 L9.5,18.5"),
        new("columns", "窗口与系统", "Window & System", "分屏窗口", "Split Screen", "split columns 分屏 并排",
            "M4,5 A1.5,1.5 0 0,1 5.5,3.5 H18.5 A1.5,1.5 0 0,1 20,5 V19 A1.5,1.5 0 0,1 18.5,20.5 H5.5 A1.5,1.5 0 0,1 4,19 Z M12,3.5 V20.5"),
        new("maximize", "窗口与系统", "Window & System", "最大化/全屏", "Maximize", "maximize fullscreen 最大化 全屏",
            "M5,10 V5 H10 M14,5 H19 V10 M19,14 V19 H14 M10,19 H5 V14"),
        new("minimize", "窗口与系统", "Window & System", "最小化", "Minimize", "minimize 最小化 收起",
            "M6,15 H18"),
        new("close", "窗口与系统", "Window & System", "关闭", "Close", "close x ctrl+w 关闭 标签",
            "M6,6 L18,18 M18,6 L6,18"),
        new("desktop", "窗口与系统", "Window & System", "桌面/显示器", "Desktop / Monitor", "desktop monitor win+d 桌面 显示器",
            "M3.5,5.5 H20.5 V16.5 H3.5 Z M8,20 H16 M12,16.5 V20"),
        new("home", "窗口与系统", "Window & System", "主页", "Home", "home 主页 首页",
            "M3.5,11 L12,4 L20.5,11 M6,9.5 V19.5 H18 V9.5 M10,19.5 V14 H14 V19.5"),
        new("screenshot", "窗口与系统", "Window & System", "截图/相机", "Screenshot", "screenshot camera 截屏 截图 相机",
            "M4,8 V5.5 A1.5,1.5 0 0,1 5.5,4 H8 M16,4 H18.5 A1.5,1.5 0 0,1 20,5.5 V8 M20,16 V18.5 A1.5,1.5 0 0,1 18.5,20 H16 M8,20 H5.5 A1.5,1.5 0 0,1 4,18.5 V16 M9,12 A3,3 0 1,1 15,12 A3,3 0 1,1 9,12 Z"),
        new("crop", "窗口与系统", "Window & System", "选区裁剪", "Crop", "crop snip 裁剪 截图",
            "M7,3 V16 A1,1 0 0,0 8,17 H21 M3,7 H16 A1,1 0 0,1 17,8 V21"),
        new("refresh", "窗口与系统", "Window & System", "刷新", "Refresh", "refresh reload f5 刷新 重载",
            "M19,12 A7,7 0 1,1 16.5,6.6 M19,4.5 V8.5 H15"),
        new("lock", "窗口与系统", "Window & System", "锁定", "Lock", "lock 锁 锁屏 锁定",
            "M7,11 H17 A1.5,1.5 0 0,1 18.5,12.5 V19.5 A1.5,1.5 0 0,1 17,21 H7 A1.5,1.5 0 0,1 5.5,19.5 V12.5 A1.5,1.5 0 0,1 7,11 Z M8.5,11 V7.5 A3.5,3.5 0 0,1 15.5,7.5 V11"),
        new("unlock", "窗口与系统", "Window & System", "解锁", "Unlock", "unlock 解锁",
            "M7,11 H17 A1.5,1.5 0 0,1 18.5,12.5 V19.5 A1.5,1.5 0 0,1 17,21 H7 A1.5,1.5 0 0,1 5.5,19.5 V12.5 A1.5,1.5 0 0,1 7,11 Z M8.5,11 V7.5 A3.5,3.5 0 0,1 15,6"),
        new("settings", "窗口与系统", "Window & System", "设置", "Settings", "settings gear 设置 齿轮",
            "M12,8.5 A3.5,3.5 0 1,1 11.99,8.5 Z M12,3 V5 M12,19 V21 M3,12 H5 M19,12 H21 M5.6,5.6 L7,7 M17,17 L18.4,18.4 M18.4,5.6 L17,7 M7,17 L5.6,18.4"),
        new("terminal", "窗口与系统", "Window & System", "终端/命令行", "Terminal", "terminal cmd shell 终端 命令行",
            "M4,5 A1.5,1.5 0 0,1 5.5,3.5 H18.5 A1.5,1.5 0 0,1 20,5 V19 A1.5,1.5 0 0,1 18.5,20.5 H5.5 A1.5,1.5 0 0,1 4,19 Z M7.5,9.5 L10.5,12.5 L7.5,15.5 M12.5,15.5 H16.5"),
        new("folder", "窗口与系统", "Window & System", "文件夹", "Folder", "folder group 文件夹 分组 目录",
            "M3.5,7 A1.5,1.5 0 0,1 5,5.5 H9.5 L11.5,7.5 H19 A1.5,1.5 0 0,1 20.5,9 V18 A1.5,1.5 0 0,1 19,19.5 H5 A1.5,1.5 0 0,1 3.5,18 Z"),
        new("file", "窗口与系统", "Window & System", "文档/文件", "File", "file doc 文档 文件",
            "M6,3.5 H14 L18.5,8 V19.5 A1,1 0 0,1 17.5,20.5 H6.5 A1,1 0 0,1 5.5,19.5 V4.5 A1,1 0 0,1 6.5,3.5 Z M14,3.5 V8 H18.5 M8.5,12.5 H15.5 M8.5,16 H13.5"),
        new("layers", "窗口与系统", "Window & System", "图层/多组", "Layers", "layers stack 图层 分组 堆叠",
            "M12,3.5 L20.5,8 L12,12.5 L3.5,8 Z M3.5,12 L12,16.5 L20.5,12 M3.5,16 L12,20.5 L20.5,16"),
        new("sidebar", "窗口与系统", "Window & System", "侧边栏", "Sidebar", "sidebar panel 侧边栏 面板",
            "M4,5 A1.5,1.5 0 0,1 5.5,3.5 H18.5 A1.5,1.5 0 0,1 20,5 V19 A1.5,1.5 0 0,1 18.5,20.5 H5.5 A1.5,1.5 0 0,1 4,19 Z M9,3.5 V20.5"),
        new("exit", "窗口与系统", "Window & System", "电源/退出", "Power / Exit", "power exit alt+f4 电源 退出 关机",
            "M12,3.5 V11 M7.5,6.2 A7,7 0 1,0 16.5,6.2"),
        new("mouse", "窗口与系统", "Window & System", "鼠标", "Mouse", "mouse click right middle 鼠标 右键 中键",
            "M7,8 A5,5 0 0,1 17,8 V15 A5,5 0 0,1 7,15 Z M12,3 V9 M7,9 H17"),
        new("calibrate", "窗口与系统", "Window & System", "准星/校准", "Target", "calibrate target 准星 校准 定位",
            "M12,3 V6 M12,18 V21 M3,12 H6 M18,12 H21 M12,8 A4,4 0 1,1 11.99,8 Z"),
        new("dockhide", "窗口与系统", "Window & System", "贴边隐藏", "Snap Hide", "hide dock 隐藏 贴边",
            "M4,5 V19 M9,12 H20 M15.5,8 L20,12 L15.5,16"),

        // === 媒体与音量 (Media & Display) ===
        new("play-pause", "媒体与显示", "Media & Display", "播放/暂停", "Play / Pause", "play pause media 播放 暂停 媒体",
            "M4.5,6.5 L12.5,12 L4.5,17.5 Z M15.5,6.5 V17.5 M19.5,6.5 V17.5"),
        new("play", "媒体与显示", "Media & Display", "播放", "Play", "play 播放",
            "M6.5,5 L19,12 L6.5,19 Z"),
        new("pause", "媒体与显示", "Media & Display", "暂停", "Pause", "pause 暂停",
            "M7,5 V19 M17,5 V19"),
        new("skip-back", "媒体与显示", "Media & Display", "上一曲", "Previous", "prev back 上一曲 快退",
            "M6,5.5 V18.5 M18,6 L9.5,12 L18,18 Z"),
        new("skip-forward", "媒体与显示", "Media & Display", "下一曲", "Next", "next forward 下一曲 快进",
            "M18,5.5 V18.5 M6,6 L14.5,12 L6,18 Z"),
        new("volume-2", "媒体与显示", "Media & Display", "音量+", "Volume Up", "volume up sound 音量 大声",
            "M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15.5,8.5 A4.5,4.5 0 0,1 15.5,15.5 M18.2,6 A8,8 0 0,1 18.2,18"),
        new("volume-1", "媒体与显示", "Media & Display", "音量-", "Volume Down", "volume down 音量 减小",
            "M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15.5,9 A3.8,3.8 0 0,1 15.5,15"),
        new("volume-x", "媒体与显示", "Media & Display", "静音", "Mute", "mute volume 静音 关闭声音",
            "M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15.5,9.5 L20.5,14.5 M20.5,9.5 L15.5,14.5"),
        new("sun", "媒体与显示", "Media & Display", "亮度/浅色", "Sun / Bright", "sun brightness light 亮度 浅色 太阳",
            "M12,8 A4,4 0 1,1 11.99,8 Z M12,2.5 V4.5 M12,19.5 V21.5 M2.5,12 H4.5 M19.5,12 H21.5 M5.3,5.3 L6.7,6.7 M17.3,17.3 L18.7,18.7 M18.7,5.3 L17.3,6.7 M6.7,17.3 L5.3,18.7"),
        new("moon", "媒体与显示", "Media & Display", "深色/夜间", "Moon / Dark", "moon dark night 深色 夜间 月亮",
            "M19.5,14.5 A7.5,7.5 0 1,1 9.5,4.5 A6,6 0 0,0 19.5,14.5 Z"),
        new("music", "媒体与显示", "Media & Display", "音乐", "Music", "music audio 音乐 歌曲",
            "M9,17.5 A2.5,2.5 0 1,1 8.99,17.5 Z M18,15.5 A2.5,2.5 0 1,1 17.99,15.5 Z M11.5,17.5 V6 L20.5,4 V15.5"),
        new("video", "媒体与显示", "Media & Display", "视频", "Video", "video film 视频 录屏",
            "M3.5,7 A1.5,1.5 0 0,1 5,5.5 H14 A1.5,1.5 0 0,1 15.5,7 V17 A1.5,1.5 0 0,1 14,18.5 H5 A1.5,1.5 0 0,1 3.5,17 Z M15.5,10 L20.5,7.5 V16.5 L15.5,14 Z"),
        new("image", "媒体与显示", "Media & Display", "图片", "Image", "image photo 图片 相册",
            "M4,5.5 A1.5,1.5 0 0,1 5.5,4 H18.5 A1.5,1.5 0 0,1 20,5.5 V18.5 A1.5,1.5 0 0,1 18.5,20 H5.5 A1.5,1.5 0 0,1 4,18.5 Z M8.5,9.5 A1.2,1.2 0 1,1 8.49,9.5 Z M4.5,16.5 L9.5,11.5 L13.5,15.5 L16,13 L19.5,16.5"),

        // === 导航、办公与常用 (Navigation & Apps) ===
        new("arrow-up", "导航与常用", "Navigation & Apps", "上箭头", "Arrow Up", "up arrow 上 向上 翻页",
            "M12,19 V5 M6,11 L12,5 L18,11"),
        new("arrow-down", "导航与常用", "Navigation & Apps", "下箭头", "Arrow Down", "down arrow 下 向下 翻页",
            "M12,5 V19 M6,13 L12,19 L18,13"),
        new("arrow-left", "导航与常用", "Navigation & Apps", "左箭头/后退", "Arrow Left", "left back arrow 左 后退 返回",
            "M19,12 H5 M11,6 L5,12 L11,18"),
        new("arrow-right", "导航与常用", "Navigation & Apps", "右箭头/前进", "Arrow Right", "right forward arrow 右 前进",
            "M5,12 H19 M13,6 L19,12 L13,18"),
        new("zoom-in", "导航与常用", "Navigation & Apps", "放大", "Zoom In", "zoom in 放大 缩放",
            "M11,4 A7,7 0 1,0 11,18 A7,7 0 1,0 11,4 Z M16.2,16.2 L20.5,20.5 M11,8 V14 M8,11 H14"),
        new("zoom-out", "导航与常用", "Navigation & Apps", "缩小", "Zoom Out", "zoom out 缩小 缩放",
            "M11,4 A7,7 0 1,0 11,18 A7,7 0 1,0 11,4 Z M16.2,16.2 L20.5,20.5 M8,11 H14"),
        new("web", "导航与常用", "Navigation & Apps", "浏览器/网页", "Web / Globe", "web browser globe 网页 浏览器 地球",
            "M12,3 A9,9 0 1,0 12,21 A9,9 0 1,0 12,3 Z M3.5,12 H20.5 M12,3 C14.8,6 14.8,18 12,21 C9.2,18 9.2,6 12,3"),
        new("table", "导航与常用", "Navigation & Apps", "表格/Excel", "Table / Sheet", "table excel sheet 表格 数据",
            "M4,5.5 A1.5,1.5 0 0,1 5.5,4 H18.5 A1.5,1.5 0 0,1 20,5.5 V18.5 A1.5,1.5 0 0,1 18.5,20 H5.5 A1.5,1.5 0 0,1 4,18.5 Z M4,9.5 H20 M4,14.5 H20 M9.5,4 V20"),
        new("message", "导航与常用", "Navigation & Apps", "聊天/消息", "Message", "chat message wechat 聊天 微信 消息",
            "M4,6 A2,2 0 0,1 6,4 H18 A2,2 0 0,1 20,6 V15 A2,2 0 0,1 18,17 H9 L4.5,20.5 V17 A2,2 0 0,1 4,15 Z"),
        new("mail", "导航与常用", "Navigation & Apps", "邮件", "Mail", "mail email 邮件 邮箱",
            "M4,6 A1.5,1.5 0 0,1 5.5,4.5 H18.5 A1.5,1.5 0 0,1 20,6 V18 A1.5,1.5 0 0,1 18.5,19.5 H5.5 A1.5,1.5 0 0,1 4,18 Z M4.5,6 L12,12.5 L19.5,6"),
        new("pin", "导航与常用", "Navigation & Apps", "置顶/图钉", "Pin", "pin top 置顶 图钉 固定",
            "M9,4 H15 L14,10 L17,13 V14.5 H7 V13 L10,10 Z M12,14.5 V20.5"),
        new("star", "导航与常用", "Navigation & Apps", "星标/收藏", "Star", "star favorite 星标 收藏",
            "M12,3 L14.8,8.8 L21,9.6 L16.5,14 L17.6,20.2 L12,17.2 L6.4,20.2 L7.5,14 L3,9.6 L9.2,8.8 Z"),
        new("bookmark", "导航与常用", "Navigation & Apps", "书签", "Bookmark", "bookmark 书签 标记",
            "M6.5,4.5 A1.5,1.5 0 0,1 8,3 H16 A1.5,1.5 0 0,1 17.5,4.5 V20.5 L12,16.5 L6.5,20.5 Z"),
        new("zap", "导航与常用", "Navigation & Apps", "闪电/快捷", "Zap / Action", "zap quick fast 闪电 快捷 动作",
            "M13,3 L5,13.5 H12 L11,21 L19,10.5 H12 Z"),
        new("download", "导航与常用", "Navigation & Apps", "下载", "Download", "download 下载 保存",
            "M12,4 V15 M7.5,11 L12,15.5 L16.5,11 M4.5,17 V19.5 H19.5 V17"),
        new("upload", "导航与常用", "Navigation & Apps", "上传", "Upload", "upload 上传 导出",
            "M12,15 V4 M7.5,8.5 L12,4 L16.5,8.5 M4.5,17 V19.5 H19.5 V17"),
        new("share", "导航与常用", "Navigation & Apps", "分享", "Share", "share 分享 转发",
            "M18,5.5 A2.2,2.2 0 1,1 17.99,5.5 Z M6,12 A2.2,2.2 0 1,1 5.99,12 Z M18,18.5 A2.2,2.2 0 1,1 17.99,18.5 Z M8,10.9 L16,6.6 M8,13.1 L16,17.4"),
        new("print", "导航与常用", "Navigation & Apps", "打印", "Print", "print ctrl+p 打印",
            "M7,8 V4 H17 V8 M5.5,8 H18.5 A1.5,1.5 0 0,1 20,9.5 V15.5 H17 M7,15.5 H4 V9.5 A1.5,1.5 0 0,1 5.5,8 M7,13 H17 V20 H7 Z"),
        new("eye", "导航与常用", "Navigation & Apps", "预览/显示", "Eye / View", "eye view preview 预览 显示 查看",
            "M2.5,12 C5,7 8.5,5.5 12,5.5 C15.5,5.5 19,7 21.5,12 C19,17 15.5,18.5 12,18.5 C8.5,18.5 5,17 2.5,12 Z M12,9.2 A2.8,2.8 0 1,1 11.99,9.2 Z"),
        new("filter", "导航与常用", "Navigation & Apps", "筛选", "Filter", "filter 筛选 过滤",
            "M3.5,5 H20.5 L14,12.5 V19 L10,20.5 V12.5 Z"),
        new("palette", "导航与常用", "Navigation & Apps", "画板/设计", "Palette", "palette draw design 画板 绘图 颜色",
            "M12,3 A9,9 0 1,0 12,21 A2.5,2.5 0 0,0 14.5,18.5 A2,2 0 0,1 16.5,16.5 H18 A3,3 0 0,0 21,13.5 A9,9 0 0,0 12,3 Z M8,10 A1,1 0 1,1 7.99,10 Z M11.5,7.5 A1,1 0 1,1 11.49,7.5 Z M15.5,9.5 A1,1 0 1,1 15.49,9.5 Z"),
        new("calculator", "导航与常用", "Navigation & Apps", "计算器", "Calculator", "calc calculator 计算器",
            "M5.5,3.5 H18.5 A1.5,1.5 0 0,1 20,5 V19 A1.5,1.5 0 0,1 18.5,20.5 H5.5 A1.5,1.5 0 0,1 4,19 V5 A1.5,1.5 0 0,1 5.5,3.5 Z M7.5,7 H16.5 V10 H7.5 Z M8,13.5 H8.01 M12,13.5 H12.01 M16,13.5 H16.01 M8,17 H8.01 M12,17 H12.01 M16,17 H16.01"),
        new("clock", "导航与常用", "Navigation & Apps", "时钟/历史", "Clock", "clock time history 时钟 历史 记录",
            "M12,3.5 A8.5,8.5 0 1,0 12,20.5 A8.5,8.5 0 1,0 12,3.5 Z M12,7.5 V12 L15,14"),
        new("bell", "导航与常用", "Navigation & Apps", "通知/提醒", "Bell", "bell notify 通知 提醒 铃铛",
            "M18,16 V11 A6,6 0 0,0 6,11 V16 L4,18 H20 Z M10,20 A2,2 0 0,0 14,20")
    };

    private static readonly Dictionary<string, SvgIconEntry> ByKey =
        AllIcons.ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);

    public static SvgIconEntry? FindByKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        string clean = key.StartsWith(SvgPrefix, StringComparison.OrdinalIgnoreCase)
            ? key[SvgPrefix.Length..].Trim()
            : key.Trim();
        return ByKey.TryGetValue(clean, out var entry) ? entry : null;
    }

    public static UIElement? TryCreateIcon(string? label, string? iconText, double size, System.Windows.Media.Brush strokeBrush)
    {
        // 1. Explicit "svg:<key>" reference (highest priority!)
        if (!string.IsNullOrWhiteSpace(iconText) && iconText.StartsWith(SvgPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var explicitEntry = FindByKey(iconText);
            if (explicitEntry != null)
                return BuildPath(explicitEntry.PathData, size, strokeBrush);
        }

        // 2. Direct key lookup or legacy emoji/label matching
        string key = ResolveLegacyKey(label, iconText);
        if (!string.IsNullOrEmpty(key) && ByKey.TryGetValue(key, out var entry))
        {
            return BuildPath(entry.PathData, size, strokeBrush);
        }

        return null;
    }

    public static Path BuildPath(string pathData, double size, System.Windows.Media.Brush strokeBrush)
    {
        return new Path
        {
            Data = Geometry.Parse(pathData),
            Stroke = strokeBrush,
            StrokeThickness = 1.85,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Width = size,
            Height = size,
            SnapsToDevicePixels = false,
            IsHitTestVisible = false
        };
    }

    /// <summary>
    /// Auto-suggests an appropriate SVG icon key for common newly configured shortcuts (e.g. Win+V -> clipboard-list).
    /// </summary>
    public static string SuggestIconForShortcut(IReadOnlyList<ushort> keys, ActionKind kind)
    {
        if (kind == ActionKind.DirectionTrackball) return SvgPrefix + "trackball";
        if (kind == ActionKind.MouseClick) return SvgPrefix + "mouse";
        if (keys == null || keys.Count == 0) return "";

        bool hasCtrl = keys.Any(k => k is InputKeyInfo.VK_LCONTROL or InputKeyInfo.VK_RCONTROL or InputKeyInfo.VK_CONTROL);
        bool hasWin = keys.Any(k => k is InputKeyInfo.VK_LWIN or InputKeyInfo.VK_RWIN);
        bool hasAlt = keys.Any(k => k is InputKeyInfo.VK_LMENU or InputKeyInfo.VK_RMENU or InputKeyInfo.VK_MENU);
        bool hasShift = keys.Any(k => k is InputKeyInfo.VK_LSHIFT or InputKeyInfo.VK_RSHIFT or InputKeyInfo.VK_SHIFT);
        ushort main = keys.LastOrDefault(k => !InputKeyInfo.IsModifierKey(k));

        if (hasWin && main == (ushort)'V') return SvgPrefix + "clipboard-list";
        if (hasWin && main == (ushort)'D') return SvgPrefix + "desktop";
        if (hasWin && main == (ushort)'L') return SvgPrefix + "lock";
        if (hasWin && main == (ushort)'E') return SvgPrefix + "folder";
        if (hasWin && hasShift && main == (ushort)'S') return SvgPrefix + "screenshot";
        if (hasWin && main == InputKeyInfo.VK_TAB) return SvgPrefix + "window";
        if (hasCtrl && hasAlt && main == InputKeyInfo.VK_TAB) return SvgPrefix + "window";
        if (hasAlt && main == InputKeyInfo.VK_TAB) return SvgPrefix + "switchwin";
        if (hasAlt && main == 0x73) return SvgPrefix + "exit"; // Alt+F4
        if (hasCtrl && main == (ushort)'C') return SvgPrefix + "copy";
        if (hasCtrl && main == (ushort)'V') return SvgPrefix + "paste";
        if (hasCtrl && main == (ushort)'X') return SvgPrefix + "cut";
        if (hasCtrl && main == (ushort)'A') return SvgPrefix + "selectall";
        if (hasCtrl && main == (ushort)'Z') return SvgPrefix + "undo";
        if (hasCtrl && main == (ushort)'Y') return SvgPrefix + "redo";
        if (hasCtrl && main == (ushort)'S') return SvgPrefix + "save";
        if (hasCtrl && main == (ushort)'F') return SvgPrefix + "search";
        if (hasCtrl && main == (ushort)'P') return SvgPrefix + "print";
        if (hasCtrl && main == (ushort)'W') return SvgPrefix + "close";
        if (hasCtrl && main == (ushort)'T') return SvgPrefix + "plus";
        if (main == InputKeyInfo.VK_BACK) return SvgPrefix + "backspace";
        if (main == InputKeyInfo.VK_DELETE) return SvgPrefix + "delete";
        if (main == InputKeyInfo.VK_RETURN) return SvgPrefix + "enter";
        if (main == 0x74) return SvgPrefix + "refresh"; // F5
        if (main == InputKeyInfo.VK_MEDIA_PLAY_PAUSE) return SvgPrefix + "play-pause";
        if (main == InputKeyInfo.VK_VOLUME_UP) return SvgPrefix + "volume-2";
        if (main == InputKeyInfo.VK_VOLUME_DOWN) return SvgPrefix + "volume-1";
        if (main == InputKeyInfo.VK_VOLUME_MUTE) return SvgPrefix + "volume-x";
        if (main == InputKeyInfo.VK_LEFT) return SvgPrefix + "arrow-left";
        if (main == InputKeyInfo.VK_RIGHT) return SvgPrefix + "arrow-right";
        if (main == InputKeyInfo.VK_UP) return SvgPrefix + "arrow-up";
        if (main == InputKeyInfo.VK_DOWN) return SvgPrefix + "arrow-down";

        return "";
    }

    public static string GetReadableIconBadge(string? icon)
    {
        if (string.IsNullOrWhiteSpace(icon)) return "";
        if (icon.StartsWith(SvgPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var e = FindByKey(icon);
            return e != null ? $"[{Services.Loc.T(e.NameZh, e.NameEn)}]" : icon;
        }
        return icon;
    }

    private static string ResolveLegacyKey(string? label, string? icon)
    {
        string i = icon?.Trim() ?? "";
        string l = label?.Trim() ?? "";

        if (!string.IsNullOrEmpty(l) && ByKey.ContainsKey(l)) return l;
        if (!string.IsNullOrEmpty(i) && ByKey.ContainsKey(i)) return i;

        if (i is "🎤" or "🎙" || l.Contains("语音")) return "mic";
        if (i == "⌫" || l == "退格") return "backspace";
        if (i == "⌦" || l == "删除") return "delete";
        if (i == "✥" || l.Contains("方向") || l.Contains("轨迹")) return "trackball";
        if (i == "✎" || l == "编辑") return "edit";
        if (i == "⊞" || l == "窗口" || l == "选窗口" || l == "任务视图") return "window";
        if (i == "⧉" || l == "复制") return "copy";
        if (i == "📋" || l == "粘贴") return "paste";
        if (i == "▣" || l == "全选") return "selectall";
        if (i == "↩" || l == "撤销") return "undo";
        if (i == "↪" || l == "重做") return "redo";
        if (i == "✂" || l == "剪切") return "cut";
        if (i == "↵" || l == "回车") return "enter";
        if (i == "⬚" || l == "截屏") return "screenshot";
        if (i == "⇄" || l == "切窗口" || l == "切最近") return "switchwin";
        if (i is "✕" or "✖" || l == "关标签") return "close";
        if (i == "⤢" || l == "最大化") return "maximize";
        if (i == "⤡" || l == "最小化") return "minimize";
        if (i == "▭" || l == "回桌面") return "desktop";
        if (i == "↻" || l == "刷新") return "refresh";
        if (i == "🌐" || l == "网页") return "web";
        if (i == "❖") return "folder";
        if (i == "🔒") return "lock";
        if (i == "🔓") return "unlock";
        if (i == "💾" || l == "保存") return "save";
        if (i == "🔍" || l == "查找") return "search";
        if (i == "⏯" || l == "播放/停") return "play-pause";
        if (i == "🔊" || l == "音量+") return "volume-2";
        if (i == "🔉" || l == "音量-") return "volume-1";
        if (i == "🔇" || l == "静音") return "volume-x";
        if (i == "＋" || l == "新标签") return "plus";
        if (i == "⊗" || l == "关程序") return "exit";
        if (i == "中" || l == "切换输入法") return "languages";
        if (i is "◫" or "◉") return "mouse";
        return "";
    }
}
