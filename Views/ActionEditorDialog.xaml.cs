using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ThumbBar.Controls;
using ThumbBar.Models;
using ThumbBar.Native;
using ThumbBar.Services;

namespace ThumbBar.Views;

public partial class ActionEditorDialog : Window
{
    private readonly ActionItem _working;
    private readonly bool _isNewAction;
    private readonly List<ushort> _selectedKeys = new();
    private readonly Dictionary<ushort, ToggleButton> _modifierToggles = new();
    private bool _isRecording;
    private bool _userPickedIconManually;

    public ActionItem ResultAction => _working;

    public ActionEditorDialog(ActionItem? existing = null)
    {
        InitializeComponent();
        _isNewAction = existing == null;
        _working = existing?.Clone(newId: false) ?? new ActionItem
        {
            Label = "",
            Icon = "",
            Kind = ActionKind.Shortcut
        };
        _selectedKeys.AddRange(_working.Keys);

        BuildTouchKeyGrids();
        BuildPresetsPanel();
        ApplyLocalization();
        LoadFromWorking();

        PreviewKeyDown += OnDialogPreviewKeyDown;
    }

    private void ApplyLocalization()
    {
        Title = Loc.T("配置按钮与快捷键", "Configure Key & Shortcut");
        LblName.Text = Loc.T("名称:", "Name:");
        LblIcon.Text = Loc.T("图标:", "Icon:");
        LblKind.Text = Loc.T("行为:", "Mode:");
        BtnPickSvgIcon.Content = Loc.T("选矢量图标", "Pick SVG");
        LabelPlaceholder.Text = Loc.T("留空自动用快捷键名", "Auto from shortcut");
        CbiKindShortcut.Content = Loc.T("普通快捷键 / 单键", "Shortcut / Single Key");
        CbiKindRepeat.Content = Loc.T("长按连发 (如退格/删除)", "Auto-Repeat Key (e.g. Backspace/Del)");
        CbiKindModLock.Content = Loc.T("修饰键长按锁定 (Ctrl/Shift/Alt)", "Modifier Hold-to-Lock (Ctrl/Shift/Alt)");
        CbiKindDirPad.Content = Loc.T("方向键（内侧弹出：1:1触控板 + 十字连发）", "Direction Key (Pop-out 1:1 Touchpad + D-Pad)");
        CbiKindMouse.Content = Loc.T("模拟鼠标右键 / 中键", "Mouse Right / Middle Click");
    }

    private void OnLabelTextChanged(object sender, TextChangedEventArgs e)
    {
        LabelPlaceholder.Visibility = string.IsNullOrWhiteSpace(LabelBox.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnIconTextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshIconPreview();
    }

    private void OnPickSvgIconClick(object sender, RoutedEventArgs e)
    {
        var picker = new IconPickerDialog(IconBox.Text) { Owner = this };
        if (picker.ShowDialog() == true)
        {
            _userPickedIconManually = true;
            IconBox.Text = picker.SelectedIconValue;
            RefreshIconPreview();
        }
    }

    private void RefreshIconPreview()
    {
        string iconVal = IconBox.Text?.Trim() ?? "";
        var darkBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 41, 59));
        var svg = VectorIconFactory.TryCreateIcon(LabelBox.Text, iconVal, 18, darkBrush);
        if (svg != null)
        {
            IconPreviewHost.Content = svg;
        }
        else if (!string.IsNullOrWhiteSpace(iconVal))
        {
            IconPreviewHost.Content = new TextBlock { Text = iconVal, FontSize = 14, Foreground = darkBrush };
        }
        else
        {
            IconPreviewHost.Content = new TextBlock { Text = "Aa", FontSize = 11.5, Foreground = System.Windows.Media.Brushes.SlateGray };
        }
    }

    private void LoadFromWorking()
    {
        LabelBox.Text = _working.Label;
        IconBox.Text = _working.Icon;
        HoldLockMsBox.Text = _working.HoldLockDurationMs.ToString();
        RepeatDelayBox.Text = _working.RepeatInitialDelayMs.ToString();
        RepeatIntervalBox.Text = _working.RepeatIntervalMs.ToString();
        SensitivityBox.Text = _working.TrackballSensitivity.ToString("0.0");

        foreach (ComboBoxItem item in KindCombo.Items)
        {
            if (item.Tag?.ToString() == _working.Kind.ToString())
            {
                KindCombo.SelectedItem = item;
                break;
            }
        }

        foreach (ComboBoxItem item in MouseActionCombo.Items)
        {
            if (item.Tag?.ToString() == _working.MouseAction.ToString())
            {
                MouseActionCombo.SelectedItem = item;
                break;
            }
        }
        if (MouseActionCombo.SelectedIndex < 0) MouseActionCombo.SelectedIndex = 0;

        SyncModifierToggleStates();
        RefreshComboDisplay();
        RefreshIconPreview();
        LabelPlaceholder.Visibility = string.IsNullOrWhiteSpace(LabelBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        UpdateVisibilityForKind();
    }

    private void BuildTouchKeyGrids()
    {
        var modifiers = new (string Label, ushort Vk)[]
        {
            ("左 Ctrl", InputKeyInfo.VK_LCONTROL),
            ("左 Shift", InputKeyInfo.VK_LSHIFT),
            ("左 Alt", InputKeyInfo.VK_LMENU),
            ("左 Win", InputKeyInfo.VK_LWIN),
            ("右 Alt", InputKeyInfo.VK_RMENU),
            ("右 Ctrl", InputKeyInfo.VK_RCONTROL),
            ("右 Shift", InputKeyInfo.VK_RSHIFT)
        };

        foreach (var (label, vk) in modifiers)
        {
            var tb = new ToggleButton
            {
                Content = label,
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 0, 6, 6),
                MinWidth = 68,
                Tag = vk
            };
            tb.Click += (_, _) =>
            {
                if (tb.IsChecked == true)
                {
                    if (!_selectedKeys.Contains(vk)) _selectedKeys.Insert(0, vk);
                }
                else
                {
                    _selectedKeys.Remove(vk);
                }
                RefreshComboDisplay();
            };
            _modifierToggles[vk] = tb;
            ModifierButtonsPanel.Children.Add(tb);
        }

        var specials = new (string Label, ushort Vk)[]
        {
            ("Backspace", InputKeyInfo.VK_BACK), ("Del", InputKeyInfo.VK_DELETE),
            ("Enter", InputKeyInfo.VK_RETURN), ("Esc", InputKeyInfo.VK_ESCAPE),
            ("Tab", InputKeyInfo.VK_TAB), ("Space", InputKeyInfo.VK_SPACE),
            ("←", InputKeyInfo.VK_LEFT), ("↑", InputKeyInfo.VK_UP),
            ("↓", InputKeyInfo.VK_DOWN), ("→", InputKeyInfo.VK_RIGHT),
            ("Home", InputKeyInfo.VK_HOME), ("End", InputKeyInfo.VK_END),
            ("PgUp", InputKeyInfo.VK_PRIOR), ("PgDn", InputKeyInfo.VK_NEXT),
            ("PrtSc", InputKeyInfo.VK_SNAPSHOT), ("播放/停", InputKeyInfo.VK_MEDIA_PLAY_PAUSE),
            ("音量+", InputKeyInfo.VK_VOLUME_UP), ("音量-", InputKeyInfo.VK_VOLUME_DOWN),
            ("静音", InputKeyInfo.VK_VOLUME_MUTE)
        };

        foreach (var (label, vk) in specials)
        {
            SpecialKeysPanel.Children.Add(CreateTouchKeyButton(label, vk));
        }

        for (char c = 'A'; c <= 'Z'; c++)
            AlphaNumKeysPanel.Children.Add(CreateTouchKeyButton(c.ToString(), (ushort)c));
        for (char c = '0'; c <= '9'; c++)
            AlphaNumKeysPanel.Children.Add(CreateTouchKeyButton(c.ToString(), (ushort)c));
        for (int f = 1; f <= 12; f++)
            AlphaNumKeysPanel.Children.Add(CreateTouchKeyButton($"F{f}", (ushort)(0x6F + f)));
    }

    private System.Windows.Controls.Button CreateTouchKeyButton(string label, ushort vk)
    {
        var btn = new System.Windows.Controls.Button
        {
            Content = label,
            Padding = new Thickness(9, 6, 9, 6),
            Margin = new Thickness(0, 0, 5, 5),
            MinWidth = 40,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(241, 245, 249)),
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(203, 213, 225)),
            BorderThickness = new Thickness(1)
        };
        btn.Click += (_, _) =>
        {
            // Keep selected modifiers, replace/set the primary non-modifier key
            _selectedKeys.RemoveAll(k => !InputKeyInfo.IsModifierKey(k));
            _selectedKeys.Add(vk);
            RefreshComboDisplay();
        };
        return btn;
    }

    private void BuildPresetsPanel()
    {
        var grouped = PresetLibrary.GetAll().GroupBy(p => p.Category);
        foreach (var group in grouped)
        {
            PresetsContainer.Children.Add(new TextBlock
            {
                Text = group.Key,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13.5,
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 41, 59)),
                Margin = new Thickness(0, 8, 0, 6)
            });

            var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var preset in group)
            {
                var p = preset.Template;
                string sub = p.Kind == ActionKind.DirectionTrackball ? "四向摇杆" :
                             p.Kind == ActionKind.MouseClick ? p.MouseAction.ToString() :
                             InputKeyInfo.FormatCombo(p.Keys);

                var btn = new System.Windows.Controls.Button
                {
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 8, 8),
                    Background = System.Windows.Media.Brushes.White,
                    BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(203, 213, 225)),
                    BorderThickness = new Thickness(1),
                    Content = new StackPanel
                    {
                        Orientation = System.Windows.Controls.Orientation.Horizontal,
                        Children =
                        {
                            new TextBlock { Text = p.Icon, FontSize = 15, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
                            new StackPanel
                            {
                                Children =
                                {
                                    new TextBlock { Text = p.Label, FontWeight = FontWeights.SemiBold, FontSize = 12.5 },
                                    new TextBlock { Text = sub, FontSize = 10.5, Foreground = System.Windows.Media.Brushes.SlateGray }
                                }
                            }
                        }
                    }
                };
                btn.Click += (_, _) => ApplyPreset(p);
                wrap.Children.Add(btn);
            }
            PresetsContainer.Children.Add(wrap);
        }
    }

    private void ApplyPreset(ActionItem preset)
    {
        _working.Label = preset.Label;
        _working.Icon = preset.Icon;
        _working.Kind = preset.Kind;
        _working.MouseAction = preset.MouseAction;
        _working.RepeatInitialDelayMs = preset.RepeatInitialDelayMs;
        _working.RepeatIntervalMs = preset.RepeatIntervalMs;
        _working.HoldLockDurationMs = preset.HoldLockDurationMs;
        _working.ComboHoldMs = preset.ComboHoldMs;
        _working.TrackballSensitivity = preset.TrackballSensitivity;

        _selectedKeys.Clear();
        _selectedKeys.AddRange(preset.Keys);
        LoadFromWorking();
    }

    private void SyncModifierToggleStates()
    {
        foreach (var (vk, tb) in _modifierToggles)
            tb.IsChecked = _selectedKeys.Contains(vk);
    }

    private void RefreshComboDisplay()
    {
        CurrentComboText.Text = _selectedKeys.Count > 0 ? InputKeyInfo.FormatCombo(_selectedKeys) : Loc.T("未设置", "Not Set");
        if (_selectedKeys.Count > 0)
        {
            string shortName = InputKeyInfo.FormatShortLabel(_selectedKeys);
            LabelPlaceholder.Text = Loc.T($"默认：{shortName}", $"Default: {shortName}");
            if (_isNewAction && !_userPickedIconManually)
            {
                var curKind = KindCombo.SelectedItem is ComboBoxItem ki && Enum.TryParse<ActionKind>(ki.Tag?.ToString(), out var k) ? k : ActionKind.Shortcut;
                string suggested = VectorIconFactory.SuggestIconForShortcut(_selectedKeys, curKind);
                if (!string.IsNullOrEmpty(suggested))
                    IconBox.Text = suggested;
            }
        }
        else
        {
            LabelPlaceholder.Text = Loc.T("留空自动用快捷键名", "Auto from shortcut");
        }
    }

    private void OnKindChanged(object sender, SelectionChangedEventArgs e) => UpdateVisibilityForKind();

    private void UpdateVisibilityForKind()
    {
        if (KindCombo.SelectedItem is not ComboBoxItem item) return;
        string tag = item.Tag?.ToString() ?? "Shortcut";

        MouseOptionsPanel.Visibility = tag == "MouseClick" ? Visibility.Visible : Visibility.Collapsed;
        HoldLockParam.Visibility = tag == "ModifierHoldLock" ? Visibility.Visible : Visibility.Collapsed;
        RepeatParam.Visibility = tag == "AutoRepeatKey" ? Visibility.Visible : Visibility.Collapsed;
        TrackballParam.Visibility = tag == "DirectionTrackball" ? Visibility.Visible : Visibility.Collapsed;

        bool needsKeyboard = tag is "Shortcut" or "AutoRepeatKey" or "ModifierHoldLock";
        TouchKeyPickerPanel.Visibility = needsKeyboard ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnToggleRecordClick(object sender, RoutedEventArgs e)
    {
        _isRecording = !_isRecording;
        RecordBtn.Content = _isRecording ? "⏹ 按下物理键盘中..." : "🔴 键盘录制";
        if (_isRecording)
        {
            _selectedKeys.Clear();
            SyncModifierToggleStates();
            CurrentComboText.Text = "请按下想要的按键或组合键...";
        }
    }

    private void OnDialogPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!_isRecording) return;
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0) return;

        // Normalize generic Ctrl/Shift/Alt to specific Left/Right if possible
        if (key == Key.LeftCtrl) vk = InputKeyInfo.VK_LCONTROL;
        else if (key == Key.RightCtrl) vk = InputKeyInfo.VK_RCONTROL;
        else if (key == Key.LeftShift) vk = InputKeyInfo.VK_LSHIFT;
        else if (key == Key.RightShift) vk = InputKeyInfo.VK_RSHIFT;
        else if (key == Key.LeftAlt) vk = InputKeyInfo.VK_LMENU;
        else if (key == Key.RightAlt) vk = InputKeyInfo.VK_RMENU;
        else if (key == Key.LWin) vk = InputKeyInfo.VK_LWIN;
        else if (key == Key.RWin) vk = InputKeyInfo.VK_RWIN;

        if (!_selectedKeys.Contains(vk))
            _selectedKeys.Add(vk);

        SyncModifierToggleStates();
        RefreshComboDisplay();

        // Automatically finish recording once a non-modifier key is pressed
        if (!InputKeyInfo.IsModifierKey(vk))
        {
            _isRecording = false;
            RecordBtn.Content = "🔴 键盘录制";
        }
    }

    private void OnClearKeysClick(object sender, RoutedEventArgs e)
    {
        _selectedKeys.Clear();
        SyncModifierToggleStates();
        RefreshComboDisplay();
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        if (KindCombo.SelectedItem is ComboBoxItem ki && Enum.TryParse<ActionKind>(ki.Tag?.ToString(), out var kind))
            _working.Kind = kind;

        if (MouseActionCombo.SelectedItem is ComboBoxItem mi && Enum.TryParse<MouseButtonAction>(mi.Tag?.ToString(), out var ma))
            _working.MouseAction = ma;

        _working.Keys = new List<ushort>(_selectedKeys);

        // Smart default name: if user left Name blank, automatically name it after the shortcut (e.g. "Win+V")!
        string typedLabel = LabelBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(typedLabel) || typedLabel is "新按键" or "New Key")
        {
            _working.Label = _working.Kind switch
            {
                ActionKind.DirectionTrackball => Loc.T("方向键", "Arrows"),
                ActionKind.MouseClick => _working.MouseAction == MouseButtonAction.MiddleClick
                    ? Loc.T("中键", "M-Click")
                    : Loc.T("右键", "R-Click"),
                _ => _selectedKeys.Count > 0
                    ? InputKeyInfo.FormatShortLabel(_selectedKeys)
                    : Loc.T("快捷键", "Key")
            };
        }
        else
        {
            _working.Label = typedLabel;
        }

        string typedIcon = IconBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(typedIcon) && !_userPickedIconManually)
        {
            typedIcon = VectorIconFactory.SuggestIconForShortcut(_selectedKeys, _working.Kind);
        }
        _working.Icon = typedIcon;

        if (int.TryParse(HoldLockMsBox.Text, out int holdMs)) _working.HoldLockDurationMs = Math.Clamp(holdMs, 350, 4000);
        if (int.TryParse(RepeatDelayBox.Text, out int repDelay)) _working.RepeatInitialDelayMs = Math.Clamp(repDelay, 120, 1500);
        if (int.TryParse(RepeatIntervalBox.Text, out int repInt)) _working.RepeatIntervalMs = Math.Clamp(repInt, 25, 500);
        if (double.TryParse(SensitivityBox.Text, out double sens)) _working.TrackballSensitivity = Math.Clamp(sens, 0.4, 2.5);

        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
