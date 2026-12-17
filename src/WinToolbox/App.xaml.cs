using System.Windows;
using WinToolbox.Core;
using WinToolbox.Theme;

namespace WinToolbox;

public partial class App : Application
{
    public static event Action? AppExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WinToolbox.Services.WindowsFontResolver.EnsureRegistered();
        ThemeManager.ApplyTheme(AppSettings.Current.Theme);
        WinToolbox.MainWindow.MainWindowHandleReady += hwnd =>
            WinToolbox.Services.WindowsNativeService.ClipboardHistory.Attach(hwnd);
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "Windows Toolbox", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { WinToolbox.Services.WindowsNativeService.ClipboardHistory.Detach(); } catch { }
        try { WinToolbox.Services.WindowsNativeService.SetKeepAwake(false, false); } catch { }
        try { AppExiting?.Invoke(); } catch { }
        base.OnExit(e);
    }
}
