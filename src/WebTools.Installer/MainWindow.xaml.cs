using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;

namespace WebTools.Installer;

public partial class MainWindow : Window
{
    private bool _installing;

    public MainWindow()
    {
        InitializeComponent();
        PathBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "WebTools");
    }

    private void BrowseBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Choose WebTools Install Folder",
            InitialDirectory = Directory.Exists(PathBox.Text) ? PathBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };
        if (dlg.ShowDialog() == true)
            PathBox.Text = Path.Combine(dlg.FolderName, "WebTools");
    }

    private void CancelBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_installing) Close();
    }

    private async void InstallBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_installing) return;
        string targetDir = PathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(targetDir)) return;

        bool createDesktop = DesktopCheck.IsChecked == true;
        bool createStart = StartMenuCheck.IsChecked == true;
        bool launchAfter = LaunchCheck.IsChecked == true;

        _installing = true;
        InstallBtn.IsEnabled = false;
        CancelBtn.IsEnabled = false;
        BrowseBtn.IsEnabled = false;
        PathBox.IsEnabled = false;

        try
        {
            StatusText.Text = "Preparing installation...";
            await Task.Run(() =>
            {
                foreach (var proc in Process.GetProcessesByName("WebTools"))
                {
                    try { proc.Kill(); proc.WaitForExit(2000); } catch { }
                }

                Directory.CreateDirectory(targetDir);

                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")
                    ?? throw new InvalidOperationException("Installer payload is missing.");
                using var zip = new ZipArchive(stream, ZipArchiveMode.Read);

                int total = Math.Max(1, zip.Entries.Count);
                int done = 0;
                foreach (var entry in zip.Entries)
                {
                    string destPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                    if (!destPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(destPath);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                        entry.ExtractToFile(destPath, overwrite: true);
                    }

                    done++;
                    double pct = done * 92.0 / total;
                    if (done % 3 == 0 || done == total)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            InstallProgress.Value = pct;
                            StatusText.Text = $"Extracting files ({done}/{total})...";
                        });
                    }
                }

                // Copy self as uninstaller & register in Windows Apps & Features
                string exePath = Path.Combine(targetDir, "WebTools.exe");
                string uninstPath = Path.Combine(targetDir, "Uninstall-WebTools.exe");
                string? selfExe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(selfExe) && File.Exists(selfExe) &&
                    !Path.GetFullPath(selfExe).Equals(Path.GetFullPath(uninstPath), StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(selfExe, uninstPath, true);
                }

                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\WebTools"))
                {
                    key.SetValue("DisplayName", "WebTools");
                    key.SetValue("DisplayVersion", "2.2.1");
                    key.SetValue("Publisher", "WebTools");
                    key.SetValue("InstallLocation", targetDir);
                    key.SetValue("DisplayIcon", exePath);
                    key.SetValue("UninstallString", $"\"{uninstPath}\" --uninstall");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }

                if (createStart)
                {
                    string startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "WebTools.lnk");
                    CreateShortcut(startLnk, exePath, targetDir);
                }

                if (createDesktop)
                {
                    string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "WebTools.lnk");
                    CreateShortcut(desktopLnk, exePath, targetDir);
                }
            });

            InstallProgress.Value = 100;
            StatusText.Text = "WebTools installed successfully!";

            if (launchAfter)
            {
                string exePath = Path.Combine(targetDir, "WebTools.exe");
                if (File.Exists(exePath))
                    Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, WorkingDirectory = targetDir });
            }

            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Installation failed: {ex.Message}", "Install WebTools", MessageBoxButton.OK, MessageBoxImage.Error);
            _installing = false;
            InstallBtn.IsEnabled = true;
            CancelBtn.IsEnabled = true;
            BrowseBtn.IsEnabled = true;
            PathBox.IsEnabled = true;
            StatusText.Text = "Installation failed.";
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetExe, string workingDir)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = targetExe;
        shortcut.WorkingDirectory = workingDir;
        shortcut.IconLocation = targetExe + ",0";
        shortcut.Description = "WebTools — 102 Free Native Windows Utilities";
        shortcut.Save();
    }
}
