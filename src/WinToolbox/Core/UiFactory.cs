using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinToolbox.Core;

public static class UiFactory
{
    public static (ScrollViewer Scroll, StackPanel Panel) CreateScrollPage(double maxWidth = 1600)
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(20, 14, 20, 24),
            MaxWidth = maxWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = panel
        };
        return (scroll, panel);
    }

    public static Border CreateCard(string? title = null, UIElement? content = null, string? subtitle = null)
    {
        var border = new Border();
        border.SetResourceReference(FrameworkElement.StyleProperty, "FluentCardStyle");

        var stack = new StackPanel();
        if (!string.IsNullOrWhiteSpace(title))
        {
            var tb = new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, string.IsNullOrWhiteSpace(subtitle) ? 10 : 2)
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
            stack.Children.Add(tb);
        }
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
            stack.Children.Add(sub);
        }
        if (content != null)
            stack.Children.Add(content);

        border.Child = stack;
        return border;
    }

    public static Grid CreateSettingRow(string title, string? description, UIElement control)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        var t = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap };
        t.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        left.Children.Add(t);

        if (!string.IsNullOrWhiteSpace(description))
        {
            var d = new TextBlock { Text = description, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            d.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
            left.Children.Add(d);
        }

        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        if (control is FrameworkElement fe)
            fe.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        return grid;
    }

    public static Button CreatePrimaryButton(string text, string? iconGlyph = null, RoutedEventHandler? onClick = null)
    {
        var btn = MakeIconButton(text, iconGlyph, onClick);
        btn.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryAccentButtonStyle");
        return btn;
    }

    public static Button CreateSecondaryButton(string text, string? iconGlyph = null, RoutedEventHandler? onClick = null)
    {
        var btn = MakeIconButton(text, iconGlyph, onClick);
        btn.SetResourceReference(FrameworkElement.StyleProperty, "SecondaryButtonStyle");
        return btn;
    }

    public static Button CreateDangerButton(string text, string? iconGlyph = null, RoutedEventHandler? onClick = null)
    {
        var btn = MakeIconButton(text, iconGlyph, onClick);
        btn.SetResourceReference(FrameworkElement.StyleProperty, "DangerButtonStyle");
        return btn;
    }

    private static Button MakeIconButton(string text, string? iconGlyph, RoutedEventHandler? onClick)
    {
        var btn = new Button();
        if (string.IsNullOrEmpty(iconGlyph))
        {
            btn.Content = text;
        }
        else
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ico = new TextBlock
            {
                Text = iconGlyph,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            ico.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
            sp.Children.Add(ico);
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            btn.Content = sp;
        }
        if (onClick != null) btn.Click += onClick;
        return btn;
    }

    public static TextBox CreateTextBox(string placeholder = "", string initial = "", bool readOnly = false)
    {
        var tb = new TextBox
        {
            Text = initial,
            IsReadOnly = readOnly,
            Padding = new Thickness(10, 7, 10, 7),
            FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = string.IsNullOrEmpty(placeholder) ? null : placeholder
        };
        tb.SetResourceReference(Control.BackgroundProperty, "AppControlBgBrush");
        tb.SetResourceReference(Control.ForegroundProperty, "AppTextPrimaryBrush");
        tb.SetResourceReference(Control.BorderBrushProperty, "AppBorderBrush");
        return tb;
    }

    public static TextBox CreateCodeBox(bool readOnly = false, double height = 220, bool wrap = false)
    {
        var tb = new TextBox
        {
            IsReadOnly = readOnly,
            AcceptsReturn = true,
            AcceptsTab = true,
            Height = height,
            FontSize = 12.5,
            Padding = new Thickness(10),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap
        };
        tb.SetResourceReference(TextBox.FontFamilyProperty, "MonoFont");
        tb.SetResourceReference(Control.BackgroundProperty, "AppCodeBgBrush");
        tb.SetResourceReference(Control.ForegroundProperty, "AppTextPrimaryBrush");
        tb.SetResourceReference(Control.BorderBrushProperty, "AppBorderBrush");
        return tb;
    }

    public static ComboBox CreateComboBox(IEnumerable<string> items, int selectedIndex = 0, double width = 200)
    {
        var cb = new ComboBox { Width = width, FontSize = 13, Padding = new Thickness(8, 5, 8, 5) };
        foreach (var item in items) cb.Items.Add(item);
        if (cb.Items.Count > 0 && selectedIndex >= 0 && selectedIndex < cb.Items.Count)
            cb.SelectedIndex = selectedIndex;
        return cb;
    }

    public static CheckBox CreateCheckBox(string label, bool isChecked = false)
    {
        var cb = new CheckBox
        {
            Content = label,
            IsChecked = isChecked,
            FontSize = 13,
            Margin = new Thickness(0, 4, 0, 4),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        cb.SetResourceReference(Control.ForegroundProperty, "AppTextPrimaryBrush");
        return cb;
    }

    public static CheckBox CreateToggleSwitch(string label, bool isChecked = false)
    {
        var cb = new CheckBox { Content = label, IsChecked = isChecked };
        cb.SetResourceReference(FrameworkElement.StyleProperty, "FluentToggleSwitchStyle");
        return cb;
    }

    public static Grid CreateWorkspaceLayout(UIElement mainContent, UIElement optionsContent, UIElement? bottomSummaryCard = null)
    {
        var grid = new Grid { Margin = new Thickness(20, 12, 20, 20) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });

        Grid.SetColumn(mainContent, 0);
        grid.Children.Add(mainContent);

        var rightDock = new DockPanel { LastChildFill = true };
        if (bottomSummaryCard != null)
        {
            DockPanel.SetDock(bottomSummaryCard, Dock.Bottom);
            rightDock.Children.Add(bottomSummaryCard);
        }
        DockPanel.SetDock(optionsContent, Dock.Top);
        rightDock.Children.Add(optionsContent);

        Grid.SetColumn(rightDock, 2);
        grid.Children.Add(rightDock);
        return grid;
    }

    public static Border CreateSummaryActionCard(
        string eyebrow, string initialValue, string initialSub, Button actionButton,
        out TextBlock valueText, out TextBlock subText)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 12, 0, 0)
        };
        card.SetResourceReference(Border.BackgroundProperty, "AppSummaryCardBrush");

        var stack = new StackPanel();
        var eye = new TextBlock { Text = eyebrow, FontSize = 11.5 };
        eye.SetResourceReference(TextBlock.ForegroundProperty, "AppSummaryMutedBrush");
        stack.Children.Add(eye);

        valueText = new TextBlock { Text = initialValue, FontSize = 26, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 2) };
        valueText.SetResourceReference(TextBlock.ForegroundProperty, "AppSummaryTextBrush");
        stack.Children.Add(valueText);

        subText = new TextBlock { Text = initialSub, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) };
        subText.SetResourceReference(TextBlock.ForegroundProperty, "AppSummaryMutedBrush");
        stack.Children.Add(subText);

        actionButton.HorizontalAlignment = HorizontalAlignment.Right;
        stack.Children.Add(actionButton);
        card.Child = stack;
        return card;
    }

    public static (Grid Row, Slider Slider, TextBlock ValueLabel) CreateSliderRow(
        string label, double min, double max, double val, double tick = 1, string format = "0")
    {
        var grid = new Grid { Margin = new Thickness(0, 6, 0, 6) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new DockPanel();
        var lbl = new TextBlock { Text = label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");

        var valTb = new TextBlock
        {
            Text = val.ToString(format),
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        valTb.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");

        DockPanel.SetDock(valTb, Dock.Right);
        header.Children.Add(valTb);
        header.Children.Add(lbl);

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = val,
            TickFrequency = tick,
            IsSnapToTickEnabled = tick >= 0.01,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 110,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };

        slider.ValueChanged += (_, e) => valTb.Text = e.NewValue.ToString(format);

        Grid.SetRow(header, 0);
        Grid.SetRow(slider, 1);
        grid.Children.Add(header);
        grid.Children.Add(slider);
        return (grid, slider, valTb);
    }

    public static Grid CreateTwoColumnGrid(UIElement left, UIElement right, double gap = 12)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    public static TextBlock CreateLabel(string text, bool secondary = false, double size = 12.5)
    {
        var tb = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        tb.SetResourceReference(TextBlock.ForegroundProperty, secondary ? "AppTextSecondaryBrush" : "AppTextPrimaryBrush");
        return tb;
    }

    public static FilePickerControl CreateFilePicker(string label, string filter, bool isSave = false, Action<string>? onChanged = null)
        => new(label, filter, isSave, onChanged);

    public static FolderPickerControl CreateFolderPicker(string label, string? initial = null, Action<string>? onChanged = null)
        => new(label, initial, onChanged);

    public static MultiFilePickerControl CreateMultiFilePicker(string label, string filter, bool allowReorder = true)
        => new(label, filter, allowReorder);

    public static StatusBanner CreateStatusBanner() => new();

    public static ProgressPanel CreateProgressPanel() => new();
}

public sealed class FilePickerControl : Grid
{
    public TextBox PathBox { get; }
    public string SelectedPath
    {
        get => PathBox.Text.Trim();
        set => PathBox.Text = value;
    }

    public event Action<string>? PathChanged;

    public FilePickerControl(string label, string filter, bool isSave, Action<string>? onChanged = null)
    {
        if (onChanged != null) PathChanged += onChanged;

        Margin = new Thickness(0, 4, 0, 4);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var lbl = UiFactory.CreateLabel(label, secondary: true, size: 12);
        lbl.Margin = new Thickness(0, 0, 0, 4);
        SetRow(lbl, 0);
        Children.Add(lbl);

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        PathBox = UiFactory.CreateTextBox(isSave ? "Choose output file path..." : "Drop a file here or click Browse...");
        PathBox.AllowDrop = true;
        PathBox.PreviewDragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        };
        PathBox.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                PathBox.Text = files[0];
                PathChanged?.Invoke(files[0]);
            }
        };
        PathBox.TextChanged += (_, _) => PathChanged?.Invoke(PathBox.Text.Trim());

        var btn = UiFactory.CreateSecondaryButton("Browse...", "\uE8E5", (_, _) =>
        {
            if (isSave)
            {
                var dlg = new SaveFileDialog { Filter = filter };
                if (!string.IsNullOrWhiteSpace(PathBox.Text))
                {
                    try
                    {
                        dlg.InitialDirectory = Path.GetDirectoryName(PathBox.Text);
                        dlg.FileName = Path.GetFileName(PathBox.Text);
                    }
                    catch { }
                }
                if (dlg.ShowDialog() == true)
                {
                    PathBox.Text = dlg.FileName;
                    PathChanged?.Invoke(dlg.FileName);
                }
            }
            else
            {
                var dlg = new OpenFileDialog { Filter = filter };
                if (dlg.ShowDialog() == true)
                {
                    PathBox.Text = dlg.FileName;
                    PathChanged?.Invoke(dlg.FileName);
                }
            }
        });
        btn.Margin = new Thickness(8, 0, 0, 0);

        SetColumn(PathBox, 0);
        SetColumn(btn, 1);
        row.Children.Add(PathBox);
        row.Children.Add(btn);
        SetRow(row, 1);
        Children.Add(row);
    }
}

public sealed class FolderPickerControl : Grid
{
    public TextBox PathBox { get; }
    public string SelectedPath
    {
        get => PathBox.Text.Trim();
        set => PathBox.Text = value;
    }

    public event Action<string>? PathChanged;

    public FolderPickerControl(string label, string? initial = null, Action<string>? onChanged = null)
    {
        if (onChanged != null) PathChanged += onChanged;

        Margin = new Thickness(0, 4, 0, 4);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var lbl = UiFactory.CreateLabel(label, secondary: true, size: 12);
        lbl.Margin = new Thickness(0, 0, 0, 4);
        SetRow(lbl, 0);
        Children.Add(lbl);

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        PathBox = UiFactory.CreateTextBox("Drop a folder here or click Browse...", initial ?? "");
        PathBox.AllowDrop = true;
        PathBox.PreviewDragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        };
        PathBox.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                var p = Directory.Exists(files[0]) ? files[0] : Path.GetDirectoryName(files[0]) ?? "";
                if (!string.IsNullOrEmpty(p))
                {
                    PathBox.Text = p;
                    PathChanged?.Invoke(p);
                }
            }
        };
        PathBox.TextChanged += (_, _) => PathChanged?.Invoke(PathBox.Text.Trim());

        var btn = UiFactory.CreateSecondaryButton("Browse...", "\uE8B7", (_, _) =>
        {
            var dlg = new OpenFolderDialog();
            if (Directory.Exists(PathBox.Text)) dlg.InitialDirectory = PathBox.Text;
            if (dlg.ShowDialog() == true)
            {
                PathBox.Text = dlg.FolderName;
                PathChanged?.Invoke(dlg.FolderName);
            }
        });
        btn.Margin = new Thickness(8, 0, 0, 0);

        SetColumn(PathBox, 0);
        SetColumn(btn, 1);
        row.Children.Add(PathBox);
        row.Children.Add(btn);
        SetRow(row, 1);
        Children.Add(row);
    }
}

public sealed class MultiFilePickerControl : StackPanel
{
    public ListBox FileList { get; }
    public List<string> Files => FileList.Items.Cast<string>().ToList();
    public event Action? FilesChanged;

    public MultiFilePickerControl(string label, string filter, bool allowReorder = true)
    {
        Margin = new Thickness(0, 4, 0, 4);

        var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var lbl = UiFactory.CreateLabel(label, secondary: true, size: 12);
        lbl.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(lbl, Dock.Left);
        topRow.Children.Add(lbl);

        var btnBar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btnBar.Children.Add(UiFactory.CreateSecondaryButton("Add Files", "\uE710", (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = filter, Multiselect = true };
            if (dlg.ShowDialog() == true) AddFiles(dlg.FileNames);
        }));

        if (allowReorder)
        {
            var up = UiFactory.CreateSecondaryButton("Up", "\uE74A", (_, _) => MoveSelected(-1));
            up.Margin = new Thickness(6, 0, 0, 0);
            var dn = UiFactory.CreateSecondaryButton("Down", "\uE74B", (_, _) => MoveSelected(1));
            dn.Margin = new Thickness(4, 0, 0, 0);
            btnBar.Children.Add(up);
            btnBar.Children.Add(dn);
        }

        var rem = UiFactory.CreateSecondaryButton("Remove", "\uE74D", (_, _) =>
        {
            var idx = FileList.SelectedIndex;
            if (idx >= 0)
            {
                FileList.Items.RemoveAt(idx);
                if (FileList.Items.Count > 0)
                    FileList.SelectedIndex = Math.Min(idx, FileList.Items.Count - 1);
                FilesChanged?.Invoke();
            }
        });
        rem.Margin = new Thickness(6, 0, 0, 0);

        var clr = UiFactory.CreateSecondaryButton("Clear", null, (_, _) =>
        {
            FileList.Items.Clear();
            FilesChanged?.Invoke();
        });
        clr.Margin = new Thickness(4, 0, 0, 0);

        btnBar.Children.Add(rem);
        btnBar.Children.Add(clr);
        topRow.Children.Add(btnBar);
        Children.Add(topRow);

        FileList = new ListBox
        {
            Height = 135,
            AllowDrop = true,
            FontSize = 12.5
        };
        FileList.SetResourceReference(Control.BackgroundProperty, "AppCodeBgBrush");
        FileList.SetResourceReference(Control.ForegroundProperty, "AppTextPrimaryBrush");
        FileList.SetResourceReference(Control.BorderBrushProperty, "AppBorderBrush");

        FileList.PreviewDragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        };
        FileList.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
                AddFiles(files);
        };

        Children.Add(FileList);
    }

    public void AddFiles(IEnumerable<string> paths)
    {
        foreach (var p in paths)
        {
            if (File.Exists(p) && !FileList.Items.Contains(p))
                FileList.Items.Add(p);
        }
        FilesChanged?.Invoke();
    }

    private void MoveSelected(int delta)
    {
        int idx = FileList.SelectedIndex;
        if (idx < 0) return;
        int next = idx + delta;
        if (next < 0 || next >= FileList.Items.Count) return;
        var item = FileList.Items[idx];
        FileList.Items.RemoveAt(idx);
        FileList.Items.Insert(next, item);
        FileList.SelectedIndex = next;
        FilesChanged?.Invoke();
    }
}

public sealed class StatusBanner : Border
{
    private readonly TextBlock _icon;
    private readonly TextBlock _text;

    public StatusBanner()
    {
        CornerRadius = new CornerRadius(6);
        Padding = new Thickness(12, 8, 12, 8);
        Margin = new Thickness(0, 6, 0, 6);
        Visibility = Visibility.Collapsed;

        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        _icon = new TextBlock { FontSize = 14, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _icon.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        _text = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(_icon);
        sp.Children.Add(_text);
        Child = sp;
    }

    public void ShowInfo(string message) => Show("\uE946", message, "AppControlBgBrush", "AppTextPrimaryBrush");
    public void ShowSuccess(string message) => Show("\uE73E", message, "AppSuccessBgBrush", "AppSuccessBrush");
    public void ShowWarning(string message) => Show("\uE7BA", message, "AppWarningBgBrush", "AppWarningBrush");
    public void ShowError(string message) => Show("\uEA39", message, "AppDangerBgBrush", "AppDangerBrush");

    private void Show(string glyph, string message, string bgKey, string fgKey)
    {
        _icon.Text = glyph;
        _text.Text = message;
        SetResourceReference(BackgroundProperty, bgKey);
        _icon.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
        _text.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
        Visibility = Visibility.Visible;
    }
}

public sealed class ProgressPanel : Border
{
    private readonly ProgressBar _bar;
    private readonly TextBlock _status;
    private readonly Button _cancelBtn;
    private readonly Button _openFileBtn;
    private readonly Button _openFolderBtn;
    private readonly TextBox _logBox;
    private readonly Expander _logExpander;
    private string? _lastOutputPath;

    public event Action? CancelClicked;

    public ProgressPanel()
    {
        SetResourceReference(StyleProperty, "FluentCardStyle");
        Visibility = Visibility.Collapsed;

        var stack = new StackPanel();
        var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        _status = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        _status.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        DockPanel.SetDock(_status, Dock.Left);
        topRow.Children.Add(_status);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _cancelBtn = UiFactory.CreateDangerButton("Cancel", "\uE711", (_, _) => CancelClicked?.Invoke());
        _openFileBtn = UiFactory.CreatePrimaryButton("Open Output", "\uE8E5", (_, _) =>
        {
            if (_lastOutputPath != null) ToolExecutionRunner.OpenFile(_lastOutputPath);
        });
        _openFolderBtn = UiFactory.CreateSecondaryButton("Show in Explorer", "\uE8B7", (_, _) =>
        {
            if (_lastOutputPath != null) ToolExecutionRunner.OpenFolderAndSelect(_lastOutputPath);
        });
        _openFolderBtn.Margin = new Thickness(6, 0, 0, 0);

        actions.Children.Add(_cancelBtn);
        actions.Children.Add(_openFileBtn);
        actions.Children.Add(_openFolderBtn);
        topRow.Children.Add(actions);
        stack.Children.Add(topRow);

        _bar = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100 };
        stack.Children.Add(_bar);

        _logBox = UiFactory.CreateCodeBox(readOnly: true, height: 120, wrap: true);
        _logExpander = new Expander
        {
            Header = "Details / Log",
            Margin = new Thickness(0, 8, 0, 0),
            Content = _logBox,
            IsExpanded = false
        };
        _logExpander.SetResourceReference(Control.ForegroundProperty, "AppTextSecondaryBrush");
        stack.Children.Add(_logExpander);

        Child = stack;
    }

    public void Start(string status)
    {
        Visibility = Visibility.Visible;
        _lastOutputPath = null;
        _status.Text = status;
        _status.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        _bar.IsIndeterminate = true;
        _bar.Value = 0;
        _logBox.Clear();
        _cancelBtn.Visibility = Visibility.Visible;
        _openFileBtn.Visibility = Visibility.Collapsed;
        _openFolderBtn.Visibility = Visibility.Collapsed;
    }

    public void SetProgress(double percent)
    {
        if (percent >= 0)
        {
            _bar.IsIndeterminate = false;
            _bar.Value = Math.Clamp(percent, 0, 100);
        }
    }

    public void SetStatus(string status) => _status.Text = status;

    public void AppendLog(string line)
    {
        _logBox.AppendText(line + Environment.NewLine);
        _logBox.ScrollToEnd();
    }

    public void CompleteSuccess(string message, string? outputPath)
    {
        _lastOutputPath = outputPath;
        _bar.IsIndeterminate = false;
        _bar.Value = 100;
        _status.Text = message;
        _status.SetResourceReference(TextBlock.ForegroundProperty, "AppSuccessBrush");
        _cancelBtn.Visibility = Visibility.Collapsed;
        bool hasOut = !string.IsNullOrWhiteSpace(outputPath) && (File.Exists(outputPath) || Directory.Exists(outputPath));
        _openFileBtn.Visibility = hasOut && File.Exists(outputPath!) ? Visibility.Visible : Visibility.Collapsed;
        _openFolderBtn.Visibility = hasOut ? Visibility.Visible : Visibility.Collapsed;
    }

    public void CompleteError(string message)
    {
        _bar.IsIndeterminate = false;
        _status.Text = message;
        _status.SetResourceReference(TextBlock.ForegroundProperty, "AppDangerBrush");
        _cancelBtn.Visibility = Visibility.Collapsed;
        _openFileBtn.Visibility = Visibility.Collapsed;
        _openFolderBtn.Visibility = Visibility.Collapsed;
        _logExpander.IsExpanded = true;
    }
}
