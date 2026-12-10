using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using ThumbBar.Controls;
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;
using WpfMessageBox = System.Windows.MessageBox;
using AppThemeMode = ThumbBar.Models.ThemeMode;

namespace ThumbBar.Views;

public partial class SettingsWindow : Window
{
    public const string AuthorDisplayName = "waterfall (@water-fall-lu)";
    public const string AuthorUrl = "https://github.com/water-fall-lu";
    public const string RepoUrl = "https://github.com/water-fall-lu/ThumbBar";
    public const string BuyMeACoffeeUrl = "https://buymeacoffee.com/waterfall";

    private readonly ConfigService _configService;
    private readonly SceneResolver _sceneResolver;
    private readonly InputEngine _inputEngine;
    private readonly DisplayManager _displayManager;
    private readonly ForegroundWatcher _foregroundWatcher;
    private readonly FloatingBarWindow _floatingBar;

    private bool _suppressUiEvents;

    public SettingsWindow(
        ConfigService configService,
        SceneResolver sceneResolver,
        InputEngine inputEngine,
        DisplayManager displayManager,
        ForegroundWatcher foregroundWatcher,
        FloatingBarWindow floatingBar)
    {
        InitializeComponent();
        _configService = configService;
        _sceneResolver = sceneResolver;
        _inputEngine = inputEngine;
        _displayManager = displayManager;
        _foregroundWatcher = foregroundWatcher;
        _floatingBar = floatingBar;

        ApplyLocalization();
        LoadAllTabs();
    }

    private void OnNavChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || sender is not System.Windows.Controls.RadioButton rb) return;
        string tag = rb.Tag?.ToString() ?? "Scenes";
        PageScenes.Visibility = tag == "Scenes" ? Visibility.Visible : Visibility.Collapsed;
        PageScreens.Visibility = tag == "Screens" ? Visibility.Visible : Visibility.Collapsed;
        PageGeneral.Visibility = tag == "General" ? Visibility.Visible : Visibility.Collapsed;
        PageAbout.Visibility = tag == "About" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyLocalization()
    {
        Title = Loc.T("ThumbBar 设置", "ThumbBar Settings");

        NavScenes.Content = Loc.T("场景与按键", "Scenes & Keys");
        NavScreens.Content = Loc.T("屏幕与手感", "Displays & Sizing");
        NavGeneral.Content = Loc.T("引擎与通用", "Input & General");
        NavAbout.Content = Loc.T("关于与赞赏", "About & Support");
        SidebarFooterText.Text = Loc.T("v0.0.2 · MIT 开源", "v0.0.2 · MIT License");

        // Page 1: Scenes
        LblScenesHeader.Text = Loc.T("场景与公共模板库", "Scenes & Templates");
        BtnNewApp.Content = Loc.T("+ 空白应用", "+ App Scene");
        BtnNewTpl.Content = Loc.T("+ 公共模板", "+ Template");
        BtnCloneScene.Content = Loc.T("复制场景", "Duplicate");
        BtnDeleteScene.Content = Loc.T("删除", "Delete");
        LblSceneName.Text = Loc.T("场景名称：", "Scene Name:");
        LblProcessNames.Text = Loc.T("绑定进程 (.exe，逗号分隔)：", "Bound Processes (.exe, comma-separated):");
        BtnPickWindow.Content = Loc.T("拾取活跃窗口", "Pick Window");
        LblOuterBar.Text = Loc.T("外侧条排布（按钮 / 圆弧分组 / 同步引用块）", "Outer Bar Items (Keys / Arc Folders / Synced Blocks)");
        BtnAddAction.Content = Loc.T("+ 按钮", "+ Key");
        BtnAddFolder.Content = Loc.T("+ 圆弧分组", "+ Arc Folder");
        BtnAddRef.Content = Loc.T("+ 同步引用", "+ Synced Ref");
        BtnEditEntry.Content = Loc.T("编辑", "Edit");
        DetachRefBtn.Content = Loc.T("转为独立副本", "Detach Copy");
        BtnBatchPush.Content = Loc.T("批量推送", "Push to Scenes");
        BtnDelEntry.Content = Loc.T("删除", "Delete");
        LblFolderName.Text = Loc.T("组名:", "Name:");
        BtnPickFolderIcon.Content = Loc.T("选图标", "Icon");
        BtnAddFolderItem.Content = Loc.T("+ 组内按钮", "+ Add Key");
        BtnEditFolderItem.Content = Loc.T("编辑", "Edit");
        BtnDelFolderItem.Content = Loc.T("删除", "Del");
        LblSyncHint.Text = Loc.T(
            "提示：同步引用块会自动随源场景实时更新，不可在中间插按钮，可在其前面或后面自由添加本软件专属按键。",
            "Tip: Synced Reference blocks stay live-linked to their source scene. Add app-specific buttons before or after them, or detach into an editable copy anytime.");

        // Page 2: Screens
        LblScreensHeader.Text = Loc.T("已识别屏幕档案", "Display Profiles");
        BtnRescanScreens.Content = Loc.T("重新扫描当前显示器", "Rescan Displays");
        LblScreenAlias.Text = Loc.T("屏幕别名：", "Display Alias:");
        AutoHideScreenCheck.Content = Loc.T("在此屏幕上完全隐藏 ThumbBar（例如笔记本自带屏幕）", "Completely hide ThumbBar on this display (e.g. built-in laptop screen)");
        AutoCollapseScreenCheck.Content = Loc.T("自动收起模式（平时缩成细小条，滑出用完自动藏回，顶部带临时小锁）", "Auto-Collapse Mode (rest as slim edge tab, auto-hide after use with temp pin)");
        LblDockEdge.Text = Loc.T("停靠边缘：", "Dock Edge:");
        CbiEdgeRight.Content = Loc.T("屏幕右侧", "Right Edge");
        CbiEdgeLeft.Content = Loc.T("屏幕左侧", "Left Edge");
        BtnLaunchCalibration.Content = Loc.T("启动一笔画拇指舒适区校准", "Launch 1-Stroke Thumb Calibration");
        LblSizingHeader.Text = Loc.T("实时手感微调（拖动滑块，屏幕边缘悬浮条实时预览）", "Live Ergonomic Fine-Tuning");
        LblSliderBtn.Text = Loc.T("外侧按钮大小", "Outer Key Size");
        LblSliderArcBtn.Text = Loc.T("圆弧按钮大小", "Arc Key Size");
        LblSliderRadius.Text = Loc.T("圆弧展开半径", "Arc Radius");
        LblSliderSweep.Text = Loc.T("圆弧舒适角度", "Arc Sweep Angle");
        LblSliderStep.Text = Loc.T("圆弧按钮间隔", "Arc Item Spacing");
        LblSliderOpacity.Text = Loc.T("玻璃不透明度", "Glass Opacity");
        BtnCompact5Preset.Content = Loc.T("套用推荐 5 键紧凑参数", "Apply Compact 5-Key Preset");
        ClearPortraitBtn.Content = Loc.T("清除竖屏覆盖（恢复沿用横屏）", "Clear Portrait Override");

        // Page 3: General & Input Engine
        LblAppearanceHeader.Text = Loc.T("语言与外观", "Language & Appearance");
        LblLanguage.Text = Loc.T("界面语言：", "Language:");
        CbiLangAuto.Content = Loc.T("跟随 Windows 系统", "Follow System");
        LblThemeMode.Text = Loc.T("玻璃主题：", "Glass Theme:");
        CbiThemeAuto.Content = Loc.T("跟随 Windows 系统", "Follow System");
        CbiThemeLight.Content = Loc.T("浅色通透玻璃", "Light Glass");
        CbiThemeDark.Content = Loc.T("深色通透玻璃", "Dark Glass");

        LblEngineHeader.Text = Loc.T("按键注入引擎（双引擎架构）", "Key Injection Engine");
        LblEngineMode.Text = Loc.T("当前引擎：", "Active Engine:");
        CbiBackendSendInput.Content = Loc.T("标准硬件扫描码引擎 (SendInput，免驱动)", "Standard Hardware ScanCode (SendInput, Driverless)");
        CbiBackendHid.Content = Loc.T("驱动级 HID 引擎 (Interception 内核驱动)", "Driver-Level HID (Interception Kernel Driver)");
        LblHidSlot.Text = Loc.T("HID 硬件槽位：", "HID Device Slot:");
        BtnInstallHid.Content = Loc.T("一键安装内置驱动级 HID", "Install Built-in HID Driver");
        BtnUninstallHid.Content = Loc.T("一键卸载驱动", "Uninstall Driver");

        LblSystemHeader.Text = Loc.T("系统权限与启动", "Permissions & Startup");
        ElevateBtn.Content = Loc.T("以管理员身份重启", "Restart as Administrator");
        StartWithWindowsCheck.Content = Loc.T("开机自动启动 ThumbBar", "Launch ThumbBar at Windows startup");
        BtnOpenConfigDir.Content = Loc.T("打开配置文件目录 (config.json)", "Open Configuration Folder");

        // Page 4: About & Support
        LblAboutTagline.Text = Loc.T(
            "为 Windows 平板触屏与单手操作打造的轻量级侧边圆弧快捷键工具。",
            "A lightweight, ergonomic radial shortcut bar crafted for Windows touchscreens and one-handed tablet use.");
        LblAboutVersionKey.Text = Loc.T("当前版本", "Version");
        LblAboutAuthorKey.Text = Loc.T("项目作者", "Author");
        BtnOpenAuthor.Content = AuthorDisplayName;
        LblAboutLicenseKey.Text = Loc.T("开源协议", "License");
        LblAboutRepoKey.Text = Loc.T("开源主页", "Repository");
        BtnOpenGitHub.Content = RepoUrl.Replace("https://", "");
        LblAboutCredits.Text = Loc.T(
            "致谢：可选驱动级 HID 模式集成了 oblitum 开源的 Interception 驱动接口。ThumbBar 100% 本地离线运行、零广告、零遥测，欢迎提交 Issue 与 Pull Request！",
            "Credits: Optional kernel-level HID injection integrates the open-source Interception driver by oblitum. ThumbBar runs 100% offline with zero ads or telemetry. Issues and PRs are welcome!");

        LblSupportHeader.Text = Loc.T("赞赏支持", "Support & Tips");
        LblSupportDesc.Text = Loc.T(
            "ThumbBar 永久免费、MIT 开源、零广告。如果它让你的 Windows 平板或触屏更顺手，欢迎自愿请作者喝杯咖啡（100% 自愿无偿赞赏，不附带额外付费服务或权益）：",
            "ThumbBar is completely free, open-source (MIT), and ad-free. If it makes using your Windows tablet or touchscreen more enjoyable, voluntary tips are always appreciated (100% voluntary with no paid perks or obligations):");
        BtnBuyMeACoffee.Content = Loc.T("☕ Buy Me a Coffee 赞赏", "☕ Buy Me a Coffee");
        BtnOpenGitHubCard.Content = Loc.T("前往 GitHub 仓库", "Open GitHub Repo");
        LblQrWeChat.Text = Loc.T("微信赞赏码", "WeChat Tip QR");
        LblQrWeChatSub.Text = Loc.T("waterfall 的赞赏码 · 点击放大", "waterfall · Click to enlarge");
    }

    private void LoadAllTabs()
    {
        RefreshScenesList();
        RefreshScreensList();
        LoadGeneralTab();
    }

    // ==================== PAGE 1: SCENES & ENTRIES ====================

    private SceneProfile? SelectedScene => ScenesListBox.SelectedItem is ListBoxItem lbi ? lbi.Tag as SceneProfile : null;
    private SceneEntry? SelectedEntry => EntriesListBox.SelectedItem is ListBoxItem lbi ? lbi.Tag as SceneEntry : null;

    private void RefreshScenesList(string? selectSceneId = null)
    {
        string? keepId = selectSceneId ?? SelectedScene?.Id;
        _suppressUiEvents = true;
        ScenesListBox.Items.Clear();

        foreach (var scene in _configService.Config.Scenes)
        {
            string tag = scene.Kind switch
            {
                SceneKind.GlobalDefault => Loc.T("[全局]", "[Global]"),
                SceneKind.SharedTemplate => Loc.T("[模板]", "[Template]"),
                _ => Loc.T("[应用]", "[App]")
            };
            var item = new ListBoxItem { Content = $"{tag} {scene.Name}", Tag = scene };
            ScenesListBox.Items.Add(item);
            if (scene.Id == keepId) ScenesListBox.SelectedItem = item;
        }

        if (ScenesListBox.SelectedIndex < 0 && ScenesListBox.Items.Count > 0)
            ScenesListBox.SelectedIndex = 0;

        _suppressUiEvents = false;
        LoadSelectedSceneDetails();
    }

    private void OnSceneSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressUiEvents) LoadSelectedSceneDetails();
    }

    private void LoadSelectedSceneDetails()
    {
        var scene = SelectedScene;
        if (scene == null) return;

        _suppressUiEvents = true;
        SceneNameBox.Text = scene.Name;
        SceneKindBadge.Text = scene.Kind switch
        {
            SceneKind.GlobalDefault => Loc.T("全局默认场景", "Global Default"),
            SceneKind.SharedTemplate => Loc.T("公共模板块", "Shared Template"),
            _ => Loc.T("独立应用场景", "App-Specific Scene")
        };
        ProcessBindingRow.Visibility = scene.Kind == SceneKind.AppSpecific ? Visibility.Visible : Visibility.Collapsed;
        ProcessNamesBox.Text = string.Join(", ", scene.ProcessNames);
        _suppressUiEvents = false;

        RefreshEntriesList();
    }

    private void RefreshEntriesList(string? selectEntryId = null)
    {
        var scene = SelectedScene;
        if (scene == null) return;

        string? keepId = selectEntryId ?? SelectedEntry?.Id;
        _suppressUiEvents = true;
        EntriesListBox.Items.Clear();

        foreach (var entry in scene.Entries)
        {
            string text;
            if (entry.Kind == SceneEntryKind.Action && entry.Action != null)
            {
                string keyInfo = entry.Action.Kind == ActionKind.DirectionTrackball
                    ? Loc.T("方向键", "Direction Pad")
                    : entry.Action.Kind == ActionKind.MouseClick
                        ? entry.Action.MouseAction.ToString()
                        : InputKeyInfo.FormatCombo(entry.Action.Keys);
                string iconBadge = VectorIconFactory.GetReadableIconBadge(entry.Action.Icon);
                text = $"{Loc.T("[按键]", "[Key]")} {(string.IsNullOrEmpty(iconBadge) ? "" : iconBadge + " ")}{entry.Action.Label}  ({keyInfo})";
            }
            else if (entry.Kind == SceneEntryKind.Folder)
            {
                string fBadge = VectorIconFactory.GetReadableIconBadge(entry.FolderIcon);
                text = $"{Loc.T("[圆弧分组]", "[Arc]")} {(string.IsNullOrEmpty(fBadge) ? "" : fBadge + " ")}{entry.FolderName}  ({entry.FolderItems.Count})";
            }
            else
            {
                var target = _configService.Config.Scenes.FirstOrDefault(s => s.Id == entry.ReferencedSceneId);
                int count = target != null ? _sceneResolver.FlattenEntries(_configService.Config, target).Count : 0;
                text = $"{Loc.T("[同步引用]", "[Synced]")} {(target?.Name ?? Loc.T("已删除", "Deleted"))}  ({count})";
            }

            var item = new ListBoxItem { Content = text, Tag = entry };
            EntriesListBox.Items.Add(item);
            if (entry.Id == keepId) EntriesListBox.SelectedItem = item;
        }

        _suppressUiEvents = false;
        LoadSelectedEntrySubPanel();
    }

    private void OnEntrySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressUiEvents) LoadSelectedEntrySubPanel();
    }

    private void LoadSelectedEntrySubPanel()
    {
        var entry = SelectedEntry;
        DetachRefBtn.Visibility = entry?.Kind == SceneEntryKind.SceneReference ? Visibility.Visible : Visibility.Collapsed;

        if (entry?.Kind == SceneEntryKind.Folder)
        {
            SubPanelTitle.Text = Loc.T($"圆弧分组：{entry.FolderName}", $"Arc Folder: {entry.FolderName}");
            FolderEditorPanel.Visibility = Visibility.Visible;
            SubPanelHintText.Visibility = Visibility.Collapsed;

            _suppressUiEvents = true;
            FolderNameBox.Text = entry.FolderName;
            FolderIconBox.Text = entry.FolderIcon;
            RefreshFolderItemsList();
            _suppressUiEvents = false;
        }
        else if (entry?.Kind == SceneEntryKind.SceneReference)
        {
            SubPanelTitle.Text = Loc.T("同步引用块", "Synced Reference Block");
            FolderEditorPanel.Visibility = Visibility.Collapsed;
            SubPanelHintText.Visibility = Visibility.Visible;
            var target = _configService.Config.Scenes.FirstOrDefault(s => s.Id == entry.ReferencedSceneId);
            SubPanelHintText.Text = Loc.T(
                $"此块实时联动「{target?.Name ?? "未知"}」。\n\n• 修改源场景时，此处会自动同步。\n• 可在本块前面或后面自由添加专属按键/分组。\n• 如需单独拆开修改，请点击「转为独立副本」。",
                $"Live-linked to \"{target?.Name ?? "Unknown"}\".\n\n• Changes to the source scene sync automatically.\n• Add custom keys/folders before or after this block.\n• Click \"Detach Copy\" to convert into independent items.");
        }
        else
        {
            SubPanelTitle.Text = Loc.T("详情面板", "Inspector");
            FolderEditorPanel.Visibility = Visibility.Collapsed;
            SubPanelHintText.Visibility = Visibility.Visible;
            SubPanelHintText.Text = Loc.T(
                "双击按键可直接编辑快捷键；选中「圆弧分组」可在此管理组内按钮；选中「同步引用」可一键转为独立副本。",
                "Double-click any key to edit its shortcut. Select an Arc Folder to manage its buttons, or a Synced Reference to detach it.");
        }
    }

    private void RefreshFolderItemsList(int selectIndex = -1)
    {
        FolderItemsListBox.Items.Clear();
        var folder = SelectedEntry;
        if (folder == null || folder.Kind != SceneEntryKind.Folder) return;

        foreach (var act in folder.FolderItems)
        {
            string desc = act.Kind == ActionKind.DirectionTrackball ? Loc.T("方向键", "Direction Pad")
                        : act.Kind == ActionKind.MouseClick ? act.MouseAction.ToString()
                        : InputKeyInfo.FormatCombo(act.Keys);
            string actBadge = VectorIconFactory.GetReadableIconBadge(act.Icon);
            FolderItemsListBox.Items.Add(new ListBoxItem { Content = $"{(string.IsNullOrEmpty(actBadge) ? "" : actBadge + " ")}{act.Label}  ({desc})", Tag = act });
        }

        if (selectIndex >= 0 && selectIndex < FolderItemsListBox.Items.Count)
            FolderItemsListBox.SelectedIndex = selectIndex;
    }

    private void OnSceneMetaChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || SelectedScene == null) return;
        SelectedScene.Name = string.IsNullOrWhiteSpace(SceneNameBox.Text) ? Loc.T("未命名场景", "Untitled") : SceneNameBox.Text.Trim();
        if (SelectedScene.Kind == SceneKind.AppSpecific)
        {
            SelectedScene.ProcessNames = ProcessNamesBox.Text
                .Split(new[] { ',', '，', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        _configService.Save();
        RefreshScenesList(SelectedScene.Id);
    }

    private void OnNewAppSceneClick(object sender, RoutedEventArgs e)
    {
        var scene = new SceneProfile
        {
            Name = Loc.T($"应用场景 {_configService.Config.Scenes.Count + 1}", $"App Scene {_configService.Config.Scenes.Count + 1}"),
            Kind = SceneKind.AppSpecific
        };
        _configService.Config.Scenes.Add(scene);
        _configService.Save();
        RefreshScenesList(scene.Id);
    }

    private void OnNewTemplateSceneClick(object sender, RoutedEventArgs e)
    {
        int n = _configService.Config.Scenes.Count(s => s.Kind == SceneKind.SharedTemplate) + 1;
        var tpl = new SceneProfile
        {
            Name = Loc.T($"公共模板 {n}", $"Template {n}"),
            Kind = SceneKind.SharedTemplate
        };
        _configService.Config.Scenes.Add(tpl);
        _configService.Save();
        RefreshScenesList(tpl.Id);
    }

    private void OnCloneSceneClick(object sender, RoutedEventArgs e)
    {
        if (SelectedScene == null) return;
        var kind = SelectedScene.Kind == SceneKind.SharedTemplate ? SceneKind.SharedTemplate : SceneKind.AppSpecific;
        var clone = SelectedScene.Clone($"{SelectedScene.Name}{Loc.T(" - 副本", " (Copy)")}", kind);
        _configService.Config.Scenes.Add(clone);
        _configService.Save();
        RefreshScenesList(clone.Id);
    }

    private void OnDeleteSceneClick(object sender, RoutedEventArgs e)
    {
        var scene = SelectedScene;
        if (scene == null) return;
        if (scene.Kind == SceneKind.GlobalDefault)
        {
            WpfMessageBox.Show(Loc.T("全局默认场景不可删除。", "The Global Default scene cannot be deleted."), "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _configService.Config.Scenes.Remove(scene);
        foreach (var s in _configService.Config.Scenes)
            s.Entries.RemoveAll(en => en.Kind == SceneEntryKind.SceneReference && en.ReferencedSceneId == scene.Id);
        _configService.Save();
        RefreshScenesList();
    }

    private void OnPickActiveWindowClick(object sender, RoutedEventArgs e)
    {
        var scene = SelectedScene;
        if (scene == null || scene.Kind != SceneKind.AppSpecific) return;

        var recent = _foregroundWatcher.GetRecentApps().ToList();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(p.MainWindowTitle))
                {
                    string exe = p.ProcessName + ".exe";
                    if (!recent.Any(r => string.Equals(r.ProcessName, exe, StringComparison.OrdinalIgnoreCase)))
                        recent.Add(new ActiveAppInfo(exe, p.MainWindowTitle, DateTime.Now));
                }
            }
            catch { }
        }

        var dlg = new Window
        {
            Title = Loc.T("选择要绑定的应用进程", "Pick Running Application"),
            Width = 460, Height = 420,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = System.Windows.Media.Brushes.White
        };

        var lb = new System.Windows.Controls.ListBox { Margin = new Thickness(12) };
        foreach (var app in recent)
            lb.Items.Add(new ListBoxItem { Content = $"{app.ProcessName}  —  {app.WindowTitle}", Tag = app.ProcessName });

        var okBtn = new System.Windows.Controls.Button
        {
            Content = Loc.T("绑定选中进程", "Bind Process"),
            Style = (Style)FindResource("PrimaryBtn"),
            Margin = new Thickness(12, 0, 12, 12),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };
        okBtn.Click += (_, _) => { dlg.DialogResult = true; dlg.Close(); };
        lb.MouseDoubleClick += (_, _) => { if (lb.SelectedItem != null) { dlg.DialogResult = true; dlg.Close(); } };

        var dock = new DockPanel();
        DockPanel.SetDock(okBtn, Dock.Bottom);
        dock.Children.Add(okBtn);
        dock.Children.Add(lb);
        dlg.Content = dock;

        if (dlg.ShowDialog() == true && lb.SelectedItem is ListBoxItem sel && sel.Tag is string proc)
        {
            if (!scene.ProcessNames.Any(p => string.Equals(p, proc, StringComparison.OrdinalIgnoreCase)))
                scene.ProcessNames.Add(proc);
            ProcessNamesBox.Text = string.Join(", ", scene.ProcessNames);
            _configService.Save();
        }
    }

    private void OnAddActionEntryClick(object sender, RoutedEventArgs e)
    {
        if (SelectedScene == null) return;
        var dlg = new ActionEditorDialog { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            var entry = new SceneEntry { Kind = SceneEntryKind.Action, Action = dlg.ResultAction };
            SelectedScene.Entries.Add(entry);
            _configService.Save();
            RefreshEntriesList(entry.Id);
        }
    }

    private void OnAddFolderEntryClick(object sender, RoutedEventArgs e)
    {
        if (SelectedScene == null) return;
        var entry = new SceneEntry
        {
            Kind = SceneEntryKind.Folder,
            FolderName = Loc.T("新分组", "Folder"),
            FolderIcon = "❖",
            FolderItems = new List<ActionItem>
            {
                PresetLibrary.CreateByLabel("复制"),
                PresetLibrary.CreateByLabel("粘贴")
            }
        };
        SelectedScene.Entries.Add(entry);
        _configService.Save();
        RefreshEntriesList(entry.Id);
    }

    private void OnAddReferenceEntryClick(object sender, RoutedEventArgs e)
    {
        var scene = SelectedScene;
        if (scene == null) return;

        var candidates = _configService.Config.Scenes
            .Where(s => !_sceneResolver.WouldCreateCycle(_configService.Config, scene.Id, s.Id))
            .ToList();

        if (candidates.Count == 0)
        {
            WpfMessageBox.Show(
                Loc.T("当前没有可供同步引用的其他场景（已自动排除循环引用）。", "No eligible scenes available to reference (cyclic references are prevented)."),
                "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new Window
        {
            Title = Loc.T("插入同步引用块", "Insert Synced Reference Block"),
            Width = 400, Height = 340,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var lb = new System.Windows.Controls.ListBox { Margin = new Thickness(12) };
        foreach (var c in candidates)
        {
            string prefix = c.Kind == SceneKind.GlobalDefault ? Loc.T("[全局]", "[Global]")
                          : c.Kind == SceneKind.SharedTemplate ? Loc.T("[模板]", "[Template]")
                          : Loc.T("[应用]", "[App]");
            lb.Items.Add(new ListBoxItem { Content = $"{prefix} {c.Name}", Tag = c });
        }
        if (lb.Items.Count > 0) lb.SelectedIndex = 0;

        var ok = new System.Windows.Controls.Button
        {
            Content = Loc.T("插入同步引用", "Insert Reference"),
            Style = (Style)FindResource("PrimaryBtn"),
            Margin = new Thickness(12, 0, 12, 12),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };
        ok.Click += (_, _) => { dlg.DialogResult = true; dlg.Close(); };

        var dock = new DockPanel();
        DockPanel.SetDock(ok, Dock.Bottom);
        dock.Children.Add(ok);
        dock.Children.Add(lb);
        dlg.Content = dock;

        if (dlg.ShowDialog() == true && lb.SelectedItem is ListBoxItem lbi && lbi.Tag is SceneProfile target)
        {
            var entry = new SceneEntry { Kind = SceneEntryKind.SceneReference, ReferencedSceneId = target.Id };
            scene.Entries.Add(entry);
            _configService.Save();
            RefreshEntriesList(entry.Id);
        }
    }

    private void OnDetachRefClick(object sender, RoutedEventArgs e)
    {
        if (SelectedScene == null || SelectedEntry == null) return;
        if (_sceneResolver.DetachReferenceToCopy(_configService.Config, SelectedScene, SelectedEntry.Id))
        {
            _configService.Save();
            RefreshEntriesList();
        }
    }

    private void OnBatchPushEntryClick(object sender, RoutedEventArgs e)
    {
        var scene = SelectedScene;
        var entry = SelectedEntry;
        if (scene == null || entry == null || entry.Kind == SceneEntryKind.SceneReference)
        {
            WpfMessageBox.Show(Loc.T("请先选中一个按键或圆弧分组，再批量推送到其他场景。", "Select a key or arc folder first to push to other scenes."), "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var others = _configService.Config.Scenes.Where(s => s.Id != scene.Id).ToList();
        if (others.Count == 0)
        {
            WpfMessageBox.Show(Loc.T("暂无其他场景可推送。", "No other scenes available."), "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new Window
        {
            Title = Loc.T("批量推送到多个场景", "Batch Push to Scenes"),
            Width = 380, Height = 360,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var checks = new List<System.Windows.Controls.CheckBox>();
        var stack = new StackPanel { Margin = new Thickness(14) };
        stack.Children.Add(new TextBlock { Text = Loc.T("勾选要同步添加该项的目标场景：", "Select target scenes to add a copy:"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });

        foreach (var o in others)
        {
            var cb = new System.Windows.Controls.CheckBox { Content = o.Name, Tag = o.Id, Margin = new Thickness(0, 4, 0, 4) };
            checks.Add(cb);
            stack.Children.Add(cb);
        }

        var ok = new System.Windows.Controls.Button
        {
            Content = Loc.T("确定批量添加", "Push Selected"),
            Style = (Style)FindResource("PrimaryBtn"),
            Margin = new Thickness(14),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };
        ok.Click += (_, _) => { dlg.DialogResult = true; dlg.Close(); };

        var dock = new DockPanel();
        DockPanel.SetDock(ok, Dock.Bottom);
        dock.Children.Add(ok);
        dock.Children.Add(new ScrollViewer { Content = stack });
        dlg.Content = dock;

        if (dlg.ShowDialog() == true)
        {
            var ids = checks.Where(c => c.IsChecked == true).Select(c => c.Tag?.ToString() ?? "").Where(id => !string.IsNullOrEmpty(id)).ToList();
            int pushed = _sceneResolver.BatchPushEntryToScenes(_configService.Config, entry, ids);
            if (pushed > 0)
            {
                _configService.Save();
                WpfMessageBox.Show(Loc.T($"已成功添加到 {pushed} 个场景。", $"Added to {pushed} scene(s)."), "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }

    private void OnMoveEntryUpClick(object sender, RoutedEventArgs e) => MoveSelectedEntry(-1);
    private void OnMoveEntryDownClick(object sender, RoutedEventArgs e) => MoveSelectedEntry(1);

    private void MoveSelectedEntry(int delta)
    {
        if (SelectedScene == null || SelectedEntry == null) return;
        int idx = SelectedScene.Entries.IndexOf(SelectedEntry);
        int next = idx + delta;
        if (idx < 0 || next < 0 || next >= SelectedScene.Entries.Count) return;

        var entry = SelectedScene.Entries[idx];
        SelectedScene.Entries.RemoveAt(idx);
        SelectedScene.Entries.Insert(next, entry);
        _configService.Save();
        RefreshEntriesList(entry.Id);
    }

    private void OnEditEntryClick(object sender, RoutedEventArgs e) => EditSelectedEntry();
    private void OnEntryDoubleClick(object sender, MouseButtonEventArgs e) => EditSelectedEntry();

    private void EditSelectedEntry()
    {
        var entry = SelectedEntry;
        if (entry == null || entry.Kind != SceneEntryKind.Action || entry.Action == null) return;

        var dlg = new ActionEditorDialog(entry.Action) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            entry.Action = dlg.ResultAction;
            _configService.Save();
            RefreshEntriesList(entry.Id);
        }
    }

    private void OnDeleteEntryClick(object sender, RoutedEventArgs e)
    {
        if (SelectedScene == null || SelectedEntry == null) return;
        SelectedScene.Entries.Remove(SelectedEntry);
        _configService.Save();
        RefreshEntriesList();
    }

    private void OnPickFolderIconClick(object sender, RoutedEventArgs e)
    {
        if (SelectedEntry == null || SelectedEntry.Kind != SceneEntryKind.Folder) return;
        var picker = new IconPickerDialog(SelectedEntry.FolderIcon) { Owner = this };
        if (picker.ShowDialog() == true)
        {
            SelectedEntry.FolderIcon = string.IsNullOrWhiteSpace(picker.SelectedIconValue) ? "svg:folder" : picker.SelectedIconValue;
            FolderIconBox.Text = SelectedEntry.FolderIcon;
            _configService.Save();
            RefreshEntriesList(SelectedEntry.Id);
        }
    }

    private void OnFolderMetaChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || SelectedEntry == null || SelectedEntry.Kind != SceneEntryKind.Folder) return;
        SelectedEntry.FolderName = string.IsNullOrWhiteSpace(FolderNameBox.Text) ? Loc.T("分组", "Folder") : FolderNameBox.Text.Trim();
        SelectedEntry.FolderIcon = string.IsNullOrWhiteSpace(FolderIconBox.Text) ? "❖" : FolderIconBox.Text.Trim();
        _configService.Save();
        RefreshEntriesList(SelectedEntry.Id);
    }

    private void OnAddFolderItemClick(object sender, RoutedEventArgs e)
    {
        if (SelectedEntry == null || SelectedEntry.Kind != SceneEntryKind.Folder) return;
        var dlg = new ActionEditorDialog { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            SelectedEntry.FolderItems.Add(dlg.ResultAction);
            _configService.Save();
            RefreshEntriesList(SelectedEntry.Id);
            RefreshFolderItemsList(SelectedEntry.FolderItems.Count - 1);
        }
    }

    private void OnEditFolderItemClick(object sender, RoutedEventArgs e) => EditSelectedFolderItem();
    private void OnFolderItemDoubleClick(object sender, MouseButtonEventArgs e) => EditSelectedFolderItem();

    private void EditSelectedFolderItem()
    {
        if (SelectedEntry == null || SelectedEntry.Kind != SceneEntryKind.Folder) return;
        int idx = FolderItemsListBox.SelectedIndex;
        if (idx < 0 || idx >= SelectedEntry.FolderItems.Count) return;

        var dlg = new ActionEditorDialog(SelectedEntry.FolderItems[idx]) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            SelectedEntry.FolderItems[idx] = dlg.ResultAction;
            _configService.Save();
            RefreshFolderItemsList(idx);
        }
    }

    private void OnMoveFolderItemUpClick(object sender, RoutedEventArgs e) => MoveFolderItem(-1);
    private void OnMoveFolderItemDownClick(object sender, RoutedEventArgs e) => MoveFolderItem(1);

    private void MoveFolderItem(int delta)
    {
        if (SelectedEntry == null || SelectedEntry.Kind != SceneEntryKind.Folder) return;
        int idx = FolderItemsListBox.SelectedIndex;
        int next = idx + delta;
        if (idx < 0 || next < 0 || next >= SelectedEntry.FolderItems.Count) return;

        var item = SelectedEntry.FolderItems[idx];
        SelectedEntry.FolderItems.RemoveAt(idx);
        SelectedEntry.FolderItems.Insert(next, item);
        _configService.Save();
        RefreshFolderItemsList(next);
    }

    private void OnDeleteFolderItemClick(object sender, RoutedEventArgs e)
    {
        if (SelectedEntry == null || SelectedEntry.Kind != SceneEntryKind.Folder) return;
        int idx = FolderItemsListBox.SelectedIndex;
        if (idx < 0 || idx >= SelectedEntry.FolderItems.Count) return;
        SelectedEntry.FolderItems.RemoveAt(idx);
        _configService.Save();
        RefreshEntriesList(SelectedEntry.Id);
        RefreshFolderItemsList(Math.Min(idx, SelectedEntry.FolderItems.Count - 1));
    }

    // ==================== PAGE 2: SCREENS & ERGONOMICS ====================

    private ScreenProfile? SelectedScreen => ScreensListBox.SelectedItem is ListBoxItem lbi ? lbi.Tag as ScreenProfile : null;

    private void RefreshScreensList(string? selectFingerprint = null)
    {
        _floatingBar.RefreshDisplayAndLayout();
        var connected = _displayManager.GetMonitors();
        string? keepFp = selectFingerprint ?? SelectedScreen?.Fingerprint ?? _floatingBar.CurrentMonitor?.Fingerprint;

        _suppressUiEvents = true;
        ScreensListBox.Items.Clear();

        foreach (var sp in _configService.Config.Screens)
        {
            var live = connected.FirstOrDefault(m => string.Equals(m.Fingerprint, sp.Fingerprint, StringComparison.OrdinalIgnoreCase));
            string onlineMark = live != null ? "● " : "○ ";
            string hideMark = sp.AutoHideOnScreen ? Loc.T(" [自动隐藏]", " [Hidden]") : "";
            var item = new ListBoxItem { Content = $"{onlineMark}{sp.Alias}{hideMark}", Tag = sp };
            ScreensListBox.Items.Add(item);
            if (string.Equals(sp.Fingerprint, keepFp, StringComparison.OrdinalIgnoreCase))
                ScreensListBox.SelectedItem = item;
        }

        if (ScreensListBox.SelectedIndex < 0 && ScreensListBox.Items.Count > 0)
            ScreensListBox.SelectedIndex = 0;

        _suppressUiEvents = false;
        LoadSelectedScreenDetails();
    }

    private void OnRescanScreensClick(object sender, RoutedEventArgs e) => RefreshScreensList();
    private void OnScreenSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressUiEvents) LoadSelectedScreenDetails();
    }

    private void LoadSelectedScreenDetails()
    {
        var sp = SelectedScreen;
        if (sp == null) return;

        var live = _displayManager.GetMonitors().FirstOrDefault(m => m.Fingerprint == sp.Fingerprint);
        bool isPortrait = live?.IsPortrait ?? false;
        var sizing = sp.GetEffectiveSizing(isPortrait);

        _suppressUiEvents = true;
        ScreenFingerprintText.Text = Loc.T("设备指纹：", "Fingerprint: ") + sp.Fingerprint +
            (live != null
                ? $"  |  {(int)live.PhysicalBounds.Width}×{(int)live.PhysicalBounds.Height} @ {(int)Math.Round(live.DpiScale * 100)}%"
                : Loc.T("  |  未连接", "  |  Offline"));
        ScreenAliasBox.Text = sp.Alias;
        AutoHideScreenCheck.IsChecked = sp.AutoHideOnScreen;
        AutoCollapseScreenCheck.IsChecked = sp.AutoCollapseAfterUse;

        foreach (ComboBoxItem item in DockEdgeCombo.Items)
            if (item.Tag?.ToString() == sp.DockEdge.ToString())
                DockEdgeCombo.SelectedItem = item;

        S_ButtonSize.Value = Math.Clamp(sizing.ButtonSize, S_ButtonSize.Minimum, S_ButtonSize.Maximum);
        S_ArcButtonSize.Value = Math.Clamp(sizing.ArcButtonSize, S_ArcButtonSize.Minimum, S_ArcButtonSize.Maximum);
        S_ArcRadius.Value = Math.Clamp(sizing.ArcRadius, S_ArcRadius.Minimum, S_ArcRadius.Maximum);
        S_ArcSweep.Value = Math.Clamp(sizing.ArcSweepAngleDeg, S_ArcSweep.Minimum, S_ArcSweep.Maximum);
        S_ArcStep.Value = Math.Clamp(sizing.ArcItemStepDeg, S_ArcStep.Minimum, S_ArcStep.Maximum);
        S_Opacity.Value = Math.Clamp(sizing.SurfaceOpacity, S_Opacity.Minimum, S_Opacity.Maximum);
        UpdateSizingLabels(sizing);

        PortraitStatusText.Text = sp.HasPortraitOverride
            ? Loc.T("竖屏：已保存独立手感", "Portrait: Custom override active")
            : Loc.T("竖屏：默认沿用横屏手感", "Portrait: Inherits landscape sizing");
        ClearPortraitBtn.Visibility = sp.HasPortraitOverride ? Visibility.Visible : Visibility.Collapsed;

        _suppressUiEvents = false;
    }

    private void UpdateSizingLabels(SizingProfile s)
    {
        L_ButtonSize.Text = $"{s.ButtonSize:0}px";
        L_ArcButtonSize.Text = $"{s.ArcButtonSize:0}px";
        L_ArcRadius.Text = $"{s.ArcRadius:0}px";
        L_ArcSweep.Text = $"{s.ArcSweepAngleDeg:0}°";
        L_ArcStep.Text = $"{s.ArcItemStepDeg:0}°";
        L_Opacity.Text = $"{(int)Math.Round(s.SurfaceOpacity * 100)}%";
    }

    private void OnScreenSettingChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || SelectedScreen == null) return;
        SelectedScreen.Alias = string.IsNullOrWhiteSpace(ScreenAliasBox.Text) ? SelectedScreen.Fingerprint : ScreenAliasBox.Text.Trim();
        SelectedScreen.AutoHideOnScreen = AutoHideScreenCheck.IsChecked == true;
        SelectedScreen.AutoCollapseAfterUse = AutoCollapseScreenCheck.IsChecked == true;
        _configService.Save();
        RefreshScreensList(SelectedScreen.Fingerprint);
    }

    private void OnScreenComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || SelectedScreen == null) return;
        if (DockEdgeCombo.SelectedItem is ComboBoxItem ci && Enum.TryParse<DockEdge>(ci.Tag?.ToString(), out var edge))
        {
            SelectedScreen.DockEdge = edge;
            _configService.Save();
        }
    }

    private void OnSizingSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || SelectedScreen == null || !IsLoaded) return;

        var live = _displayManager.GetMonitors().FirstOrDefault(m => m.Fingerprint == SelectedScreen.Fingerprint);
        bool isPortrait = live?.IsPortrait ?? false;
        var targetSizing = isPortrait && SelectedScreen.PortraitSizingOverride != null
            ? SelectedScreen.PortraitSizingOverride
            : SelectedScreen.Sizing;

        targetSizing.ButtonSize = Math.Round(S_ButtonSize.Value);
        targetSizing.ArcButtonSize = Math.Round(S_ArcButtonSize.Value);
        targetSizing.ArcRadius = Math.Round(S_ArcRadius.Value);
        targetSizing.ArcSweepAngleDeg = Math.Round(S_ArcSweep.Value);
        targetSizing.ArcItemStepDeg = Math.Round(S_ArcStep.Value);
        targetSizing.SurfaceOpacity = Math.Round(S_Opacity.Value, 2);

        UpdateSizingLabels(targetSizing);
        _configService.Save();
    }

    private void OnApplyCompact5PresetClick(object sender, RoutedEventArgs e)
    {
        if (SelectedScreen == null) return;
        var live = _displayManager.GetMonitors().FirstOrDefault(m => m.Fingerprint == SelectedScreen.Fingerprint);
        bool isPortrait = live?.IsPortrait ?? false;
        var targetSizing = isPortrait && SelectedScreen.PortraitSizingOverride != null
            ? SelectedScreen.PortraitSizingOverride
            : SelectedScreen.Sizing;

        targetSizing.ArcButtonSize = 38;
        targetSizing.ArcRadius = 168;
        targetSizing.ArcSweepAngleDeg = 78;
        targetSizing.ArcItemStepDeg = 15;

        _configService.Save();
        LoadSelectedScreenDetails();
    }

    private void OnClearPortraitOverrideClick(object sender, RoutedEventArgs e)
    {
        if (SelectedScreen == null) return;
        SelectedScreen.PortraitSizingOverride = null;
        SelectedScreen.PortraitVerticalRatioOverride = null;
        _configService.Save();
        LoadSelectedScreenDetails();
    }

    private void OnLaunchCalibrationClick(object sender, RoutedEventArgs e)
    {
        var sp = SelectedScreen;
        if (sp == null) return;

        var monitor = _displayManager.GetMonitors().FirstOrDefault(m => m.Fingerprint == sp.Fingerprint)
                   ?? _floatingBar.CurrentMonitor
                   ?? _displayManager.GetMonitors().FirstOrDefault();
        if (monitor == null) return;

        var cal = new CalibrationWindow(monitor, sp);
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
            RefreshScreensList(sp.Fingerprint);
        }
    }

    // ==================== PAGE 3: INPUT ENGINE & GENERAL ====================

    private void LoadGeneralTab()
    {
        _suppressUiEvents = true;

        foreach (ComboBoxItem ci in LanguageModeCombo.Items)
            if (ci.Tag?.ToString() == _configService.Config.LanguageMode.ToString())
                LanguageModeCombo.SelectedItem = ci;

        foreach (ComboBoxItem ci in ThemeModeCombo.Items)
            if (ci.Tag?.ToString() == _configService.Config.ThemeMode.ToString())
                ThemeModeCombo.SelectedItem = ci;

        foreach (ComboBoxItem ci in InputBackendCombo.Items)
            if (ci.Tag?.ToString() == _configService.Config.InputBackend.ToString())
                InputBackendCombo.SelectedItem = ci;

        _inputEngine.SetPreferredInterceptionSlot(_configService.Config.PreferredInterceptionSlot);
        InterceptionSlotCombo.Items.Clear();
        var autoItem = new ComboBoxItem { Content = Loc.T("自动优选（本地物理 USB/HID · 远程 RDP 键盘）", "Auto-select (USB/HID locally · active RDP remotely)"), Tag = 0 };
        InterceptionSlotCombo.Items.Add(autoItem);
        ComboBoxItem selectedSlotItem = autoItem;
        foreach (var slot in _inputEngine.InterceptionSlots)
        {
            var item = new ComboBoxItem { Content = slot.FriendlyLabel, Tag = slot.Slot };
            InterceptionSlotCombo.Items.Add(item);
            if (_configService.Config.PreferredInterceptionSlot == slot.Slot)
                selectedSlotItem = item;
        }
        InterceptionSlotCombo.SelectedItem = selectedSlotItem;

        InterceptionStatusText.Text = Loc.T("驱动级 HID 状态：", "HID Driver Status: ") + _inputEngine.InterceptionStatus;

        bool isAdmin = Win32.IsRunningAsAdministrator();
        AdminStatusText.Text = isAdmin
            ? Loc.T("当前权限：管理员模式（支持高权限窗口）", "Privilege: Administrator (Elevated)")
            : Loc.T("当前权限：普通用户模式", "Privilege: Standard User");
        ElevateBtn.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;

        StartWithWindowsCheck.IsChecked = _configService.Config.StartWithWindows;
        _suppressUiEvents = false;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || !IsLoaded) return;
        if (LanguageModeCombo.SelectedItem is ComboBoxItem li && Enum.TryParse<LanguageMode>(li.Tag?.ToString(), out var lm))
        {
            _configService.Config.LanguageMode = lm;
            Loc.SetMode(lm);
            _configService.Save();
            ApplyLocalization();
            LoadAllTabs();
        }
    }

    private void OnGeneralSettingChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || !IsLoaded) return;

        if (ThemeModeCombo.SelectedItem is ComboBoxItem ti && Enum.TryParse<AppThemeMode>(ti.Tag?.ToString(), out var tm))
            _configService.Config.ThemeMode = tm;

        if (InputBackendCombo.SelectedItem is ComboBoxItem bi && Enum.TryParse<InputBackendMode>(bi.Tag?.ToString(), out var bm))
        {
            if (bm == InputBackendMode.InterceptionHidDriver && !_inputEngine.IsInterceptionAvailable)
            {
                WpfMessageBox.Show(
                    Loc.T("内核驱动尚未安装，请先点击「一键安装内置驱动级 HID」并重启电脑。", "Kernel HID driver is not installed yet. Click 'Install Built-in HID Driver' and reboot."),
                    "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            _configService.Config.InputBackend = bm;
        }

        _configService.Save();
    }

    private void OnInterceptionSlotChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || !IsLoaded) return;
        if (InterceptionSlotCombo.SelectedItem is ComboBoxItem ci && ci.Tag is int slot)
        {
            _configService.Config.PreferredInterceptionSlot = slot;
            _inputEngine.SetPreferredInterceptionSlot(slot);
            InterceptionStatusText.Text = Loc.T("驱动级 HID 状态：", "HID Driver Status: ") + _inputEngine.InterceptionStatus;
            _configService.Save();
        }
    }

    private void OnInstallInterceptionClick(object sender, RoutedEventArgs e)
    {
        var (started, _, msg) = InterceptionHidBackend.RunEmbeddedDriverInstaller(install: true);
        if (started)
        {
            _configService.Config.InputBackend = InputBackendMode.InterceptionHidDriver;
            _configService.Save();
            LoadGeneralTab();
        }
        WpfMessageBox.Show(msg, "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnUninstallInterceptionClick(object sender, RoutedEventArgs e)
    {
        var (started, _, msg) = InterceptionHidBackend.RunEmbeddedDriverInstaller(install: false);
        if (started)
        {
            _configService.Config.InputBackend = InputBackendMode.HardwareScanCodeSendInput;
            _configService.Save();
            LoadGeneralTab();
        }
        WpfMessageBox.Show(msg, "ThumbBar", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnElevateClick(object sender, RoutedEventArgs e) => Win32.RelaunchAsAdministrator();

    private void OnStartupCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents) return;
        bool enable = StartWithWindowsCheck.IsChecked == true;
        _configService.Config.StartWithWindows = enable;
        SetWindowsStartup(enable);
        _configService.Save();
    }

    private static void SetWindowsStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (key == null) return;
            if (enable && !string.IsNullOrEmpty(Environment.ProcessPath))
                key.SetValue("ThumbBar", $"\"{Environment.ProcessPath}\"");
            else
                key.DeleteValue("ThumbBar", throwOnMissingValue: false);
        }
        catch { }
    }

    private void OnOpenConfigFolderClick(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo { FileName = _configService.ConfigDirectory, UseShellExecute = true }); }
        catch { }
    }

    private void OnOpenGitHubClick(object sender, RoutedEventArgs e) => OpenExternalUrl(RepoUrl);
    private void OnOpenAuthorClick(object sender, RoutedEventArgs e) => OpenExternalUrl(AuthorUrl);
    private void OnOpenBuyMeACoffeeClick(object sender, RoutedEventArgs e) => OpenExternalUrl(BuyMeACoffeeUrl);

    private void OnWeChatQrClick(object sender, MouseButtonEventArgs e) =>
        ShowQrPreviewDialog(
            Loc.T("微信赞赏码 — waterfall", "WeChat Tip QR — waterfall"),
            "pack://application:,,,/Assets/wechat_donate.jpg",
            Loc.T("微信扫一扫 · 100% 自愿无偿赞赏，不附带额外付费服务或权益", "Scan with WeChat · 100% voluntary tip, no paid perks attached"));

    private void OnBmcQrClick(object sender, MouseButtonEventArgs e) =>
        ShowQrPreviewDialog(
            "Buy Me a Coffee — waterfall",
            "pack://application:,,,/Assets/buymeacoffee_qr.png",
            Loc.T("扫码或访问 buymeacoffee.com/waterfall · 100% 自愿无偿赞赏", "Scan or visit buymeacoffee.com/waterfall · 100% voluntary tip"));

    private void ShowQrPreviewDialog(string title, string packUri, string caption)
    {
        var img = new System.Windows.Controls.Image
        {
            Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(packUri)),
            Width = 280,
            Height = 280,
            Stretch = System.Windows.Media.Stretch.Uniform
        };
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(img, System.Windows.Media.BitmapScalingMode.HighQuality);

        var qrFrame = new Border
        {
            Background = System.Windows.Media.Brushes.White,
            Padding = new Thickness(14),
            CornerRadius = new CornerRadius(12),
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(226, 232, 240)),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            Child = img
        };

        var panel = new StackPanel { Margin = new Thickness(22), HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        panel.Children.Add(qrFrame);
        panel.Children.Add(new TextBlock
        {
            Text = caption,
            FontSize = 12.5,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(71, 85, 105)),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = 300,
            Margin = new Thickness(0, 14, 0, 0)
        });

        var dlg = new Window
        {
            Title = title,
            Owner = this,
            Width = 370,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 250, 252)),
            Content = panel
        };
        dlg.ShowDialog();
    }

    private static void OpenExternalUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
        catch { }
    }
}
