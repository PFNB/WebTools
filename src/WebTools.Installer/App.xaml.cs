using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace WebTools.Installer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            RunUninstall();
            Shutdown();
            return;
        }

        var win = new MainWindow();
        win.Show();
    }

    private static void RunUninstall()
    {
        var confirm = MessageBox.Show(
            "Uninstall WebTools from your PC?",
            "Uninstall WebTools",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            foreach (var proc in Process.GetProcessesByName("WebTools"))
            {
                try { proc.Kill(); proc.WaitForExit(2000); } catch { }
            }

            string? installDir = null;
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\WebTools"))
            {
                installDir = key?.GetValue("InstallLocation") as string;
            }
            if (string.IsNullOrWhiteSpace(installDir))
                installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "WebTools");

            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "WebTools.lnk");
            string startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "WebTools.lnk");
            try { if (File.Exists(desktopLnk)) File.Delete(desktopLnk); } catch { }
            try { if (File.Exists(startLnk)) File.Delete(startLnk); } catch { }

            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\WebTools", false); } catch { }

            if (Directory.Exists(installDir))
            {
                // Schedule folder cleanup after this process exits (in case running from inside installDir)
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{installDir}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }

            MessageBox.Show("WebTools has been uninstalled.", "Uninstall WebTools", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Uninstall encountered an error: {ex.Message}", "Uninstall WebTools", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
