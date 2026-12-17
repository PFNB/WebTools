using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using QRCoder;
using WinToolbox.Core;
using WinToolbox.Services;

namespace WinToolbox.Tools.Windows;

// 71. Network Speed Test (Side-by-Side Download & Upload Gauges + Metrics + History)
public sealed class NetworkSpeedTestTool : UserControl
{
    public NetworkSpeedTestTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();

        static System.Windows.Media.Geometry BuildArc(double cx, double cy, double r, double startDeg, double sweepDeg)
        {
            double s = startDeg * Math.PI / 180.0;
            double e = (startDeg + Math.Clamp(sweepDeg, 1, 359)) * Math.PI / 180.0;
            var p1 = new Point(cx + r * Math.Cos(s), cy + r * Math.Sin(s));
            var p2 = new Point(cx + r * Math.Cos(e), cy + r * Math.Sin(e));
            var fig = new System.Windows.Media.PathFigure { StartPoint = p1 };
            fig.Segments.Add(new System.Windows.Media.ArcSegment(p2, new Size(r, r), 0, sweepDeg > 180, System.Windows.Media.SweepDirection.Clockwise, true));
            return new System.Windows.Media.PathGeometry(new[] { fig });
        }

        static (Border Card, TextBlock ValueText, Action<double> SetMbps) CreateGaugeCard(string title, string subtitle, System.Windows.Media.Color accentColor)
        {
            var valTxt = new TextBlock { Text = "--", FontSize = 42, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            valTxt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");

            var arcBg = new System.Windows.Shapes.Path
            {
                Stroke = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(180, 180, 190)),
                Opacity = 0.3,
                StrokeThickness = 13,
                StrokeStartLineCap = System.Windows.Media.PenLineCap.Round,
                StrokeEndLineCap = System.Windows.Media.PenLineCap.Round,
                Data = BuildArc(95, 95, 80, 135, 270)
            };
            var arcFg = new System.Windows.Shapes.Path
            {
                Stroke = new System.Windows.Media.SolidColorBrush(accentColor),
                StrokeThickness = 13,
                StrokeStartLineCap = System.Windows.Media.PenLineCap.Round,
                StrokeEndLineCap = System.Windows.Media.PenLineCap.Round
            };

            void SetMbps(double mbps)
            {
                double frac = mbps <= 0 ? 0.02 : Math.Clamp(Math.Log10(Math.Max(1, mbps)) / 3.0, 0.04, 1.0);
                arcFg.Data = BuildArc(95, 95, 80, 135, 270.0 * frac);
            }
            SetMbps(0);

            var arcCanvas = new Canvas { Width = 190, Height = 190 };
            arcCanvas.Children.Add(arcBg);
            arcCanvas.Children.Add(arcFg);

            var gaugeGrid = new Grid { Width = 190, Height = 190, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 4) };
            gaugeGrid.Children.Add(arcCanvas);
            var centerStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            centerStack.Children.Add(valTxt);
            var mbpsLbl = UiFactory.CreateLabel("Mbps", true, 12.5);
            mbpsLbl.HorizontalAlignment = HorizontalAlignment.Center;
            centerStack.Children.Add(mbpsLbl);
            gaugeGrid.Children.Add(centerStack);

            return (UiFactory.CreateCard(title, gaugeGrid, subtitle), valTxt, SetMbps);
        }

        var (dlCard, dlBigTxt, setDlGauge) = CreateGaugeCard("Download", "How fast you receive files & stream", System.Windows.Media.Color.FromRgb(6, 182, 212));
        var (ulCard, ulBigTxt, setUlGauge) = CreateGaugeCard("Upload", "How fast you send files & share", System.Windows.Media.Color.FromRgb(16, 185, 129));

        var pingTxt = new TextBlock { Text = "-- ms", FontSize = 24, FontWeight = FontWeights.Bold };
        var jitterTxt = new TextBlock { Text = "-- ms", FontSize = 24, FontWeight = FontWeights.Bold };
        var ipTxt = new TextBlock { Text = "--", FontSize = 20, FontWeight = FontWeights.SemiBold };
        pingTxt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        jitterTxt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        ipTxt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");

        var qualityLbl = UiFactory.CreateLabel("Click Start Speed Test to measure download, upload, ping & jitter.", true, 13);
        qualityLbl.VerticalAlignment = VerticalAlignment.Center;
        var historyBox = UiFactory.CreateCodeBox(true, 110, true);
        historyBox.Text = "No tests run yet.";

        var startBtn = UiFactory.CreatePrimaryButton("Start Speed Test", "\uE968", async (_, _) =>
        {
            try
            {
                qualityLbl.Text = "Measuring latency...";
                var (ping, jitter) = await WindowsNativeService.MeasurePingAsync();
                pingTxt.Text = $"{ping:0.0} ms";
                jitterTxt.Text = $"{jitter:0.0} ms";

                try
                {
                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                    ipTxt.Text = (await http.GetStringAsync("https://api.ipify.org")).Trim();
                }
                catch { }

                qualityLbl.Text = "Measuring download speed (4 streams)...";
                double dl = await WindowsNativeService.MeasureDownloadMbpsAsync(new Progress<double>(mbps =>
                {
                    dlBigTxt.Text = $"{mbps:0.0}";
                    setDlGauge(mbps);
                }), CancellationToken.None);
                dlBigTxt.Text = $"{dl:0.0}";
                setDlGauge(dl);

                qualityLbl.Text = "Measuring upload speed (4 streams)...";
                double ul = await WindowsNativeService.MeasureUploadMbpsAsync(new Progress<double>(mbps =>
                {
                    ulBigTxt.Text = $"{mbps:0.0}";
                    setUlGauge(mbps);
                }), CancellationToken.None);
                ulBigTxt.Text = $"{ul:0.0}";
                setUlGauge(ul);

                qualityLbl.Text = dl >= 50 ? "Fast enough for 4K streaming and low-latency calls." : "Connected and measured.";
                if (historyBox.Text == "No tests run yet.") historyBox.Clear();
                historyBox.AppendText($"{DateTime.Now:HH:mm:ss}  •  ↓ {dl:0.0} Mbps  |  ↑ {ul:0.0} Mbps  |  Ping {ping:0.0} ms  |  Jitter {jitter:0.0} ms{Environment.NewLine}");
            }
            catch (Exception ex) { qualityLbl.Text = $"Speed test failed: {ex.Message}"; }
        });

        var actionBar = new DockPanel();
        DockPanel.SetDock(startBtn, Dock.Right);
        actionBar.Children.Add(startBtn);
        actionBar.Children.Add(qualityLbl);

        var statsGrid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var cPing = UiFactory.CreateCard("Latency", pingTxt, "Round-trip ping to 1.1.1.1");
        var cJit = UiFactory.CreateCard("Jitter", jitterTxt, "Connection stability");
        var cIp = UiFactory.CreateCard("Public IP", ipTxt, "External network address");
        Grid.SetColumn(cPing, 0); Grid.SetColumn(cJit, 2); Grid.SetColumn(cIp, 4);
        statsGrid.Children.Add(cPing); statsGrid.Children.Add(cJit); statsGrid.Children.Add(cIp);

        root.Children.Add(UiFactory.CreateCard(null, actionBar));
        root.Children.Add(UiFactory.CreateTwoColumnGrid(dlCard, ulCard, 14));
        root.Children.Add(statsGrid);
        root.Children.Add(UiFactory.CreateCard("History", historyBox));
        Content = scroll;
    }
}

// 72. Clipboard History
public sealed class ClipboardHistoryTool : UserControl
{
    public ClipboardHistoryTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var searchBox = UiFactory.CreateTextBox("Search clipboard history...", "");
        var pauseCheck = UiFactory.CreateCheckBox("Pause monitoring", WindowsNativeService.ClipboardHistory.IsPaused);
        var listPanel = new StackPanel();

        void Rebuild()
        {
            listPanel.Children.Clear();
            string q = searchBox.Text.Trim();
            var items = WindowsNativeService.ClipboardHistory.Entries
                .Where(e => string.IsNullOrEmpty(q) || e.Preview.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.Pinned)
                .ThenByDescending(e => e.Timestamp)
                .Take(50);

            foreach (var item in items)
            {
                var row = new DockPanel();
                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var copyBtn = UiFactory.CreateSecondaryButton("Copy", "\uE8C8", (_, _) => WindowsNativeService.ClipboardHistory.CopyEntryBack(item));
                var pinBtn = UiFactory.CreateSecondaryButton(item.Pinned ? "Unpin" : "Pin", "\uE718", (_, _) => { WindowsNativeService.ClipboardHistory.TogglePin(item.Id); Rebuild(); });
                pinBtn.Margin = new Thickness(6, 0, 0, 0);
                btns.Children.Add(copyBtn); btns.Children.Add(pinBtn);
                DockPanel.SetDock(btns, Dock.Right);
                row.Children.Add(btns);

                var info = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
                info.Children.Add(UiFactory.CreateLabel($"{(item.Pinned ? "★ " : "")}[{item.Kind}] {item.Timestamp:HH:mm:ss}", true, 11.5));
                info.Children.Add(UiFactory.CreateLabel(item.Preview, false, 13));
                row.Children.Add(info);

                listPanel.Children.Add(UiFactory.CreateCard(null, row));
            }
        }

        searchBox.TextChanged += (_, _) => Rebuild();
        pauseCheck.Click += (_, _) => WindowsNativeService.ClipboardHistory.IsPaused = pauseCheck.IsChecked == true;
        var clearBtn = UiFactory.CreateDangerButton("Clear Unpinned", "\uE74D", (_, _) => { WindowsNativeService.ClipboardHistory.ClearUnpinned(); Rebuild(); });
        var refreshBtn = UiFactory.CreateSecondaryButton("Refresh", "\uE72C", (_, _) => Rebuild());
        clearBtn.Margin = new Thickness(8, 0, 0, 0);

        Action handler = () => Dispatcher.BeginInvoke(Rebuild);
        WindowsNativeService.ClipboardHistory.HistoryChanged += handler;
        Unloaded += (_, _) => WindowsNativeService.ClipboardHistory.HistoryChanged -= handler;
        Rebuild();

        var topBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8) };
        topBar.Children.Add(refreshBtn); topBar.Children.Add(clearBtn);

        var s = new StackPanel();
        s.Children.Add(searchBox);
        s.Children.Add(pauseCheck);
        s.Children.Add(topBar);
        s.Children.Add(listPanel);
        root.Children.Add(UiFactory.CreateCard("Clipboard History", s));
        Content = scroll;
    }
}

// 73. Storage Explorer (Explore + Space Hogs + Drive Capacity Card)
public sealed class StorageExplorerTool : UserControl
{
    public StorageExplorerTool()
    {
        var drives = DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => d.Name).ToList();
        var folderPicker = UiFactory.CreateFolderPicker("Folder or Drive", drives.FirstOrDefault() ?? "C:\\");
        var foldersBox = UiFactory.CreateCodeBox(readOnly: true, height: 220, wrap: false);
        var filesBox = UiFactory.CreateCodeBox(readOnly: true, height: 170, wrap: false);
        var hogsPanel = new StackPanel { Visibility = Visibility.Collapsed };
        var explorePanel = new StackPanel();
        var banner = UiFactory.CreateStatusBanner();
        TextBlock sumVal = null!, sumSub = null!;

        var exploreBtn = UiFactory.CreatePrimaryButton("Explore", null, null);
        var hogsBtn = UiFactory.CreateSecondaryButton("Space Hogs", null, null);
        hogsBtn.Margin = new Thickness(6, 0, 0, 0);
        var modeBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        modeBar.Children.Add(exploreBtn); modeBar.Children.Add(hogsBtn);

        CancellationTokenSource? scanCts = null;
        var scanInlineBtn = UiFactory.CreatePrimaryButton("Scan Folder", "\uEDA2", null);
        var cancelInlineBtn = UiFactory.CreateDangerButton("Cancel", "\uE711", (_, _) => scanCts?.Cancel());
        cancelInlineBtn.Margin = new Thickness(8, 0, 0, 0);
        cancelInlineBtn.Visibility = Visibility.Collapsed;

        async Task RunExploreScanAsync()
        {
            string target = folderPicker.SelectedPath;
            if (!Directory.Exists(target)) { banner.ShowWarning("Select an existing folder or drive."); return; }
            scanCts?.Cancel();
            scanCts = new CancellationTokenSource();
            var ct = scanCts.Token;
            scanInlineBtn.IsEnabled = false;
            cancelInlineBtn.Visibility = Visibility.Visible;
            foldersBox.Clear();
            filesBox.Clear();
            banner.ShowInfo($"Scanning {target}...");

            try
            {
                var topFiles = new List<(string Path, long Size)>();
                var node = await WindowsNativeService.ScanStorageAsync(target, topFiles,
                    new Progress<string>(msg => Dispatcher.BeginInvoke(() => banner.ShowInfo(msg))), ct);

                foldersBox.Text = string.Join(Environment.NewLine,
                    node.Children.Take(40).Select(c => $"{c.SizeBytes / 1048576.0,9:0.0} MB  ({c.FileCount,6:N0} files)  {c.FullPath}"));
                filesBox.Text = string.Join(Environment.NewLine,
                    topFiles.Take(40).Select(f => $"{f.Size / 1048576.0,9:0.0} MB  {f.Path}"));
                sumVal.Text = $"{node.SizeBytes / 1073741824.0:0.00} GB";
                sumSub.Text = $"Across {node.FileCount:N0} files";
                banner.ShowSuccess($"Scanned {node.FileCount:N0} files in {target}.");
            }
            catch (OperationCanceledException) { banner.ShowWarning("Scan cancelled."); }
            catch (Exception ex) { banner.ShowError(ex.Message); }
            finally
            {
                scanInlineBtn.IsEnabled = true;
                cancelInlineBtn.Visibility = Visibility.Collapsed;
            }
        }

        scanInlineBtn.Click += async (_, _) => await RunExploreScanAsync();
        var scanBtn = UiFactory.CreatePrimaryButton("Analyze Storage", "\uEDA2", async (_, _) => await RunExploreScanAsync());

        void LoadSpaceHogs()
        {
            hogsPanel.Children.Clear();
            var candidates = new (string Name, string Desc, string Path)[]
            {
                ("User Temp Folder", "Temporary files left by installers and apps.", Path.GetTempPath()),
                ("NuGet Package Cache", "Cached .NET NuGet packages.", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages")),
                ("npm Cache", "Cached Node.js npm packages.", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm-cache")),
                ("Downloads Folder", "Downloaded installers, archives, and media.", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))
            };
            long tot = 0;
            foreach (var c in candidates)
            {
                long bytes = 0;
                if (Directory.Exists(c.Path))
                {
                    try
                    {
                        bytes = Directory.EnumerateFiles(c.Path, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                            .Take(4000).Sum(f => { try { return new FileInfo(f).Length; } catch { return 0L; } });
                    }
                    catch { }
                }
                tot += bytes;
                var openBtn = UiFactory.CreateSecondaryButton($"{bytes / 1048576.0:0.0} MB  ›", null, (_, _) => ToolExecutionRunner.OpenFolderAndSelect(c.Path));
                hogsPanel.Children.Add(UiFactory.CreateSettingRow(c.Name, c.Desc, openBtn));
            }
            if (sumVal != null) sumVal.Text = $"{tot / 1073741824.0:0.00} GB";
            if (sumSub != null) sumSub.Text = "Found in common Windows caches";
        }

        var scanRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
        scanRow.Children.Add(scanInlineBtn);
        scanRow.Children.Add(cancelInlineBtn);

        explorePanel.Children.Add(folderPicker);
        explorePanel.Children.Add(scanRow);
        explorePanel.Children.Add(banner);
        explorePanel.Children.Add(UiFactory.CreateLabel("Largest Folders", true, 12));
        explorePanel.Children.Add(foldersBox);
        explorePanel.Children.Add(UiFactory.CreateLabel("Largest Files", true, 12));
        explorePanel.Children.Add(filesBox);

        var exploreCard = UiFactory.CreateCard("Explore Storage", explorePanel);
        var hogCard = UiFactory.CreateCard("Space Hogs", hogsPanel);
        hogCard.Visibility = Visibility.Collapsed;

        var mainStack = new StackPanel();
        mainStack.Children.Add(modeBar);
        mainStack.Children.Add(exploreCard);
        mainStack.Children.Add(hogCard);

        exploreBtn.Click += (_, _) =>
        {
            exploreCard.Visibility = Visibility.Visible; hogCard.Visibility = Visibility.Collapsed;
            exploreBtn.SetResourceReference(StyleProperty, "PrimaryAccentButtonStyle");
            hogsBtn.SetResourceReference(StyleProperty, "SecondaryButtonStyle");
        };
        hogsBtn.Click += (_, _) =>
        {
            exploreCard.Visibility = Visibility.Collapsed; hogCard.Visibility = Visibility.Visible;
            hogsBtn.SetResourceReference(StyleProperty, "PrimaryAccentButtonStyle");
            exploreBtn.SetResourceReference(StyleProperty, "SecondaryButtonStyle");
            LoadSpaceHogs();
        };

        // Right Drive Capacity Card
        var sysDrive = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady);
        var drvStack = new StackPanel();
        if (sysDrive != null)
        {
            double totalGb = sysDrive.TotalSize / 1073741824.0;
            double freeGb = sysDrive.TotalFreeSpace / 1073741824.0;
            double usedGb = totalGb - freeGb;
            drvStack.Children.Add(new ProgressBar { Height = 10, Minimum = 0, Maximum = totalGb, Value = usedGb, Margin = new Thickness(0, 4, 0, 8) });
            drvStack.Children.Add(UiFactory.CreateLabel($"Used: {usedGb:0.1} GB   •   Free: {freeGb:0.1} GB", true, 12));
        }
        var drvCard = UiFactory.CreateCard($"System Drive ({sysDrive?.Name ?? "C:\\"})", drvStack);
        var sumCard = UiFactory.CreateSummaryActionCard("Found", "0.00 GB", "Click Analyze to scan drive", scanBtn, out sumVal, out sumSub);
        LoadSpaceHogs();

        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, drvCard, sumCard) };
    }
}

// 74. Wi-Fi Password & QR
public sealed class WifiPasswordTool : UserControl
{
    public WifiPasswordTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var profiles = WindowsNativeService.GetWifiProfiles();
        var profileCombo = UiFactory.CreateComboBox(profiles.Count > 0 ? profiles.Select(p => p.Ssid) : new[] { "No saved Wi-Fi profiles" }, 0, 260);
        var pwdBox = UiFactory.CreateTextBox("", "", true);
        var qrImg = new Image { Width = 200, Height = 200, Margin = new Thickness(0, 10, 0, 10) };
        var banner = UiFactory.CreateStatusBanner();

        void ShowSelected()
        {
            if (profiles.Count == 0 || profileCombo.SelectedIndex < 0) return;
            var p = profiles[profileCombo.SelectedIndex];
            pwdBox.Text = string.IsNullOrEmpty(p.Password) ? "(Open or Enterprise / No key)" : p.Password;
            string payload = $"WIFI:T:WPA;S:{p.Ssid};P:{p.Password};;";
            var png = FileToolsService.GenerateQrPng(payload, QRCodeGenerator.ECCLevel.M, System.Drawing.Color.Black, System.Drawing.Color.White, 10);
            qrImg.Source = WinRtVisionService.BytesToBitmapImage(png);
        }

        profileCombo.SelectionChanged += (_, _) => ShowSelected();
        ShowSelected();

        var copyBtn = UiFactory.CreatePrimaryButton("Copy Password", "\uE8C8", (_, _) =>
        {
            Clipboard.SetText(pwdBox.Text);
            banner.ShowSuccess("Wi-Fi password copied to clipboard.");
        });

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Saved Wi-Fi Network", null, profileCombo));
        s.Children.Add(UiFactory.CreateSettingRow("Wi-Fi Password", null, pwdBox));
        s.Children.Add(qrImg);
        s.Children.Add(copyBtn);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Wi-Fi Password & Share QR", s));
        Content = scroll;
    }
}

// 75. Disk Speed Test
public sealed class DiskSpeedTestTool : UserControl
{
    public DiskSpeedTestTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var drives = DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => d.Name).ToList();
        var driveCombo = UiFactory.CreateComboBox(drives, 0, 140);
        var sizeCombo = UiFactory.CreateComboBox(new[] { "64 MB", "128 MB", "256 MB", "512 MB" }, 1, 140);
        var resText = UiFactory.CreateCodeBox(readOnly: true, height: 150, wrap: true);
        var banner = UiFactory.CreateStatusBanner();

        var runBtn = UiFactory.CreatePrimaryButton("Run Disk Benchmark", "\uEDA2", async (_, _) =>
        {
            string drive = driveCombo.SelectedItem?.ToString() ?? "C:\\";
            int sizeMb = sizeCombo.SelectedIndex switch { 0 => 64, 2 => 256, 3 => 512, _ => 128 };
            try
            {
                var (sw, sr, rw, rr) = await WindowsNativeService.RunDiskSpeedTestAsync(
                    drive, sizeMb, new Progress<string>(m => banner.ShowInfo(m)), CancellationToken.None);
                resText.Text =
                    $"Drive: {drive} ({sizeMb} MB test)\n\n" +
                    $"Sequential Write:  {sw,8:0.0} MB/s\n" +
                    $"Sequential Read:   {sr,8:0.0} MB/s\n" +
                    $"Random 4K Write:   {rw,8:0.00} MB/s\n" +
                    $"Random 4K Read:    {rr,8:0.00} MB/s";
                banner.ShowSuccess("Disk benchmark completed!");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        });

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Target Drive", null, driveCombo),
            UiFactory.CreateSettingRow("Test File Size", null, sizeCombo)));
        runBtn.Margin = new Thickness(0, 8, 0, 8);
        s.Children.Add(runBtn);
        s.Children.Add(banner);
        s.Children.Add(resText);
        root.Children.Add(UiFactory.CreateCard("Disk Speed Test", s));
        Content = scroll;
    }
}

// 76. Battery Health (Bento Capacity Hero Card + Cycle Count + Charge Status)
public sealed class BatteryHealthTool : UserControl
{
    public BatteryHealthTool()
    {
        var b = WindowsNativeService.GetBatteryHealth();
        var banner = UiFactory.CreateStatusBanner();

        var pctText = new TextBlock
        {
            Text = b.HasBattery ? (b.HealthPct > 0 ? $"{b.HealthPct:0}%" : $"{b.ChargePct}%") : "AC",
            FontSize = 48,
            FontWeight = FontWeights.Bold
        };
        pctText.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");

        var healthDesc = UiFactory.CreateLabel(
            b.HasBattery
                ? (b.HealthPct > 0 ? $"Your battery holds {b.HealthPct:0.0}% of its original design capacity." : "Battery detected. Cycle & wear details depend on ACPI BIOS.")
                : "No battery detected (Desktop PC or AC-only workstation).",
            true, 12.5);

        var bar = new ProgressBar
        {
            Height = 10,
            Minimum = 0,
            Maximum = 100,
            Value = b.HasBattery ? (b.HealthPct > 0 ? b.HealthPct : b.ChargePct) : 100,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(34, 197, 94)),
            Margin = new Thickness(0, 28, 0, 6)
        };
        var capRow = new DockPanel();
        var rightCap = UiFactory.CreateLabel(b.DesignMwh > 0 ? $"Design {b.DesignMwh:N0} mWh" : "", true, 11.5);
        DockPanel.SetDock(rightCap, Dock.Right);
        capRow.Children.Add(rightCap);
        capRow.Children.Add(UiFactory.CreateLabel(b.FullChargeMwh > 0 ? $"Now {b.FullChargeMwh:N0} mWh" : "", true, 11.5));

        var heroStack = new StackPanel();
        heroStack.Children.Add(pctText);
        heroStack.Children.Add(healthDesc);
        heroStack.Children.Add(bar);
        heroStack.Children.Add(capRow);

        var reportBtn = UiFactory.CreatePrimaryButton("Generate Full Windows Battery Report", "\uE8A5", (_, _) =>
        {
            string outHtml = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "battery-report.html");
            WindowsNativeService.RunProcessOutput("powercfg", $"/batteryreport /output \"{outHtml}\"");
            if (File.Exists(outHtml))
            {
                Process.Start(new ProcessStartInfo(outHtml) { UseShellExecute = true });
                banner.ShowSuccess($"Opened {outHtml}");
            }
        });
        reportBtn.Margin = new Thickness(0, 8, 0, 0);

        var mainStack = new StackPanel();
        mainStack.Children.Add(UiFactory.CreateCard("Maximum capacity", heroStack));
        mainStack.Children.Add(UiFactory.CreateCard("Detailed Report", new StackPanel { Children = { reportBtn, banner } }));

        var rightStack = new StackPanel();
        var cycVal = new TextBlock { Text = b.CycleCount > 0 ? $"{b.CycleCount:N0}" : "--", FontSize = 28, FontWeight = FontWeights.Bold };
        cycVal.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        rightStack.Children.Add(UiFactory.CreateCard("Cycle count", cycVal, "Full charge cycles"));

        var chgVal = new TextBlock { Text = b.HasBattery ? $"{b.ChargePct}%" : "100%", FontSize = 28, FontWeight = FontWeights.Bold };
        chgVal.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        rightStack.Children.Add(UiFactory.CreateCard("Charge", chgVal, b.IsCharging ? "Connected to power" : "On battery"));

        var voltVal = new TextBlock { Text = b.VoltageMv > 0 ? $"{b.VoltageMv / 1000.0:0.00} V" : "-- V", FontSize = 22, FontWeight = FontWeights.SemiBold };
        voltVal.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        rightStack.Children.Add(UiFactory.CreateCard("Voltage", voltVal));

        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, rightStack) };
    }
}

// 77. Keep Awake
public sealed class KeepAwakeTool : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime? _until;

    public KeepAwakeTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var activeCheck = UiFactory.CreateCheckBox("Keep PC Awake (prevent sleep)", false);
        var displayCheck = UiFactory.CreateCheckBox("Also keep display turned on", true);
        var durCombo = UiFactory.CreateComboBox(new[] { "Indefinitely", "30 minutes", "1 hour", "2 hours", "4 hours" }, 0, 180);
        var statusLbl = UiFactory.CreateLabel("Status: Inactive (Normal Windows power plan)", false, 13.5);

        void Apply()
        {
            bool on = activeCheck.IsChecked == true;
            WindowsNativeService.SetKeepAwake(on, displayCheck.IsChecked == true);
            if (!on)
            {
                _until = null;
                _timer.Stop();
                statusLbl.Text = "Status: Inactive (Normal Windows power plan)";
                return;
            }
            int mins = durCombo.SelectedIndex switch { 1 => 30, 2 => 60, 3 => 120, 4 => 240, _ => 0 };
            _until = mins > 0 ? DateTime.UtcNow.AddMinutes(mins) : null;
            _timer.Start();
            statusLbl.Text = mins > 0 ? $"Status: Awake for {mins} minutes" : "Status: Awake indefinitely";
        }

        _timer.Tick += (_, _) =>
        {
            if (_until.HasValue)
            {
                var rem = _until.Value - DateTime.UtcNow;
                if (rem <= TimeSpan.Zero)
                {
                    activeCheck.IsChecked = false;
                    Apply();
                }
                else
                {
                    statusLbl.Text = $"Status: Awake ({rem:hh\\:mm\\:ss} remaining)";
                }
            }
        };

        activeCheck.Click += (_, _) => Apply();
        displayCheck.Click += (_, _) => { if (activeCheck.IsChecked == true) Apply(); };
        durCombo.SelectionChanged += (_, _) => { if (activeCheck.IsChecked == true) Apply(); };

        var s = new StackPanel();
        s.Children.Add(activeCheck);
        s.Children.Add(displayCheck);
        s.Children.Add(UiFactory.CreateSettingRow("Duration", null, durCombo));
        statusLbl.Margin = new Thickness(0, 10, 0, 0);
        s.Children.Add(statusLbl);
        root.Children.Add(UiFactory.CreateCard("Keep Windows Awake", s));
        Content = scroll;
    }
}

// 78. Uninstall App + Leftover Scanner
public sealed class UninstallAppTool : UserControl
{
    public UninstallAppTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var searchBox = UiFactory.CreateTextBox("Search installed apps...", "");
        var listBox = new ListBox { Height = 260, FontSize = 12.5 };
        listBox.SetResourceReference(Control.BackgroundProperty, "AppCodeBgBrush");
        listBox.SetResourceReference(Control.ForegroundProperty, "AppTextPrimaryBrush");
        var banner = UiFactory.CreateStatusBanner();

        var allApps = WindowsNativeService.GetInstalledApps();
        List<InstalledAppInfo> shown = new();

        void Filter()
        {
            string q = searchBox.Text.Trim();
            shown = allApps.Where(a => string.IsNullOrEmpty(q) ||
                a.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            listBox.Items.Clear();
            foreach (var a in shown)
                listBox.Items.Add($"{a.DisplayName}  {(string.IsNullOrEmpty(a.Version) ? "" : $"v{a.Version}")}  —  {a.Publisher}  {a.SizeText}");
        }

        searchBox.TextChanged += (_, _) => Filter();
        Filter();

        var uninstallBtn = UiFactory.CreatePrimaryButton("Run Uninstaller", "\uE74D", (_, _) =>
        {
            if (listBox.SelectedIndex < 0) return;
            var app = shown[listBox.SelectedIndex];
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c {app.UninstallString}") { UseShellExecute = true });
                banner.ShowInfo($"Launched uninstaller for {app.DisplayName}.");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        });

        var leftoversBtn = UiFactory.CreateSecondaryButton("Scan AppData Leftovers", "\uE721", (_, _) =>
        {
            if (listBox.SelectedIndex < 0) return;
            var app = shown[listBox.SelectedIndex];
            string key = app.DisplayName.Split(' ')[0];
            var dirs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            };
            var found = dirs.SelectMany(d => Directory.GetDirectories(d))
                .Where(p => Path.GetFileName(p).Contains(key, StringComparison.OrdinalIgnoreCase))
                .ToList();
            banner.ShowInfo(found.Count == 0 ? "No obvious AppData leftovers found." : "Found: " + string.Join(", ", found));
        });
        leftoversBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
        bar.Children.Add(uninstallBtn); bar.Children.Add(leftoversBtn);

        var s = new StackPanel();
        s.Children.Add(searchBox);
        listBox.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(listBox);
        s.Children.Add(bar);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard($"Uninstall Apps ({allApps.Count} detected)", s));
        Content = scroll;
    }
}

// 79. Presentation Mode
public sealed class PresentationModeTool : UserControl
{
    public PresentationModeTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var hideIconsCheck = UiFactory.CreateCheckBox("Hide Desktop Icons (instant, no Explorer restart)", !WindowsNativeService.AreDesktopIconsVisible());
        var autoHideTaskbarCheck = UiFactory.CreateCheckBox("Auto-hide Windows Taskbar", WindowsNativeService.IsTaskbarAutoHide());
        var keepAwakeCheck = UiFactory.CreateCheckBox("Keep PC & Display Awake", false);
        var banner = UiFactory.CreateStatusBanner();

        hideIconsCheck.Click += (_, _) => WindowsNativeService.SetDesktopIconsVisible(hideIconsCheck.IsChecked != true);
        autoHideTaskbarCheck.Click += (_, _) => WindowsNativeService.SetTaskbarAutoHide(autoHideTaskbarCheck.IsChecked == true);
        keepAwakeCheck.Click += (_, _) => WindowsNativeService.SetKeepAwake(keepAwakeCheck.IsChecked == true, true);

        var enableAll = UiFactory.CreatePrimaryButton("Enable Presentation Mode", "\uE7F4", (_, _) =>
        {
            hideIconsCheck.IsChecked = true; WindowsNativeService.SetDesktopIconsVisible(false);
            autoHideTaskbarCheck.IsChecked = true; WindowsNativeService.SetTaskbarAutoHide(true);
            keepAwakeCheck.IsChecked = true; WindowsNativeService.SetKeepAwake(true, true);
            banner.ShowSuccess("Presentation Mode enabled!");
        });

        var restoreAll = UiFactory.CreateSecondaryButton("Restore Normal Desktop", "\uE7A7", (_, _) =>
        {
            hideIconsCheck.IsChecked = false; WindowsNativeService.SetDesktopIconsVisible(true);
            autoHideTaskbarCheck.IsChecked = false; WindowsNativeService.SetTaskbarAutoHide(false);
            keepAwakeCheck.IsChecked = false; WindowsNativeService.SetKeepAwake(false, false);
            banner.ShowInfo("Restored desktop icons, taskbar, and power plan.");
        });
        restoreAll.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
        bar.Children.Add(enableAll); bar.Children.Add(restoreAll);

        var s = new StackPanel();
        s.Children.Add(hideIconsCheck);
        s.Children.Add(autoHideTaskbarCheck);
        s.Children.Add(keepAwakeCheck);
        s.Children.Add(bar);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Presentation Mode (Screen-Share Ready)", s));
        Content = scroll;
    }
}
