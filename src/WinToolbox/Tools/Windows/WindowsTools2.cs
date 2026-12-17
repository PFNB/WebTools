using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WinToolbox.Core;
using WinToolbox.Services;
using WinToolbox.Windows;

namespace WinToolbox.Tools.Windows;

// 80. Clean Keyboard
public sealed class CleanKeyboardTool : UserControl
{
    public CleanKeyboardTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var desc = UiFactory.CreateLabel("Temporarily locks all keyboard input using a low-level Windows hook so you can wipe your keyboard cleanly. Hold the mouse button for 2 seconds on the on-screen button to unlock.", false, 13);
        var lockBtn = UiFactory.CreatePrimaryButton("Lock Keyboard Now", "\uE765", (_, _) =>
        {
            var win = new CleanKeyboardWindow { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        });
        lockBtn.Margin = new Thickness(0, 12, 0, 0);
        var s = new StackPanel();
        s.Children.Add(desc);
        s.Children.Add(lockBtn);
        root.Children.Add(UiFactory.CreateCard("Clean Keyboard Lock", s));
        Content = scroll;
    }
}

// 81. Dead Pixel Test
public sealed class DeadPixelTestTool : UserControl
{
    public DeadPixelTestTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var allMons = UiFactory.CreateCheckBox("Span across all connected monitors", true);
        var startBtn = UiFactory.CreatePrimaryButton("Start Fullscreen Dead Pixel Test", "\uE7F4", (_, _) =>
        {
            var win = new DeadPixelWindow(allMons.IsChecked == true);
            win.ShowDialog();
        });
        startBtn.Margin = new Thickness(0, 10, 0, 0);
        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateLabel("Cycles through Pure Red, Green, Blue, White, Black, 50% Gray, Gradients, and Subpixel Checkerboard. Click/Space to advance, Esc to exit.", false, 13));
        s.Children.Add(allMons);
        s.Children.Add(startBtn);
        root.Children.Add(UiFactory.CreateCard("Dead Pixel & Display Uniformity Test", s));
        Content = scroll;
    }
}

// 82. Eject All Disks
public sealed class EjectAllDisksTool : UserControl
{
    public EjectAllDisksTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var listPanel = new StackPanel();
        var banner = UiFactory.CreateStatusBanner();

        void Refresh()
        {
            listPanel.Children.Clear();
            var drives = WindowsNativeService.GetRemovableDrives();
            if (drives.Count == 0)
            {
                listPanel.Children.Add(UiFactory.CreateLabel("No removable USB drives currently connected.", true));
                return;
            }
            foreach (var d in drives)
            {
                var btn = UiFactory.CreateSecondaryButton("Eject", "\uE894", (_, _) =>
                {
                    if (WindowsNativeService.EjectDrive(d.DriveLetter))
                    {
                        banner.ShowSuccess($"Safely ejected {d.DriveLetter} ({d.VolumeLabel}).");
                        Refresh();
                    }
                    else banner.ShowWarning($"Could not eject {d.DriveLetter} (in use).");
                });
                listPanel.Children.Add(UiFactory.CreateSettingRow(
                    $"{d.DriveLetter}  {d.VolumeLabel}",
                    $"{d.FileSystem}  •  {d.FreeBytes / 1073741824.0:0.0} GB free of {d.TotalBytes / 1073741824.0:0.0} GB",
                    btn));
            }
        }
        Refresh();

        var ejectAll = UiFactory.CreatePrimaryButton("Eject All Removable Disks", "\uE894", (_, _) =>
        {
            var drives = WindowsNativeService.GetRemovableDrives();
            int ok = drives.Count(d => WindowsNativeService.EjectDrive(d.DriveLetter));
            banner.ShowSuccess($"Ejected {ok} of {drives.Count} removable drive(s).");
            Refresh();
        });
        var refBtn = UiFactory.CreateSecondaryButton("Refresh", "\uE72C", (_, _) => Refresh());
        refBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(ejectAll); bar.Children.Add(refBtn);

        var s = new StackPanel();
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(listPanel);
        root.Children.Add(UiFactory.CreateCard("Eject All Removable Disks", s));
        Content = scroll;
    }
}

// 83. Login & Background Items (Startup Manager)
public sealed class StartupItemsTool : UserControl
{
    public StartupItemsTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var listPanel = new StackPanel();
        var banner = UiFactory.CreateStatusBanner();

        void Refresh()
        {
            listPanel.Children.Clear();
            var items = WindowsNativeService.GetStartupItems();
            foreach (var item in items)
            {
                var controls = new StackPanel { Orientation = Orientation.Horizontal };
                if (item.Location != "Startup Folder")
                {
                    var toggle = UiFactory.CreateCheckBox(item.IsEnabled ? "Enabled" : "Disabled", item.IsEnabled);
                    toggle.Margin = new Thickness(0, 0, 8, 0);
                    toggle.Click += (_, _) =>
                    {
                        try
                        {
                            WindowsNativeService.SetRegistryStartupEnabled(item, toggle.IsChecked == true);
                            Refresh();
                        }
                        catch (Exception ex) { banner.ShowWarning($"May require Admin: {ex.Message}"); }
                    };
                    controls.Children.Add(toggle);
                }
                var del = UiFactory.CreateDangerButton("Remove", "\uE74D", (_, _) =>
                {
                    try { WindowsNativeService.DeleteStartupItem(item); Refresh(); }
                    catch (Exception ex) { banner.ShowWarning($"May require Admin: {ex.Message}"); }
                });
                controls.Children.Add(del);
                listPanel.Children.Add(UiFactory.CreateSettingRow($"{item.Name}  [{item.Location}]", item.Command, controls));
            }
        }
        Refresh();

        var refBtn = UiFactory.CreateSecondaryButton("Refresh", "\uE72C", (_, _) => Refresh());
        var s = new StackPanel();
        s.Children.Add(refBtn);
        s.Children.Add(banner);
        s.Children.Add(listPanel);
        root.Children.Add(UiFactory.CreateCard("Login & Startup Items", s));
        Content = scroll;
    }
}

// 84. Unblock Downloaded Files (Windows Mark-of-the-Web Fixer)
public sealed class UnblockFilesTool : UserControl
{
    public UnblockFilesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Downloaded Files (.exe, .msi, .zip, .ps1, .dll, etc.)", "All Files|*.*", false);
        var infoBox = UiFactory.CreateCodeBox(readOnly: true, height: 150, wrap: true);
        var banner = UiFactory.CreateStatusBanner();

        void Inspect()
        {
            var lines = new List<string>();
            foreach (var f in picker.Files)
            {
                var (blk, zone, sig) = WindowsNativeService.InspectFileSecurity(f);
                lines.Add($"{Path.GetFileName(f)} -> {(blk ? "BLOCKED (Zone.Identifier)" : "Unblocked")}  |  {sig}");
            }
            infoBox.Text = string.Join(Environment.NewLine, lines);
        }

        picker.FilesChanged += Inspect;

        var unblockBtn = UiFactory.CreatePrimaryButton("Unblock All Selected Files", "\uE785", (_, _) =>
        {
            int count = picker.Files.Count(WindowsNativeService.UnblockFile);
            Inspect();
            banner.ShowSuccess($"Removed Mark-of-the-Web quarantine from {count} file(s).");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(infoBox);
        unblockBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(unblockBtn);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Unblock Downloaded Files (Fix SmartScreen / Zone.Identifier)", s));
        Content = scroll;
    }
}

// 85. Reset Permissions (Windows Privacy & App Permissions)
public sealed class AppPermissionsTool : UserControl
{
    public AppPermissionsTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var caps = new (string Label, string Key, string Uri)[]
        {
            ("Camera", "webcam", "ms-settings:privacy-webcam"),
            ("Microphone", "microphone", "ms-settings:privacy-microphone"),
            ("Location", "location", "ms-settings:privacy-location"),
            ("Notifications", "userNotificationListener", "ms-settings:privacy-notifications"),
            ("Documents Library", "documentsLibrary", "ms-settings:privacy-documents"),
            ("Pictures Library", "picturesLibrary", "ms-settings:privacy-pictures")
        };

        var capCombo = UiFactory.CreateComboBox(caps.Select(c => c.Label), 0, 200);
        var listPanel = new StackPanel();
        var banner = UiFactory.CreateStatusBanner();

        void LoadCap()
        {
            listPanel.Children.Clear();
            var c = caps[capCombo.SelectedIndex];
            using var key = Registry.CurrentUser.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\{c.Key}");
            string globalVal = key?.GetValue("Value")?.ToString() ?? "Allow";
            var globalToggle = UiFactory.CreateCheckBox($"Allow apps to access {c.Label} (Global)", globalVal.Equals("Allow", StringComparison.OrdinalIgnoreCase));
            globalToggle.Click += (_, _) =>
            {
                using var wk = Registry.CurrentUser.CreateSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\{c.Key}", true);
                wk.SetValue("Value", globalToggle.IsChecked == true ? "Allow" : "Deny");
                banner.ShowSuccess($"Updated {c.Label} global consent.");
            };
            listPanel.Children.Add(globalToggle);

            if (key != null)
            {
                foreach (var sub in key.GetSubKeyNames().Take(30))
                {
                    using var sk = key.OpenSubKey(sub);
                    string v = sk?.GetValue("Value")?.ToString() ?? "Allow";
                    var cb = UiFactory.CreateCheckBox(sub.Replace("#", "\\"), v.Equals("Allow", StringComparison.OrdinalIgnoreCase));
                    string subName = sub;
                    cb.Click += (_, _) =>
                    {
                        using var wsk = Registry.CurrentUser.CreateSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\{c.Key}\{subName}", true);
                        wsk.SetValue("Value", cb.IsChecked == true ? "Allow" : "Deny");
                    };
                    listPanel.Children.Add(cb);
                }
            }
        }

        capCombo.SelectionChanged += (_, _) => LoadCap();
        LoadCap();

        var winSettingsBtn = UiFactory.CreateSecondaryButton("Open in Windows Settings", "\uE713", (_, _) =>
        {
            Process.Start(new ProcessStartInfo(caps[capCombo.SelectedIndex].Uri) { UseShellExecute = true });
        });
        winSettingsBtn.Margin = new Thickness(8, 0, 0, 0);

        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        top.Children.Add(capCombo); top.Children.Add(winSettingsBtn);

        var s = new StackPanel();
        s.Children.Add(top);
        s.Children.Add(banner);
        s.Children.Add(listPanel);
        root.Children.Add(UiFactory.CreateCard("Windows App Privacy & Permissions", s));
        Content = scroll;
    }
}

// 86. Hidden Windows Settings
public sealed class HiddenSettingsTool : UserControl
{
    public HiddenSettingsTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var list = new StackPanel();
        var banner = UiFactory.CreateStatusBanner();

        void AddRegistryToggle(string title, string desc, string subKey, string valName, int onVal, int offVal, bool requiresAdmin = false)
        {
            int cur = 0;
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(subKey);
                if (k?.GetValue(valName) is int v) cur = v;
            }
            catch { }
            var cb = UiFactory.CreateCheckBox(title, cur == onVal);
            cb.Click += (_, _) =>
            {
                try
                {
                    using var k = Registry.CurrentUser.CreateSubKey(subKey, true);
                    k.SetValue(valName, cb.IsChecked == true ? onVal : offVal, RegistryValueKind.DWord);
                    banner.ShowSuccess($"Applied: {title}");
                }
                catch (Exception ex) { banner.ShowWarning($"Requires Administrator: {ex.Message}"); }
            };
            string fullDesc = requiresAdmin ? $"[Admin Required] {desc}" : desc;
            list.Children.Add(UiFactory.CreateSettingRow(title, fullDesc, cb));
        }

        if (!WindowsNativeService.IsRunningAsAdmin())
        {
            var adminBtn = UiFactory.CreateSecondaryButton("Relaunch as Administrator", "\uE83D", (_, _) => WindowsNativeService.RelaunchAsAdmin());
            adminBtn.Margin = new Thickness(0, 0, 0, 10);
            list.Children.Add(UiFactory.CreateSettingRow("Administrator Privileges", "Some system-wide registry tweaks require elevated admin rights.", adminBtn));
        }

        AddRegistryToggle("Show File Extensions in Explorer", "Reveal .exe, .txt, .jpg extensions.", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0, 1);
        AddRegistryToggle("Show Hidden Files & Folders", "Display hidden system/user files.", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 1, 2);
        AddRegistryToggle("Show Seconds in Taskbar Clock", "Display HH:MM:SS in the system tray clock.", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock", 1, 0);
        AddRegistryToggle("Disable Bing Web Search in Start Menu", "Keep Start Menu searches local & fast.", @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, 0, requiresAdmin: true);
        AddRegistryToggle("Use Dark Mode for Windows Apps", "Switch AppsUseLightTheme.", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0, 1);

        var restartExp = UiFactory.CreateSecondaryButton("Restart Windows Explorer", "\uE72C", (_, _) =>
        {
            foreach (var p in Process.GetProcessesByName("explorer")) try { p.Kill(); } catch { }
            Process.Start("explorer.exe");
            banner.ShowInfo("Restarted Windows Explorer.");
        });
        restartExp.Margin = new Thickness(0, 10, 0, 0);

        var s = new StackPanel();
        s.Children.Add(list);
        s.Children.Add(restartExp);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Hidden Windows Settings & Tweaks", s));
        Content = scroll;
    }
}

// 87. Display Control
public sealed class DisplayControlTool : UserControl
{
    private List<MonitorDisplayInfo> _monitors = new();

    public DisplayControlTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var list = new StackPanel();

        void Load()
        {
            WindowsNativeService.ReleaseMonitors(_monitors);
            list.Children.Clear();
            _monitors = WindowsNativeService.EnumerateMonitors();
            if (_monitors.Count == 0)
            {
                list.Children.Add(UiFactory.CreateLabel("No WMI or DDC/CI controllable monitors detected.", true));
                return;
            }
            foreach (var m in _monitors)
            {
                var st = new StackPanel();
                var (bRow, bSlider, _) = UiFactory.CreateSliderRow("Brightness", m.MinBrightness, m.MaxBrightness, m.Brightness, 1);
                bSlider.ValueChanged += (_, e) => WindowsNativeService.SetMonitorBrightness(m, (uint)e.NewValue);
                st.Children.Add(bRow);
                if (m.SupportsContrast)
                {
                    var (cRow, cSlider, _) = UiFactory.CreateSliderRow("Contrast", m.MinContrast, m.MaxContrast, m.Contrast, 1);
                    cSlider.ValueChanged += (_, e) => WindowsNativeService.SetMonitorContrast(m, (uint)e.NewValue);
                    st.Children.Add(cRow);
                }
                list.Children.Add(UiFactory.CreateCard(m.Name, st));
            }
        }
        Load();

        Unloaded += (_, _) => { WindowsNativeService.ReleaseMonitors(_monitors); _monitors.Clear(); };

        var refBtn = UiFactory.CreateSecondaryButton("Refresh Displays", "\uE72C", (_, _) => Load());
        refBtn.Margin = new Thickness(0, 0, 0, 10);
        root.Children.Add(refBtn);
        root.Children.Add(list);
        Content = scroll;
    }
}

// 88. Mouse Fixes
public sealed class MouseFixesTool : UserControl
{
    public MouseFixesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var (spdRow, spdSlider, _) = UiFactory.CreateSliderRow("Pointer Speed (1–20)", 1, 20, WindowsNativeService.GetMouseSpeed(), 1);
        var (scrRow, scrSlider, _) = UiFactory.CreateSliderRow("Wheel Scroll Lines", 1, 12, WindowsNativeService.GetWheelScrollLines(), 1);
        var (dblRow, dblSlider, _) = UiFactory.CreateSliderRow("Double-Click Speed (ms)", 200, 900, WindowsNativeService.GetMouseDoubleClickMs(), 25);
        var accelCheck = UiFactory.CreateCheckBox("Enable Mouse Acceleration (Enhance Pointer Precision)", WindowsNativeService.GetMouseAccel());
        var swapCheck = UiFactory.CreateCheckBox("Swap Primary Mouse Buttons (Left-Handed)", false);
        var banner = UiFactory.CreateStatusBanner();

        spdSlider.ValueChanged += (_, e) => WindowsNativeService.SetMouseSpeed((uint)e.NewValue);
        scrSlider.ValueChanged += (_, e) => WindowsNativeService.SetWheelScrollLines((uint)e.NewValue);
        dblSlider.ValueChanged += (_, e) => WindowsNativeService.SetMouseDoubleClickMs((uint)e.NewValue);
        accelCheck.Click += (_, _) => WindowsNativeService.SetMouseAccel(accelCheck.IsChecked == true);
        swapCheck.Click += (_, _) => WindowsNativeService.SetSwapMouseButtons(swapCheck.IsChecked == true);

        var hidPanel = new StackPanel();
        var mice = WindowsNativeService.GetHidMice();
        if (mice.Count == 0) hidPanel.Children.Add(UiFactory.CreateLabel("No HID mouse FlipFlopWheel keys found.", true));
        foreach (var mouse in mice)
        {
            var cb = UiFactory.CreateCheckBox($"{mouse.Name} — Reverse / Natural Scroll [Admin Required]", mouse.ReverseScroll);
            cb.Click += (_, _) =>
            {
                int v = cb.IsChecked == true ? 1 : 0;
                string regPath = mouse.RegistryPath.Replace("HKLM\\", "HKLM:\\");
                bool ok = WindowsNativeService.RunElevatedPowerShell($"Set-ItemProperty -Path '{regPath}' -Name 'FlipFlopWheel' -Value {v} -Type DWord");
                banner.ShowInfo(ok ? "Updated FlipFlopWheel (reconnect mouse or reboot to take effect)." : "UAC elevation was cancelled.");
            };
            hidPanel.Children.Add(cb);
        }

        var s = new StackPanel();
        s.Children.Add(spdRow);
        s.Children.Add(scrRow);
        s.Children.Add(dblRow);
        s.Children.Add(accelCheck);
        s.Children.Add(swapCheck);
        root.Children.Add(UiFactory.CreateCard("Pointer & Scroll Settings", s));
        root.Children.Add(UiFactory.CreateCard("Reverse / Natural Mouse Scroll (HID Devices)", hidPanel));
        root.Children.Add(banner);
        Content = scroll;
    }
}
