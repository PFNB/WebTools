using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinToolbox.Theme;

public enum AppThemePreference
{
    System,
    Light,
    Dark
}

public static class ThemeManager
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static bool IsDarkActive { get; private set; }

    public static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var val = key?.GetValue("AppsUseLightTheme");
            if (val is int i) return i == 0;
        }
        catch { }
        return false;
    }

    public static void ApplyTheme(AppThemePreference pref)
    {
        var app = Application.Current;
        if (app == null) return;

        bool dark = pref switch
        {
            AppThemePreference.Dark => true,
            AppThemePreference.Light => false,
            _ => IsSystemDarkMode()
        };
        IsDarkActive = dark;

        try
        {
            app.ThemeMode = pref switch
            {
                AppThemePreference.Dark => ThemeMode.Dark,
                AppThemePreference.Light => ThemeMode.Light,
                _ => ThemeMode.System
            };
        }
        catch { }

        var targetUri = new Uri(dark
            ? "pack://application:,,,/WebTools;component/Theme/DarkTheme.xaml"
            : "pack://application:,,,/WebTools;component/Theme/LightTheme.xaml",
            UriKind.Absolute);

        var dicts = app.Resources.MergedDictionaries;
        for (int i = dicts.Count - 1; i >= 0; i--)
        {
            var src = dicts[i].Source?.ToString() ?? "";
            if (src.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                src.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase))
            {
                dicts.RemoveAt(i);
            }
        }
        dicts.Insert(0, new ResourceDictionary { Source = targetUri });

        ApplySystemAccent(app, dark);

        foreach (Window win in app.Windows)
        {
            ApplyWindowTitleBar(win, dark);
        }
    }

    private static void ApplySystemAccent(Application app, bool dark)
    {
        try
        {
            Color accent = SystemParameters.WindowGlassColor;
            if (accent.A == 0 || (accent.R == 0 && accent.G == 0 && accent.B == 0))
            {
                accent = dark ? Color.FromRgb(0x60, 0xCD, 0xFF) : Color.FromRgb(0x00, 0x67, 0xC0);
            }
            else if (dark)
            {
                // Lighten dark accent colors slightly for dark-mode contrast
                double lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
                if (lum < 0.45)
                {
                    accent = Color.FromRgb(
                        (byte)Math.Min(255, accent.R + 70),
                        (byte)Math.Min(255, accent.G + 70),
                        (byte)Math.Min(255, accent.B + 70));
                }
            }

            var hover = Color.FromRgb(
                (byte)Math.Min(255, accent.R + (dark ? 20 : -15)),
                (byte)Math.Min(255, accent.G + (dark ? 20 : -15)),
                (byte)Math.Min(255, accent.B + (dark ? 20 : -15)));

            double finalLum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
            var textColor = finalLum > 0.58 ? Colors.Black : Colors.White;

            app.Resources["AppAccentBrush"] = new SolidColorBrush(accent);
            app.Resources["AppAccentHoverBrush"] = new SolidColorBrush(hover);
            app.Resources["AppAccentTextBrush"] = new SolidColorBrush(textColor);
        }
        catch { }
    }

    public static void ApplyWindowTitleBar(Window window, bool? forceDark = null)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int dark = (forceDark ?? IsDarkActive) ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            }
        }
        catch { }
    }
}
