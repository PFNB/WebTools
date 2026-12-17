using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using WinToolbox.Core;
using WinToolbox.Services;
using WinToolbox.Theme;

namespace WinToolbox;

public partial class MainWindow : Window
{
    private ToolCategory? _selectedCategory;
    private ToolDefinition? _activeTool;
    private bool _inSettings;
    private UpdateCheckResult? _latestUpdate;
    private readonly Dictionary<string, Button> _topTabs = new();

    private static readonly (ToolCategory Cat, string[] Top3Ids)[] CommonByCategory =
    {
        (ToolCategory.Video, new[] { "video-download", "video-compress", "video-trim" }),
        (ToolCategory.Audio, new[] { "audio-record", "audio-cleanup", "audio-convert" }),
        (ToolCategory.Images, new[] { "image-screenshot", "image-remove-bg", "image-beautify" }),
        (ToolCategory.Docs, new[] { "doc-merge-pdf", "doc-compress-pdf", "doc-sign-pdf" }),
        (ToolCategory.TextSpeech, new[] { "text-capture-screen", "text-transcribe", "text-summarize" }),
        (ToolCategory.Files, new[] { "file-batch-rename", "file-qr-code", "file-zip-unzip" }),
        (ToolCategory.Windows, new[] { "win-network-speed", "win-storage-explorer", "win-clipboard-history" }),
        (ToolCategory.Developer, new[] { "dev-json", "dev-hash", "dev-regex" })
    };

    public static event Action<IntPtr>? MainWindowHandleReady;

    public MainWindow()
    {
        InitializeComponent();
        BuildTopNavTabs();
        RefreshDashboard();

        SourceInitialized += (_, _) =>
        {
            ThemeManager.ApplyWindowTitleBar(this);
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) MainWindowHandleReady?.Invoke(hwnd);
        };

        Loaded += async (_, _) =>
        {
            if (!AppSettings.Current.AutoCheckUpdates) return;
            try
            {
                await Task.Delay(2000);
                var res = await UpdateService.CheckForUpdatesAsync();
                if (res.UpdateAvailable)
                {
                    _latestUpdate = res;
                    UpdateBannerText.Text = $"WebTools {res.TagName} is available (you have v{UpdateService.CurrentVersion}).";
                    UpdateBanner.Visibility = Visibility.Visible;
                }
            }
            catch { }
        };

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.K && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.Left && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) && _activeTool != null)
            {
                BackToDashboard();
                e.Handled = true;
            }
        };
    }

    private void BuildTopNavTabs()
    {
        CategoryNavPanel.Children.Clear();
        _topTabs.Clear();

        void AddTab(string key, string label, ToolCategory? cat)
        {
            var btn = new Button { Content = label };
            btn.SetResourceReference(StyleProperty, "TopNavTabStyle");
            btn.Click += (_, _) => SelectCategory(cat);
            _topTabs[key] = btn;
            CategoryNavPanel.Children.Add(btn);
        }

        AddTab("ALL", "All", null);
        foreach (var cat in ToolCategories.All)
            AddTab(cat.Category.ToString(), cat.DisplayName, cat.Category);
    }

    private void SelectCategory(ToolCategory? cat)
    {
        _selectedCategory = cat;
        _inSettings = false;
        _activeTool = null;
        RefreshDashboard();
    }

    private void UpdateTopBarState()
    {
        bool inTool = _activeTool != null && !_inSettings;
        TopBackBtn.Visibility = inTool ? Visibility.Visible : Visibility.Collapsed;
        BrandTitleText.Visibility = inTool ? Visibility.Collapsed : Visibility.Visible;
        TopCategoryPillBar.Visibility = inTool ? Visibility.Collapsed : Visibility.Visible;

        string activeKey = _inSettings ? "" : (_selectedCategory?.ToString() ?? "ALL");
        foreach (var kv in _topTabs)
        {
            if (kv.Key == activeKey)
            {
                kv.Value.SetResourceReference(BackgroundProperty, "AppPillActiveBrush");
                kv.Value.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                kv.Value.Background = Brushes.Transparent;
                kv.Value.FontWeight = FontWeights.Medium;
            }
        }
    }

    private void RefreshDashboard()
    {
        UpdateTopBarState();

        if (_inSettings)
        {
            DashboardView.Visibility = Visibility.Collapsed;
            ActiveToolHost.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Visible;
            BuildSettingsView();
            return;
        }

        if (_activeTool != null)
        {
            DashboardView.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Collapsed;
            ActiveToolHost.Visibility = Visibility.Visible;
            return;
        }

        SettingsView.Visibility = Visibility.Collapsed;
        ActiveToolHost.Visibility = Visibility.Collapsed;
        DashboardView.Visibility = Visibility.Visible;

        RebuildRecentChips();

        string query = SearchBox.Text.Trim();
        bool isSearching = !string.IsNullOrWhiteSpace(query);

        if (!isSearching && _selectedCategory == null)
        {
            PageEyebrow.Text = $"{ToolRegistry.All.Count} tools";
            PageTitle.Text = "Every tool,";
            PageTitleMuted.Text = " right on your PC.";
            BentoHomePanel.Visibility = Visibility.Visible;
            ToolsWrapPanel.Visibility = Visibility.Collapsed;
            EmptySearchText.Visibility = Visibility.Collapsed;
            BuildCleanHome();
            return;
        }

        BentoHomePanel.Visibility = Visibility.Collapsed;
        ToolsWrapPanel.Visibility = Visibility.Visible;

        if (_selectedCategory.HasValue && !isSearching)
        {
            var info = ToolCategories.Get(_selectedCategory.Value);
            int cnt = ToolRegistry.ByCategory(_selectedCategory.Value).Count();
            PageEyebrow.Text = $"{cnt} tools · {info.Description}";
            PageTitle.Text = info.DisplayName;
            PageTitleMuted.Text = "";
        }
        else
        {
            PageEyebrow.Text = "Search results";
            PageTitle.Text = $"\"{query}\"";
            PageTitleMuted.Text = "";
        }

        var results = ToolRegistry.Search(query, _selectedCategory).ToList();
        ToolsWrapPanel.Children.Clear();
        foreach (var t in results)
            ToolsWrapPanel.Children.Add(CreateVisualToolCard(t));

        EmptySearchText.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RebuildRecentChips()
    {
        RecentChipsPanel.Children.Clear();
        var ids = AppSettings.Current.RecentToolIds.Count > 0
            ? AppSettings.Current.RecentToolIds
            : new List<string> { "video-download", "video-compress", "doc-merge-pdf", "win-clipboard-history" };

        foreach (var id in ids.Take(4))
        {
            var t = ToolRegistry.GetById(id);
            if (t == null) continue;
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ico = new TextBlock { Text = t.IconGlyph, FontSize = 11, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            ico.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
            ico.Foreground = ToolCategories.Get(t.Category).AccentBrush;
            sp.Children.Add(ico);
            sp.Children.Add(new TextBlock { Text = t.Name, VerticalAlignment = VerticalAlignment.Center });

            var chip = new Button { Content = sp };
            chip.SetResourceReference(StyleProperty, "RecentChipStyle");
            chip.Click += (_, _) => OpenTool(t);
            RecentChipsPanel.Children.Add(chip);
        }
    }

    private void BuildCleanHome()
    {
        BentoHomePanel.Children.Clear();

        // Clean 2-column layout matching user's mockup:
        // Left (1.65*): Commonly Used Tools segmented by category (3 most common tools each, full-card hover)
        // Right (1*): Stats card on top + Favorites card below
        var mainGrid = new Grid();
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.65, GridUnitType.Star) });
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 310 });

        var leftPanel = new StackPanel();
        var secHdr = new TextBlock
        {
            Text = "Commonly Used Tools",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        secHdr.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        leftPanel.Children.Add(secHdr);

        foreach (var (cat, topIds) in CommonByCategory)
        {
            var catInfo = ToolCategories.Get(cat);
            int totalInCat = ToolRegistry.ByCategory(cat).Count();

            var hdr = new DockPanel { Margin = new Thickness(0, 8, 0, 6) };
            var allBtn = MakeLinkButton($"All {totalInCat} →", () => SelectCategory(cat));
            allBtn.SetResourceReference(ForegroundProperty, "AppAccentBrush");
            DockPanel.SetDock(allBtn, Dock.Right);
            hdr.Children.Add(allBtn);

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            var ico = new TextBlock { Text = catInfo.IconGlyph, FontSize = 13, Foreground = catInfo.AccentBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            ico.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
            var catName = new TextBlock { Text = catInfo.DisplayName, FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            catName.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
            titleRow.Children.Add(ico); titleRow.Children.Add(catName);
            hdr.Children.Add(titleRow);
            leftPanel.Children.Add(hdr);

            var rowGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 4) };
            foreach (var id in topIds)
            {
                var tool = ToolRegistry.GetById(id);
                if (tool != null) rowGrid.Children.Add(CreateCommonToolButton(tool));
            }
            leftPanel.Children.Add(rowGrid);
        }

        // Right Column: Stats + Favorites
        var rightStack = new StackPanel();
        rightStack.Children.Add(BuildActivityCard());
        rightStack.Children.Add(BuildFavoritesCard());

        Grid.SetColumn(leftPanel, 0);
        Grid.SetColumn(rightStack, 2);
        mainGrid.Children.Add(leftPanel);
        mainGrid.Children.Add(rightStack);
        BentoHomePanel.Children.Add(mainGrid);
    }

    private Button CreateCommonToolButton(ToolDefinition tool)
    {
        var catInfo = ToolCategories.Get(tool.Category);
        var stack = new StackPanel();

        var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        var iconBox = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(6),
            Background = catInfo.AccentBrush, Margin = new Thickness(0, 0, 8, 0)
        };
        var ico = new TextBlock { Text = tool.IconGlyph, FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        ico.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        iconBox.Child = ico;
        topRow.Children.Add(iconBox);

        var name = new TextBlock
        {
            Text = tool.Name, FontSize = 13, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        };
        name.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        topRow.Children.Add(name);
        stack.Children.Add(topRow);

        var desc = new TextBlock
        {
            Text = tool.Description, FontSize = 11.5, TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 32
        };
        desc.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        stack.Children.Add(desc);

        var btn = new Button { Content = stack, Margin = new Thickness(0, 0, 8, 8) };
        btn.SetResourceReference(StyleProperty, "BentoCardButtonStyle");
        btn.Click += (_, _) => OpenTool(tool);

        var ctx = new ContextMenu();
        bool isPinned = AppSettings.Current.PinnedToolIds.Contains(tool.Id);
        var pinMenu = new MenuItem { Header = isPinned ? "Remove from Favorites" : "Add to Favorites" };
        pinMenu.Click += (_, _) => { AppSettings.Current.TogglePin(tool.Id); RefreshDashboard(); };
        ctx.Items.Add(pinMenu);
        btn.ContextMenu = ctx;
        return btn;
    }

    private Border MakeBentoCard(UIElement child)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14),
            Child = child
        };
        b.SetResourceReference(Border.BackgroundProperty, "AppCardBrush");
        b.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
        return b;
    }

    private Border BuildActivityCard()
    {
        var settings = AppSettings.Current;
        int weekRuns = 0;
        var counts = new int[7];
        var dayLabels = new string[7];
        for (int i = 0; i < 7; i++)
        {
            var d = DateTime.Today.AddDays(-(6 - i));
            counts[i] = settings.DailyActivity.GetValueOrDefault(d.ToString("yyyy-MM-dd"));
            dayLabels[i] = d.ToString("ddd")[..1];
            weekRuns += counts[i];
        }
        int max = Math.Max(1, counts.Max());

        var st = new StackPanel();
        var eye = new TextBlock { Text = "⚡ Stats · This week", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(34, 197, 94)), FontWeight = FontWeights.SemiBold };
        st.Children.Add(eye);

        var statRow = new Grid { Margin = new Thickness(0, 8, 0, 8) };
        statRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var big = new TextBlock { Text = $"{weekRuns} runs", FontSize = 26, FontWeight = FontWeights.Bold };
        big.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        var toolsUsed = new TextBlock { Text = $"{settings.ToolUseCounts.Count} / {ToolRegistry.All.Count}\ntools used", FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Right, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        toolsUsed.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        Grid.SetColumn(big, 0); Grid.SetColumn(toolsUsed, 1);
        statRow.Children.Add(big); statRow.Children.Add(toolsUsed);
        st.Children.Add(statRow);

        var bars = new UniformGrid { Columns = 7, Height = 56, Margin = new Thickness(0, 6, 0, 2) };
        foreach (int c in counts)
        {
            double h = Math.Max(5, c * 48.0 / max);
            bars.Children.Add(new Border
            {
                Width = 14, Height = h, CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(c > 0 ? Color.FromRgb(34, 197, 94) : Color.FromRgb(160, 160, 170)),
                Opacity = c > 0 ? 1.0 : 0.35,
                VerticalAlignment = VerticalAlignment.Bottom
            });
        }
        st.Children.Add(bars);

        var lblGrid = new UniformGrid { Columns = 7 };
        foreach (var dl in dayLabels)
        {
            var lt = new TextBlock { Text = dl, FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center };
            lt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
            lblGrid.Children.Add(lt);
        }
        st.Children.Add(lblGrid);
        return MakeBentoCard(st);
    }

    private Border BuildFavoritesCard()
    {
        var pinned = AppSettings.Current.PinnedToolIds.Select(ToolRegistry.GetById).Where(t => t != null).Cast<ToolDefinition>().ToList();
        var st = new StackPanel();
        var hdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var t = new TextBlock { Text = "Favorites", FontSize = 16, FontWeight = FontWeights.SemiBold };
        t.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        hdr.Children.Add(t);
        hdr.Children.Add(UiFactory.CreateLabel($"  {pinned.Count}", true, 12.5));
        st.Children.Add(hdr);

        if (pinned.Count == 0)
        {
            st.Children.Add(UiFactory.CreateLabel("Star any tool (or right-click a card) to pin your go-to utilities here.", true, 12.5));
        }
        else
        {
            foreach (var p in pinned)
            {
                var btn = CreateCommonToolButton(p);
                btn.Margin = new Thickness(0, 0, 0, 8);
                st.Children.Add(btn);
            }
        }
        return MakeBentoCard(st);
    }

    private Button MakeLinkButton(string text, Action onClick)
    {
        var b = new Button
        {
            Content = text,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0, 3, 6, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Cursor = Cursors.Hand
        };
        b.SetResourceReference(ForegroundProperty, "AppTextPrimaryBrush");
        b.Click += (_, _) => onClick();
        return b;
    }

    private Button CreateVisualToolCard(ToolDefinition tool)
    {
        bool isPinned = AppSettings.Current.PinnedToolIds.Contains(tool.Id);
        int uses = AppSettings.Current.ToolUseCounts.GetValueOrDefault(tool.Id);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(106) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var previewHost = new Grid();
        previewHost.Children.Add(ToolPreviewFactory.CreatePreview(tool, 104));

        if (tool.IsNew || uses > 0)
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            pill.SetResourceReference(Border.BackgroundProperty, tool.IsNew ? "AppAccentBrush" : "AppCardBrush");
            var pillTxt = new TextBlock
            {
                Text = tool.IsNew ? "New" : $"{uses}× used",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            };
            pillTxt.SetResourceReference(TextBlock.ForegroundProperty, tool.IsNew ? "AppAccentTextBrush" : "AppTextSecondaryBrush");
            pill.Child = pillTxt;
            previewHost.Children.Add(pill);
        }

        Grid.SetRow(previewHost, 0);
        root.Children.Add(previewHost);

        var title = new TextBlock
        {
            Text = tool.Name,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(2, 8, 2, 2)
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        Grid.SetRow(title, 1);
        root.Children.Add(title);

        var desc = new TextBlock
        {
            Text = tool.Description,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(2, 0, 2, 0)
        };
        desc.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        Grid.SetRow(desc, 2);
        root.Children.Add(desc);

        var btn = new Button { Content = root };
        btn.SetResourceReference(StyleProperty, "VisualToolCardStyle");
        btn.Click += (_, _) => OpenTool(tool);

        var ctx = new ContextMenu();
        var pinMenu = new MenuItem { Header = isPinned ? "Remove from Favorites" : "Add to Favorites" };
        pinMenu.Click += (_, _) => { AppSettings.Current.TogglePin(tool.Id); RefreshDashboard(); };
        ctx.Items.Add(pinMenu);
        btn.ContextMenu = ctx;
        return btn;
    }

    public void OpenTool(ToolDefinition tool)
    {
        _activeTool = tool;
        _inSettings = false;
        AppSettings.Current.RecordRecent(tool.Id);

        var catInfo = ToolCategories.Get(tool.Category);
        ActiveToolIcon.Text = tool.IconGlyph;
        ActiveToolIcon.Foreground = catInfo.AccentBrush;
        ActiveToolBreadcrumb.Text = $"{catInfo.DisplayName}  ·  {tool.Description}";
        ActiveToolTitle.Text = tool.Name;
        UpdatePinButton();

        try
        {
            ActiveToolContent.Content = tool.CreateView();
        }
        catch (Exception ex)
        {
            ActiveToolContent.Content = UiFactory.CreateCard("Error loading tool", UiFactory.CreateLabel(ex.ToString()));
        }

        RefreshDashboard();
    }

    private void UpdatePinButton()
    {
        if (_activeTool == null) return;
        bool pinned = AppSettings.Current.PinnedToolIds.Contains(_activeTool.Id);
        PinActiveToolIcon.Text = pinned ? "\uE735" : "\uE734";
        PinActiveToolIcon.SetResourceReference(TextBlock.ForegroundProperty, pinned ? "AppAccentBrush" : "AppTextSecondaryBrush");
    }

    private void BackToDashboard()
    {
        _activeTool = null;
        ActiveToolContent.Content = null;
        RefreshDashboard();
    }

    private void BackToDashboard_Click(object sender, RoutedEventArgs e) => BackToDashboard();

    private void PinActiveToolBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTool == null) return;
        AppSettings.Current.TogglePin(_activeTool.Id);
        UpdatePinButton();
    }

    private void HomeNavBtn_Click(object sender, RoutedEventArgs e) => SelectCategory(null);

    private void SettingsNavBtn_Click(object sender, RoutedEventArgs e)
    {
        _inSettings = true;
        _activeTool = null;
        RefreshDashboard();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        bool empty = string.IsNullOrEmpty(SearchBox.Text);
        SearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ClearSearchBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (_activeTool != null || _inSettings)
        {
            _activeTool = null;
            _inSettings = false;
        }
        RefreshDashboard();
    }

    private void ClearSearchBtn_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void DismissUpdateBanner_Click(object sender, RoutedEventArgs e)
    {
        UpdateBanner.Visibility = Visibility.Collapsed;
    }

    private async void BannerInstallUpdateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_latestUpdate == null) return;
        if (!string.IsNullOrEmpty(_latestUpdate.InstallerUrl))
        {
            BannerInstallUpdateBtn.IsEnabled = false;
            BannerInstallUpdateBtn.Content = "Downloading...";
            try
            {
                await UpdateService.DownloadAndLaunchUpdateAsync(_latestUpdate.InstallerUrl, new Progress<double>(p =>
                {
                    UpdateBannerText.Text = $"Downloading WebTools {_latestUpdate.TagName}... {p:0}%";
                }));
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                UpdateBannerText.Text = $"Update failed: {ex.Message}";
                BannerInstallUpdateBtn.IsEnabled = true;
                BannerInstallUpdateBtn.Content = "Download & Install";
            }
        }
        else
        {
            Process.Start(new ProcessStartInfo(_latestUpdate.ReleaseUrl) { UseShellExecute = true });
        }
    }

    private void BuildSettingsView()
    {
        SettingsStack.Children.Clear();
        var s = AppSettings.Current;

        var title = new TextBlock { Text = "Settings", FontSize = 24, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 14) };
        title.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        SettingsStack.Children.Add(title);

        // Updates Card (Check for Updates + Auto-Update Toggle)
        var autoUpdateToggle = UiFactory.CreateToggleSwitch("Automatically check for updates on startup", s.AutoCheckUpdates);
        autoUpdateToggle.Click += (_, _) => { s.AutoCheckUpdates = autoUpdateToggle.IsChecked == true; s.Save(); };
        var updateStatusLbl = UiFactory.CreateLabel($"Current version: v{UpdateService.CurrentVersion}", true, 12.5);
        var updateBar = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 4) };
        var installUpdateBtn = UiFactory.CreatePrimaryButton("Download & Install Update", "\uE896");
        installUpdateBtn.Visibility = _latestUpdate?.UpdateAvailable == true ? Visibility.Visible : Visibility.Collapsed;
        installUpdateBtn.Margin = new Thickness(8, 0, 0, 0);

        async Task RunInstallUpdateAsync(UpdateCheckResult upd)
        {
            if (!string.IsNullOrEmpty(upd.InstallerUrl))
            {
                updateBar.Visibility = Visibility.Visible;
                updateStatusLbl.Text = $"Downloading WebTools {upd.TagName} installer...";
                installUpdateBtn.IsEnabled = false;
                try
                {
                    await UpdateService.DownloadAndLaunchUpdateAsync(upd.InstallerUrl, new Progress<double>(p => updateBar.Value = p));
                    Application.Current.Shutdown();
                }
                catch (Exception ex)
                {
                    updateStatusLbl.Text = $"Update download failed: {ex.Message}";
                    installUpdateBtn.IsEnabled = true;
                }
            }
            else
            {
                Process.Start(new ProcessStartInfo(upd.ReleaseUrl) { UseShellExecute = true });
            }
        }

        installUpdateBtn.Click += async (_, _) =>
        {
            if (_latestUpdate != null) await RunInstallUpdateAsync(_latestUpdate);
        };

        var checkUpdateBtn = UiFactory.CreateSecondaryButton("Check for Updates", "\uE72C", async (_, _) =>
        {
            updateStatusLbl.Text = "Checking GitHub for updates...";
            try
            {
                var res = await UpdateService.CheckForUpdatesAsync();
                _latestUpdate = res;
                if (res.UpdateAvailable)
                {
                    updateStatusLbl.Text = $"Update available: WebTools {res.TagName} (you have v{UpdateService.CurrentVersion}).";
                    installUpdateBtn.Visibility = Visibility.Visible;
                    UpdateBannerText.Text = $"WebTools {res.TagName} is available (you have v{UpdateService.CurrentVersion}).";
                    UpdateBanner.Visibility = Visibility.Visible;
                }
                else
                {
                    updateStatusLbl.Text = $"You're up to date! (v{UpdateService.CurrentVersion})";
                    installUpdateBtn.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception ex)
            {
                updateStatusLbl.Text = $"Could not check for updates: {ex.Message}";
            }
        });

        var updBtnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 4) };
        updBtnRow.Children.Add(checkUpdateBtn);
        updBtnRow.Children.Add(installUpdateBtn);

        var updStack = new StackPanel();
        updStack.Children.Add(autoUpdateToggle);
        updStack.Children.Add(updBtnRow);
        updStack.Children.Add(updateStatusLbl);
        updStack.Children.Add(updateBar);
        SettingsStack.Children.Add(UiFactory.CreateCard("Updates", updStack));

        var themeCombo = UiFactory.CreateComboBox(new[] { "System (Windows Default)", "Light", "Dark" }, (int)s.Theme, 220);
        themeCombo.SelectionChanged += (_, _) =>
        {
            s.Theme = (AppThemePreference)themeCombo.SelectedIndex;
            s.Save();
            ThemeManager.ApplyTheme(s.Theme);
        };
        SettingsStack.Children.Add(UiFactory.CreateCard("Appearance",
            UiFactory.CreateSettingRow("App Theme", "Match Windows 10/11 Light or Dark mode automatically.", themeCombo)));

        var outPicker = UiFactory.CreateFolderPicker("Default Output Folder (blank = save next to input / Desktop)", s.DefaultOutputDir, path =>
        {
            s.DefaultOutputDir = path;
            s.Save();
        });
        var clearOutBtn = UiFactory.CreateSecondaryButton("Reset to Auto", null, (_, _) =>
        {
            outPicker.SelectedPath = "";
            s.DefaultOutputDir = "";
            s.Save();
        });
        clearOutBtn.Margin = new Thickness(0, 6, 0, 0);
        var outStack = new StackPanel();
        outStack.Children.Add(outPicker);
        outStack.Children.Add(clearOutBtn);
        SettingsStack.Children.Add(UiFactory.CreateCard("Files & Output", outStack));

        // Optional Local AI & yt-dlp Integrations with 1-Click Download Buttons
        var intBanner = UiFactory.CreateStatusBanner();
        var ollamaUrlBox = UiFactory.CreateTextBox("http://localhost:11434", s.OllamaUrl);
        ollamaUrlBox.Width = 220;
        ollamaUrlBox.TextChanged += (_, _) => { s.OllamaUrl = ollamaUrlBox.Text.Trim(); s.Save(); };
        var ollamaModelBox = UiFactory.CreateTextBox("llama3.2", s.OllamaModel);
        ollamaModelBox.Width = 220;
        ollamaModelBox.TextChanged += (_, _) => { s.OllamaModel = ollamaModelBox.Text.Trim(); s.Save(); };

        var dlOllamaBtn = UiFactory.CreateSecondaryButton("Download Ollama", "\uE896", (_, _) =>
            Process.Start(new ProcessStartInfo("https://ollama.com/download/windows") { UseShellExecute = true }));
        var testOllamaBtn = UiFactory.CreateSecondaryButton("Test Connection", "\uE968", async (_, _) =>
        {
            intBanner.ShowInfo("Checking local Ollama...");
            var models = await NlpSpeechService.ListOllamaModelsAsync(s.OllamaUrl);
            if (models.Count > 0) intBanner.ShowSuccess($"Connected! Models: {string.Join(", ", models)}");
            else intBanner.ShowWarning("Ollama not detected at " + s.OllamaUrl);
        });
        testOllamaBtn.Margin = new Thickness(6, 0, 0, 0);
        var ollamaBtns = new StackPanel { Orientation = Orientation.Horizontal };
        ollamaBtns.Children.Add(dlOllamaBtn); ollamaBtns.Children.Add(testOllamaBtn);

        var ytdlpBox = UiFactory.CreateFilePicker("yt-dlp.exe path (for X, TikTok, Vimeo, Reddit downloads)", "Executable|*.exe|All|*.*", false, p => { s.YtDlpPath = p; s.Save(); });
        ytdlpBox.SelectedPath = s.YtDlpPath;

        var dlYtDlpBtn = UiFactory.CreatePrimaryButton("Download yt-dlp.exe", "\uE896", async (_, _) =>
        {
            try
            {
                intBanner.ShowInfo("Downloading latest yt-dlp.exe from GitHub...");
                string toolsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WebTools", "tools");
                Directory.CreateDirectory(toolsDir);
                string dst = Path.Combine(toolsDir, "yt-dlp.exe");
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
                var bytes = await http.GetByteArrayAsync("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe");
                await File.WriteAllBytesAsync(dst, bytes);
                ytdlpBox.SelectedPath = dst;
                s.YtDlpPath = dst;
                s.Save();
                intBanner.ShowSuccess($"Downloaded yt-dlp.exe ({bytes.Length / 1048576.0:0.1} MB) to {dst}");
            }
            catch (Exception ex) { intBanner.ShowError($"Download failed: {ex.Message}"); }
        });
        dlYtDlpBtn.Margin = new Thickness(0, 6, 0, 4);

        var extStack = new StackPanel();
        extStack.Children.Add(UiFactory.CreateSettingRow("Ollama URL (Optional)", "Enhance Summarize & Ask a Document with a local LLM.", ollamaUrlBox));
        extStack.Children.Add(UiFactory.CreateSettingRow("Ollama Model", "Installed Ollama model name.", ollamaModelBox));
        extStack.Children.Add(UiFactory.CreateSettingRow("Ollama Setup", "Install Ollama for Windows or test local connection.", ollamaBtns));
        extStack.Children.Add(ytdlpBox);
        extStack.Children.Add(dlYtDlpBtn);
        extStack.Children.Add(intBanner);
        SettingsStack.Children.Add(UiFactory.CreateCard("Optional Local Integrations", extStack));

        var envStack = new StackPanel();
        envStack.Children.Add(UiFactory.CreateSettingRow("FFmpeg", null, UiFactory.CreateLabel(FindExe("ffmpeg.exe"), true, 12)));
        envStack.Children.Add(UiFactory.CreateSettingRow("Microsoft Edge (HTML/Web to PDF)", null, UiFactory.CreateLabel(FindEdge(), true, 12)));
        envStack.Children.Add(UiFactory.CreateSettingRow("Windows OCR Languages", null, UiFactory.CreateLabel(GetOcrInfo(), true, 12)));
        SettingsStack.Children.Add(UiFactory.CreateCard("System Capabilities", envStack));

        var resetStack = new StackPanel { Orientation = Orientation.Horizontal };
        resetStack.Children.Add(UiFactory.CreateSecondaryButton("Clear Recent History", null, (_, _) =>
        {
            s.RecentToolIds.Clear(); s.Save();
            MessageBox.Show("Recent history cleared.", "WebTools");
        }));
        var clearPin = UiFactory.CreateSecondaryButton("Clear Favorites", null, (_, _) =>
        {
            s.PinnedToolIds.Clear(); s.Save();
            MessageBox.Show("Favorites cleared.", "WebTools");
        });
        clearPin.Margin = new Thickness(8, 0, 0, 0);
        resetStack.Children.Add(clearPin);
        SettingsStack.Children.Add(UiFactory.CreateCard("History & Favorites", resetStack));
    }

    private static string FindExe(string exe)
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in paths)
        {
            var full = Path.Combine(p.Trim(), exe);
            if (File.Exists(full)) return full;
        }
        var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links", exe);
        return File.Exists(winget) ? winget : "Not found";
    }

    private static string FindEdge() =>
        new[] { @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", @"C:\Program Files\Microsoft\Edge\Application\msedge.exe" }
            .FirstOrDefault(File.Exists) ?? "Not found";

    private static string GetOcrInfo()
    {
        try
        {
            var langs = global::Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages;
            return langs.Count > 0 ? string.Join(", ", langs.Select(l => l.LanguageTag)) : "None";
        }
        catch { return "Unavailable"; }
    }
}
