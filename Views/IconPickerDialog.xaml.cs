using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ThumbBar.Controls;
using ThumbBar.Services;
using MediaColor = System.Windows.Media.Color;

namespace ThumbBar.Views;

public partial class IconPickerDialog : Window
{
    private string _selectedCategory = "ALL";
    private readonly List<ToggleButton> _catButtons = new();

    public string SelectedIconValue { get; private set; } = "";

    public IconPickerDialog(string? currentIcon = null)
    {
        InitializeComponent();
        SelectedIconValue = currentIcon ?? "";

        Title = Loc.T("选择矢量 SVG 图标（无限清晰不模糊）", "Choose Vector SVG Icon");
        LblSearch.Text = Loc.T("搜索图标：", "Search:");
        BtnUseTextOnly.Content = Loc.T("不使用图标（纯文字显示快捷键）", "No Icon (Text Only)");
        BtnCancel.Content = Loc.T("取消", "Cancel");

        BuildCategories();
        RenderIcons();
    }

    private void BuildCategories()
    {
        CategoryPanel.Children.Clear();
        _catButtons.Clear();

        var cats = new List<(string Key, string Label)> { ("ALL", Loc.T("全部", "All")) };
        foreach (var g in VectorIconFactory.AllIcons.GroupBy(i => i.CategoryEn))
        {
            var first = g.First();
            cats.Add((g.Key, Loc.T(first.CategoryZh, first.CategoryEn)));
        }

        foreach (var (key, label) in cats)
        {
            var tb = new ToggleButton
            {
                Content = label,
                Tag = key,
                IsChecked = key == "ALL",
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            tb.Click += (_, _) =>
            {
                _selectedCategory = key;
                foreach (var b in _catButtons) b.IsChecked = (b.Tag?.ToString() == key);
                RenderIcons();
            };
            _catButtons.Add(tb);
            CategoryPanel.Children.Add(tb);
        }
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => RenderIcons();

    private void RenderIcons()
    {
        IconsWrapPanel.Children.Clear();
        string q = SearchBox.Text?.Trim() ?? "";
        var strokeBrush = new SolidColorBrush(MediaColor.FromRgb(30, 41, 59));
        var activeBorder = new SolidColorBrush(MediaColor.FromRgb(37, 99, 235));
        var normalBorder = new SolidColorBrush(MediaColor.FromRgb(226, 232, 240));
        var activeBg = new SolidColorBrush(MediaColor.FromRgb(239, 246, 255));

        var items = VectorIconFactory.AllIcons.Where(ic =>
        {
            if (_selectedCategory != "ALL" && ic.CategoryEn != _selectedCategory) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return ic.NameZh.Contains(q, StringComparison.OrdinalIgnoreCase)
                || ic.NameEn.Contains(q, StringComparison.OrdinalIgnoreCase)
                || ic.Key.Contains(q, StringComparison.OrdinalIgnoreCase)
                || ic.Keywords.Contains(q, StringComparison.OrdinalIgnoreCase);
        });

        string curKey = VectorIconFactory.FindByKey(SelectedIconValue)?.Key ?? "";

        foreach (var ic in items)
        {
            bool isSelected = ic.Key.Equals(curKey, StringComparison.OrdinalIgnoreCase);
            var path = VectorIconFactory.BuildPath(ic.PathData, 22, isSelected ? activeBorder : strokeBrush);

            var stack = new StackPanel
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            stack.Children.Add(path);
            stack.Children.Add(new TextBlock
            {
                Text = Loc.T(ic.NameZh, ic.NameEn),
                FontSize = 11,
                Foreground = new SolidColorBrush(MediaColor.FromRgb(71, 85, 105)),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 76,
                Margin = new Thickness(0, 5, 0, 0)
            });

            var card = new Border
            {
                Width = 84,
                Height = 68,
                Margin = new Thickness(4),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(isSelected ? 1.8 : 1),
                BorderBrush = isSelected ? activeBorder : normalBorder,
                Background = isSelected ? activeBg : System.Windows.Media.Brushes.White,
                Cursor = System.Windows.Input.Cursors.Hand,
                Child = stack,
                ToolTip = $"{ic.NameZh} / {ic.NameEn} (svg:{ic.Key})"
            };

            card.MouseEnter += (_, _) =>
            {
                if (!isSelected) card.Background = new SolidColorBrush(MediaColor.FromRgb(241, 245, 249));
            };
            card.MouseLeave += (_, _) =>
            {
                if (!isSelected) card.Background = System.Windows.Media.Brushes.White;
            };
            card.MouseLeftButtonUp += (_, _) =>
            {
                SelectedIconValue = VectorIconFactory.SvgPrefix + ic.Key;
                DialogResult = true;
                Close();
            };

            IconsWrapPanel.Children.Add(card);
        }
    }

    private void OnUseTextOnlyClick(object sender, RoutedEventArgs e)
    {
        SelectedIconValue = "";
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
