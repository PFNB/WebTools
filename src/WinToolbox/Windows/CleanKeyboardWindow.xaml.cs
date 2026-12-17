using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace WinToolbox.Windows;

public partial class CleanKeyboardWindow : Window
{
    private const int WH_KEYBOARD_LL = 13;
    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private IntPtr _hookId = IntPtr.Zero;
    private readonly LowLevelKeyboardProc _proc;
    private readonly DispatcherTimer _holdTimer;
    private DateTime _holdStart;
    private bool _holding;

    public CleanKeyboardWindow()
    {
        InitializeComponent();

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        _proc = HookCallback;
        _holdTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _holdTimer.Tick += (_, _) =>
        {
            if (!_holding) return;
            double pct = (DateTime.UtcNow - _holdStart).TotalMilliseconds / 2000.0 * 100.0;
            HoldProgress.Value = Math.Min(100, pct);
            if (pct >= 100)
            {
                _holding = false;
                _holdTimer.Stop();
                Close();
            }
        };

        UnlockBtn.MouseLeftButtonDown += (_, _) =>
        {
            _holding = true;
            _holdStart = DateTime.UtcNow;
            UnlockBtn.CaptureMouse();
            _holdTimer.Start();
        };

        UnlockBtn.MouseLeftButtonUp += (_, _) => CancelHold();
        UnlockBtn.MouseLeave += (_, _) => { if (!_holding) CancelHold(); };

        Loaded += (_, _) => InstallHook();
        Closed += (_, _) => UninstallHook();
    }

    private void CancelHold()
    {
        _holding = false;
        _holdTimer.Stop();
        HoldProgress.Value = 0;
        if (UnlockBtn.IsMouseCaptured) UnlockBtn.ReleaseMouseCapture();
    }

    private void InstallHook()
    {
        try
        {
            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc,
                GetModuleHandle(curModule?.ModuleName), 0);
        }
        catch { }
    }

    private void UninstallHook()
    {
        try
        {
            _holdTimer.Stop();
            if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }
        catch { }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0) return (IntPtr)1; // Swallow all keyboard input while cleaning
        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }
}
