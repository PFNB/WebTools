using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace WinToolbox.Services;

public sealed record InstalledAppInfo(
    string DisplayName, string Publisher, string Version, string SizeText, string InstallDate,
    string InstallLocation, string UninstallString, string RegistryKeyPath, bool IsUser);

public sealed record StartupItemInfo(
    string Name, string Command, string Location, bool IsEnabled, string BackingKeyOrPath);

public sealed record RemovableDriveInfo(
    string DriveLetter, string VolumeLabel, string FileSystem, long TotalBytes, long FreeBytes);

public sealed record WifiProfileInfo(string Ssid, string Security, string Password);

public sealed record MonitorDisplayInfo(
    string Id, string Name, bool IsInternalWmi, IntPtr PhysicalHandle, uint Brightness, uint MinBrightness, uint MaxBrightness,
    uint Contrast, uint MinContrast, uint MaxContrast, bool SupportsContrast);

public sealed record MonitorRectInfo(int Index, string Label, int X, int Y, int Width, int Height, bool IsPrimary);

public sealed record HidMouseDevice(string Name, string RegistryPath, bool ReverseScroll);

public sealed record ClipboardEntry(
    Guid Id, string Kind, string Preview, string? TextContent, string[]? Files, DateTime Timestamp, bool Pinned);

public sealed record StorageNode(string Name, string FullPath, long SizeBytes, int FileCount, List<StorageNode> Children);

public static class WindowsNativeService
{
    #region Win32 P/Invoke
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint esFlags);
    private const uint ES_CONTINUOUS = 0x80000000;
    private const uint ES_SYSTEM_REQUIRED = 0x00000001;
    private const uint ES_DISPLAY_REQUIRED = 0x00000002;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string? lclassName, string? windowTitle);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT FileOp);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll")]
    private static extern uint SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool DeleteFileW(string lpFileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize,
        IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref uint pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, int[] pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    private static extern bool SwapMouseButton(bool fSwap);

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    [DllImport("user32.dll")]
    private static extern bool SetDoubleClickTime(uint uInterval);

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public MOUSEINPUT mi; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    // Monitor DDC/CI
    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);
    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitor(IntPtr hMonitor);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte bVCPCode, IntPtr pvct, out uint pdwCurrentValue, out uint pdwMaximumValue);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetVCPFeature(IntPtr hMonitor, byte bVCPCode, uint dwNewValue);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }
    #endregion

    // --- Shell Helpers ---
    public static bool SendToRecycleBin(string path)
    {
        var op = new SHFILEOPSTRUCT
        {
            wFunc = 0x0003, // FO_DELETE
            pFrom = path + '\0' + '\0',
            fFlags = 0x0040 | 0x0010 | 0x0004 // FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT
        };
        return SHFileOperation(ref op) == 0;
    }

    public static void SendMouseWheel(int clicks)
    {
        var input = new INPUT
        {
            type = 0, // INPUT_MOUSE
            mi = new MOUSEINPUT { dwFlags = 0x0800 /* MOUSEEVENTF_WHEEL */, mouseData = unchecked((uint)(clicks * 120)) }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    public static bool IsRunningAsAdmin()
    {
        try
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            var p = new System.Security.Principal.WindowsPrincipal(id);
            return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public static void RelaunchAsAdmin()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            Process.Start(new ProcessStartInfo(exe) { Verb = "runas", UseShellExecute = true });
            Application.Current?.Shutdown();
        }
        catch { }
    }

    public static List<MonitorRectInfo> GetMonitors()
    {
        var list = new List<MonitorRectInfo>();
        int idx = 1;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref RECT _, IntPtr _) =>
        {
            var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(hMon, ref mi))
            {
                int w = mi.rcMonitor.right - mi.rcMonitor.left;
                int h = mi.rcMonitor.bottom - mi.rcMonitor.top;
                bool prim = (mi.dwFlags & 1) != 0;
                list.Add(new MonitorRectInfo(idx, $"Display {idx}{(prim ? " (Primary)" : "")} — {w}×{h}",
                    mi.rcMonitor.left, mi.rcMonitor.top, w, h, prim));
                idx++;
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static bool RunElevatedPowerShell(string script)
    {
        try
        {
            var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {encoded}",
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            proc?.WaitForExit(15000);
            return proc?.ExitCode == 0;
        }
        catch { return false; }
    }

    // --- Keep Awake ---
    public static void SetKeepAwake(bool enable, bool keepDisplay)
    {
        if (!enable)
        {
            SetThreadExecutionState(ES_CONTINUOUS);
            return;
        }
        uint flags = ES_CONTINUOUS | ES_SYSTEM_REQUIRED | (keepDisplay ? ES_DISPLAY_REQUIRED : 0);
        SetThreadExecutionState(flags);
    }

    // --- Presentation Mode ---
    public static IntPtr GetDesktopListViewHandle()
    {
        IntPtr progman = FindWindow("Progman", null);
        IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            // Check WorkerW windows
            IntPtr worker = IntPtr.Zero;
            while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
            {
                defView = FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView != IntPtr.Zero) break;
            }
        }
        return defView != IntPtr.Zero ? FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView") : IntPtr.Zero;
    }

    public static bool AreDesktopIconsVisible()
    {
        var h = GetDesktopListViewHandle();
        return h != IntPtr.Zero && IsWindowVisible(h);
    }

    public static void SetDesktopIconsVisible(bool visible)
    {
        var h = GetDesktopListViewHandle();
        if (h != IntPtr.Zero) ShowWindow(h, visible ? 5 /* SW_SHOW */ : 0 /* SW_HIDE */);
    }

    public static bool IsTaskbarAutoHide()
    {
        var abd = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };
        uint state = SHAppBarMessage(4 /* ABM_GETSTATE */, ref abd);
        return (state & 1) != 0;
    }

    public static void SetTaskbarAutoHide(bool autoHide)
    {
        var abd = new APPBARDATA
        {
            cbSize = (uint)Marshal.SizeOf<APPBARDATA>(),
            hWnd = FindWindow("Shell_TrayWnd", null),
            lParam = (IntPtr)(autoHide ? 1 : 0)
        };
        SHAppBarMessage(10 /* ABM_SETSTATE */, ref abd);
    }

    // --- Wi-Fi ---
    public static List<WifiProfileInfo> GetWifiProfiles()
    {
        var list = new List<WifiProfileInfo>();
        string output = RunProcessOutput("netsh", "wlan show profiles");
        foreach (var line in output.Split('\n'))
        {
            var m = Regex.Match(line, @"All User Profile\s*:\s*(.+)$", RegexOptions.IgnoreCase);
            if (!m.Success) continue;
            string ssid = m.Groups[1].Value.Trim();
            string detail = RunProcessOutput("netsh", $"wlan show profile name=\"{ssid}\" key=clear");
            string sec = "WPA";
            string pwd = "";
            foreach (var dl in detail.Split('\n'))
            {
                var sm = Regex.Match(dl, @"Authentication\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                if (sm.Success) sec = sm.Groups[1].Value.Trim();
                var km = Regex.Match(dl, @"Key Content\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                if (km.Success) pwd = km.Groups[1].Value.Trim();
            }
            list.Add(new WifiProfileInfo(ssid, sec, pwd));
        }
        return list;
    }

    public static string RunProcessOutput(string fileName, string args)
    {
        try
        {
            using var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            p.Start();
            string s = p.StandardOutput.ReadToEnd();
            p.WaitForExit(8000);
            return s;
        }
        catch { return ""; }
    }

    // --- Network Speed Test ---
    public static async Task<(double PingMs, double JitterMs)> MeasurePingAsync(string host = "1.1.1.1")
    {
        using var ping = new Ping();
        var times = new List<long>();
        for (int i = 0; i < 6; i++)
        {
            try
            {
                var reply = await ping.SendPingAsync(host, 2000);
                if (reply.Status == IPStatus.Success) times.Add(reply.RoundtripTime);
            }
            catch { }
        }
        if (times.Count == 0) return (0, 0);
        double avg = times.Average();
        double jitter = times.Count > 1 ? times.Zip(times.Skip(1), (a, b) => Math.Abs(a - b)).Average() : 0;
        return (avg, jitter);
    }

    public static async Task<double> MeasureDownloadMbpsAsync(IProgress<double>? progress, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        long totalBytes = 0;
        var sw = Stopwatch.StartNew();
        const double warmupSec = 0.5;
        const double measureSec = 5.0;
        long measuredBytes = 0;

        async Task Worker()
        {
            var buf = new byte[65536];
            while (sw.Elapsed.TotalSeconds < warmupSec + measureSec && !ct.IsCancellationRequested)
            {
                try
                {
                    using var stream = await http.GetStreamAsync("https://speed.cloudflare.com/__down?bytes=25000000", ct);
                    int read;
                    while ((read = await stream.ReadAsync(buf, ct)) > 0)
                    {
                        Interlocked.Add(ref totalBytes, read);
                        if (sw.Elapsed.TotalSeconds >= warmupSec)
                            Interlocked.Add(ref measuredBytes, read);
                        if (sw.Elapsed.TotalSeconds >= warmupSec + measureSec) break;
                    }
                }
                catch { break; }
            }
        }

        var workers = Enumerable.Range(0, 4).Select(_ => Worker()).ToArray();
        while (!workers.All(t => t.IsCompleted))
        {
            double elapsed = sw.Elapsed.TotalSeconds - warmupSec;
            if (elapsed > 0.1)
            {
                double mbps = (Interlocked.Read(ref measuredBytes) * 8.0) / elapsed / 1_000_000.0;
                progress?.Report(mbps);
            }
            await Task.Delay(120, ct);
        }
        await Task.WhenAll(workers);

        double finalElapsed = Math.Max(0.2, sw.Elapsed.TotalSeconds - warmupSec);
        return (Interlocked.Read(ref measuredBytes) * 8.0) / finalElapsed / 1_000_000.0;
    }

    public static async Task<double> MeasureUploadMbpsAsync(IProgress<double>? progress, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var payload = new byte[2_000_000];
        Random.Shared.NextBytes(payload);
        long measuredBytes = 0;
        var sw = Stopwatch.StartNew();
        const double measureSec = 4.5;

        async Task Worker()
        {
            while (sw.Elapsed.TotalSeconds < measureSec && !ct.IsCancellationRequested)
            {
                try
                {
                    using var content = new ByteArrayContent(payload);
                    var resp = await http.PostAsync("https://speed.cloudflare.com/__up", content, ct);
                    if (resp.IsSuccessStatusCode)
                        Interlocked.Add(ref measuredBytes, payload.Length);
                }
                catch { break; }
            }
        }

        var workers = Enumerable.Range(0, 4).Select(_ => Worker()).ToArray();
        while (!workers.All(t => t.IsCompleted))
        {
            double elapsed = Math.Max(0.2, sw.Elapsed.TotalSeconds);
            progress?.Report((Interlocked.Read(ref measuredBytes) * 8.0) / elapsed / 1_000_000.0);
            await Task.Delay(120, ct);
        }
        await Task.WhenAll(workers);
        return (Interlocked.Read(ref measuredBytes) * 8.0) / Math.Max(0.2, sw.Elapsed.TotalSeconds) / 1_000_000.0;
    }

    // --- Disk Speed Test ---
    public static async Task<(double SeqWriteMBs, double SeqReadMBs, double Rnd4kWriteMBs, double Rnd4kReadMBs)> RunDiskSpeedTestAsync(
        string driveRoot, int sizeMb, IProgress<string>? status, CancellationToken ct)
    {
        return await Task.Run(() =>
        {
            string testFile = Path.Combine(driveRoot, $".wtb_bench_{Guid.NewGuid():N}.tmp");
            long totalBytes = (long)sizeMb * 1024 * 1024;
            var buf1M = new byte[1024 * 1024];
            Random.Shared.NextBytes(buf1M);

            try
            {
                // Sequential Write
                status?.Report("Sequential Write...");
                var sw = Stopwatch.StartNew();
                using (var fs = new FileStream(testFile, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 1024, FileOptions.WriteThrough))
                {
                    for (int i = 0; i < sizeMb; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        fs.Write(buf1M, 0, buf1M.Length);
                    }
                    fs.Flush(true);
                }
                sw.Stop();
                double seqW = sizeMb / Math.Max(0.01, sw.Elapsed.TotalSeconds);

                // Sequential Read
                status?.Report("Sequential Read...");
                sw.Restart();
                using (var fs = new FileStream(testFile, FileMode.Open, FileAccess.Read, FileShare.None, 1024 * 1024, FileOptions.SequentialScan))
                {
                    while (fs.Read(buf1M, 0, buf1M.Length) > 0) ct.ThrowIfCancellationRequested();
                }
                sw.Stop();
                double seqR = sizeMb / Math.Max(0.01, sw.Elapsed.TotalSeconds);

                // Random 4K Write (512 ops = 2 MB)
                status?.Report("Random 4K Write...");
                var buf4k = new byte[4096];
                Random.Shared.NextBytes(buf4k);
                int ops = 512;
                long maxBlocks = Math.Max(1, totalBytes / 4096 - 1);
                sw.Restart();
                using (var fs = new FileStream(testFile, FileMode.Open, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough | FileOptions.RandomAccess))
                {
                    for (int i = 0; i < ops; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        fs.Seek(Random.Shared.NextInt64(maxBlocks) * 4096, SeekOrigin.Begin);
                        fs.Write(buf4k, 0, 4096);
                    }
                }
                sw.Stop();
                double rndW = (ops * 4096.0 / (1024 * 1024)) / Math.Max(0.005, sw.Elapsed.TotalSeconds);

                // Random 4K Read (1024 ops)
                status?.Report("Random 4K Read...");
                ops = 1024;
                sw.Restart();
                using (var fs = new FileStream(testFile, FileMode.Open, FileAccess.Read, FileShare.None, 4096, FileOptions.RandomAccess))
                {
                    for (int i = 0; i < ops; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        fs.Seek(Random.Shared.NextInt64(maxBlocks) * 4096, SeekOrigin.Begin);
                        _ = fs.Read(buf4k, 0, 4096);
                    }
                }
                sw.Stop();
                double rndR = (ops * 4096.0 / (1024 * 1024)) / Math.Max(0.005, sw.Elapsed.TotalSeconds);

                return (seqW, seqR, rndW, rndR);
            }
            finally
            {
                try { if (File.Exists(testFile)) File.Delete(testFile); } catch { }
            }
        }, ct);
    }

    // --- Battery Health ---
    public static (bool HasBattery, int ChargePct, bool IsCharging, uint DesignMwh, uint FullChargeMwh, uint CycleCount, double HealthPct, uint VoltageMv) GetBatteryHealth()
    {
        try
        {
            using var s = new ManagementObjectSearcher("SELECT * FROM Win32_Battery");
            var bat = s.Get().Cast<ManagementObject>().FirstOrDefault();
            if (bat == null) return (false, 0, false, 0, 0, 0, 0, 0);

            int pct = Convert.ToInt32(bat["EstimatedChargeRemaining"] ?? 0);
            ushort status = Convert.ToUInt16(bat["BatteryStatus"] ?? 0);
            bool charging = status is 2 or 6 or 7 or 8 or 9;
            uint volt = Convert.ToUInt32(bat["DesignVoltage"] ?? 0);

            uint design = 0, full = 0, cycles = 0;
            try
            {
                using var sd = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM BatteryStaticData");
                var m = sd.Get().Cast<ManagementObject>().FirstOrDefault();
                if (m != null) design = Convert.ToUInt32(m["DesignedCapacity"] ?? 0);
            }
            catch { }
            try
            {
                using var fc = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM BatteryFullChargedCapacity");
                var m = fc.Get().Cast<ManagementObject>().FirstOrDefault();
                if (m != null) full = Convert.ToUInt32(m["FullChargedCapacity"] ?? 0);
            }
            catch { }
            try
            {
                using var cc = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM BatteryCycleCount");
                var m = cc.Get().Cast<ManagementObject>().FirstOrDefault();
                if (m != null) cycles = Convert.ToUInt32(m["CycleCount"] ?? 0);
            }
            catch { }

            double health = design > 0 && full > 0 ? Math.Min(100, full * 100.0 / design) : 0;
            return (true, pct, charging, design, full, cycles, health, volt);
        }
        catch { return (false, 0, false, 0, 0, 0, 0, 0); }
    }

    // --- Removable Disks & Eject ---
    public static List<RemovableDriveInfo> GetRemovableDrives()
    {
        return DriveInfo.GetDrives()
            .Where(d => d.DriveType == DriveType.Removable && d.IsReady)
            .Select(d => new RemovableDriveInfo(d.Name.TrimEnd('\\'), d.VolumeLabel, d.DriveFormat, d.TotalSize, d.TotalFreeSpace))
            .ToList();
    }

    public static bool EjectDrive(string driveLetter)
    {
        string letter = driveLetter.TrimEnd('\\', ':');
        IntPtr h = CreateFileW($@"\\.\{letter}:", 0x80000000 | 0x40000000, 1 | 2, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (h == new IntPtr(-1)) return false;
        try
        {
            DeviceIoControl(h, 0x00090018 /* FSCTL_LOCK_VOLUME */, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
            DeviceIoControl(h, 0x00090020 /* FSCTL_DISMOUNT_VOLUME */, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
            return DeviceIoControl(h, 0x002D4808 /* IOCTL_STORAGE_EJECT_MEDIA */, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
        }
        finally
        {
            CloseHandle(h);
        }
    }

    // --- Installed Apps ---
    public static List<InstalledAppInfo> GetInstalledApps()
    {
        var list = new List<InstalledAppInfo>();
        void ScanHive(RegistryHive hive, RegistryView view, bool isUser)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                if (key == null) return;
                foreach (var sub in key.GetSubKeyNames())
                {
                    using var appKey = key.OpenSubKey(sub);
                    if (appKey == null) continue;
                    string? name = appKey.GetValue("DisplayName")?.ToString();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (appKey.GetValue("SystemComponent") is int sc && sc == 1) continue;
                    string uninst = appKey.GetValue("UninstallString")?.ToString() ?? "";
                    if (string.IsNullOrWhiteSpace(uninst)) continue;

                    long kb = 0;
                    if (appKey.GetValue("EstimatedSize") is int sz) kb = sz;
                    string sizeText = kb > 0 ? (kb >= 1024 ? $"{kb / 1024.0:0.0} MB" : $"{kb} KB") : "";
                    list.Add(new InstalledAppInfo(
                        name.Trim(),
                        appKey.GetValue("Publisher")?.ToString() ?? "",
                        appKey.GetValue("DisplayVersion")?.ToString() ?? "",
                        sizeText,
                        appKey.GetValue("InstallDate")?.ToString() ?? "",
                        appKey.GetValue("InstallLocation")?.ToString() ?? "",
                        uninst,
                        appKey.Name,
                        isUser));
                }
            }
            catch { }
        }

        ScanHive(RegistryHive.LocalMachine, RegistryView.Registry64, false);
        ScanHive(RegistryHive.LocalMachine, RegistryView.Registry32, false);
        ScanHive(RegistryHive.CurrentUser, RegistryView.Default, true);

        return list.GroupBy(a => a.DisplayName + "|" + a.Version).Select(g => g.First())
            .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // --- Startup Items ---
    public static List<StartupItemInfo> GetStartupItems()
    {
        var items = new List<StartupItemInfo>();
        void ReadRunKey(RegistryHive hive, string subPath, string locLabel)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var run = baseKey.OpenSubKey(subPath);
                if (run == null) return;
                using var approved = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
                foreach (var name in run.GetValueNames())
                {
                    bool enabled = true;
                    if (approved?.GetValue(name) is byte[] bytes && bytes.Length > 0)
                        enabled = bytes[0] == 2;
                    items.Add(new StartupItemInfo(name, run.GetValue(name)?.ToString() ?? "", locLabel, enabled, $"{hive}\\{subPath}"));
                }
            }
            catch { }
        }

        ReadRunKey(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKCU Run");
        ReadRunKey(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM Run");

        string startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if (Directory.Exists(startupDir))
        {
            foreach (var f in Directory.GetFiles(startupDir))
            {
                if (Path.GetFileName(f).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                items.Add(new StartupItemInfo(Path.GetFileName(f), f, "Startup Folder", true, f));
            }
        }
        return items;
    }

    public static void SetRegistryStartupEnabled(StartupItemInfo item, bool enable)
    {
        var hive = item.Location.StartsWith("HKCU") ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var approved = baseKey.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true);
        byte[] data = new byte[12];
        data[0] = (byte)(enable ? 2 : 3);
        approved.SetValue(item.Name, data, RegistryValueKind.Binary);
    }

    public static void DeleteStartupItem(StartupItemInfo item)
    {
        if (item.Location == "Startup Folder")
        {
            SendToRecycleBin(item.BackingKeyOrPath);
            return;
        }
        var hive = item.Location.StartsWith("HKCU") ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var run = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
        run?.DeleteValue(item.Name, false);
    }

    // --- Unblock Files (Mark-of-the-Web) ---
    public static (bool IsBlocked, string ZoneInfo, string SignatureStatus) InspectFileSecurity(string path)
    {
        string ads = path + ":Zone.Identifier";
        bool blocked = File.Exists(ads);
        string zoneInfo = blocked ? File.ReadAllText(ads).Trim() : "Not blocked (no Zone.Identifier ADS)";
        string sig = "Unsigned";
        try
        {
#pragma warning disable SYSLIB0057
            var cert = X509Certificate.CreateFromSignedFile(path);
            sig = $"Signed: {cert.Subject}";
#pragma warning restore SYSLIB0057
        }
        catch { }
        return (blocked, zoneInfo, sig);
    }

    public static bool UnblockFile(string path) => DeleteFileW(path + ":Zone.Identifier");

    // --- Display Control (WMI + DDC/CI) ---
    public static List<MonitorDisplayInfo> EnumerateMonitors()
    {
        var list = new List<MonitorDisplayInfo>();
        // 1. WMI built-in laptop panel
        try
        {
            using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightness");
            foreach (ManagementObject m in s.Get())
            {
                string id = m["InstanceName"]?.ToString() ?? "Internal";
                uint cur = Convert.ToUInt32(m["CurrentBrightness"] ?? 50);
                list.Add(new MonitorDisplayInfo(id, "Built-in Display (WMI)", true, IntPtr.Zero, cur, 0, 100, 50, 0, 100, false));
            }
        }
        catch { }

        // 2. External DDC/CI monitors
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref RECT _, IntPtr _) =>
        {
            if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out uint count) && count > 0)
            {
                var arr = new PHYSICAL_MONITOR[count];
                if (GetPhysicalMonitorsFromHMONITOR(hMon, count, arr))
                {
                    foreach (var pm in arr)
                    {
                        bool hasBright = GetVCPFeatureAndVCPFeatureReply(pm.hPhysicalMonitor, 0x10, IntPtr.Zero, out uint bCur, out uint bMax);
                        bool hasCont = GetVCPFeatureAndVCPFeatureReply(pm.hPhysicalMonitor, 0x12, IntPtr.Zero, out uint cCur, out uint cMax);
                        if (hasBright)
                        {
                            list.Add(new MonitorDisplayInfo(
                                pm.hPhysicalMonitor.ToString(),
                                string.IsNullOrWhiteSpace(pm.szPhysicalMonitorDescription) ? "External Monitor (DDC/CI)" : pm.szPhysicalMonitorDescription,
                                false, pm.hPhysicalMonitor, bCur, 0, Math.Max(1, bMax), cCur, 0, Math.Max(1, cMax), hasCont));
                        }
                        else
                        {
                            DestroyPhysicalMonitor(pm.hPhysicalMonitor);
                        }
                    }
                }
            }
            return true;
        }, IntPtr.Zero);

        return list;
    }

    public static void SetMonitorBrightness(MonitorDisplayInfo mon, uint value)
    {
        if (mon.IsInternalWmi)
        {
            using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
            foreach (ManagementObject m in s.Get())
                m.InvokeMethod("WmiSetBrightness", new object[] { 1, value });
        }
        else if (mon.PhysicalHandle != IntPtr.Zero)
        {
            SetVCPFeature(mon.PhysicalHandle, 0x10, value);
        }
    }

    public static void SetMonitorContrast(MonitorDisplayInfo mon, uint value)
    {
        if (!mon.IsInternalWmi && mon.PhysicalHandle != IntPtr.Zero)
            SetVCPFeature(mon.PhysicalHandle, 0x12, value);
    }

    public static void ReleaseMonitors(IEnumerable<MonitorDisplayInfo> monitors)
    {
        foreach (var m in monitors)
        {
            if (!m.IsInternalWmi && m.PhysicalHandle != IntPtr.Zero)
            {
                try { DestroyPhysicalMonitor(m.PhysicalHandle); } catch { }
            }
        }
    }

    // --- Mouse Fixes ---
    public static uint GetMouseSpeed() { uint v = 10; SystemParametersInfo(0x0070 /* SPI_GETMOUSESPEED */, 0, ref v, 0); return v; }
    public static void SetMouseSpeed(uint v) => SystemParametersInfo(0x0071 /* SPI_SETMOUSESPEED */, 0, (IntPtr)Math.Clamp(v, 1u, 20u), 1 | 2);

    public static uint GetWheelScrollLines() { uint v = 3; SystemParametersInfo(0x0068, 0, ref v, 0); return v; }
    public static void SetWheelScrollLines(uint v) => SystemParametersInfo(0x0069, Math.Clamp(v, 1u, 100u), IntPtr.Zero, 1 | 2);

    public static bool GetMouseAccel() { var p = new int[3]; SystemParametersInfo(0x0003, 0, p, 0); return p[2] != 0; }
    public static void SetMouseAccel(bool enabled)
    {
        var p = enabled ? new[] { 6, 10, 1 } : new[] { 0, 0, 0 };
        SystemParametersInfo(0x0004, 0, p, 1 | 2);
    }

    public static uint GetMouseDoubleClickMs() => GetDoubleClickTime();
    public static void SetMouseDoubleClickMs(uint ms) => SetDoubleClickTime(Math.Clamp(ms, 200u, 900u));
    public static void SetSwapMouseButtons(bool swap) => SwapMouseButton(swap);

    public static List<HidMouseDevice> GetHidMice()
    {
        var list = new List<HidMouseDevice>();
        try
        {
            using var hid = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\HID");
            if (hid == null) return list;
            foreach (var devId in hid.GetSubKeyNames())
            {
                using var devKey = hid.OpenSubKey(devId);
                if (devKey == null) continue;
                foreach (var inst in devKey.GetSubKeyNames())
                {
                    using var instKey = devKey.OpenSubKey(inst);
                    using var parms = instKey?.OpenSubKey("Device Parameters");
                    if (parms == null) continue;
                    var ff = parms.GetValue("FlipFlopWheel");
                    string desc = instKey?.GetValue("DeviceDesc")?.ToString()?.Split(';').LastOrDefault() ?? devId;
                    if (ff != null || desc.Contains("Mouse", StringComparison.OrdinalIgnoreCase))
                    {
                        bool rev = ff is int i && i == 1;
                        list.Add(new HidMouseDevice(desc, $@"HKLM\SYSTEM\CurrentControlSet\Enum\HID\{devId}\{inst}\Device Parameters", rev));
                    }
                }
            }
        }
        catch { }
        return list;
    }

    // --- Storage Explorer ---
    public static async Task<StorageNode> ScanStorageAsync(string rootPath, List<(string Path, long Size)> topFiles, IProgress<string>? status, CancellationToken ct)
    {
        return await Task.Run(() =>
        {
            var allFiles = new System.Collections.Concurrent.ConcurrentBag<(string Path, long Size)>();
            StorageNode ScanDir(string dir, int depth)
            {
                ct.ThrowIfCancellationRequested();
                long ownBytes = 0;
                int count = 0;
                var children = new List<StorageNode>();
                try
                {
                    foreach (var f in Directory.EnumerateFiles(dir))
                    {
                        try
                        {
                            long len = new FileInfo(f).Length;
                            ownBytes += len;
                            count++;
                            allFiles.Add((f, len));
                        }
                        catch { }
                    }

                    foreach (var sub in Directory.EnumerateDirectories(dir))
                    {
                        var attrs = File.GetAttributes(sub);
                        if (attrs.HasFlag(FileAttributes.ReparsePoint)) continue;
                        if (depth <= 2) status?.Report($"Scanning {sub}...");
                        var child = ScanDir(sub, depth + 1);
                        ownBytes += child.SizeBytes;
                        count += child.FileCount;
                        if (depth < 3) children.Add(child);
                    }
                }
                catch { }
                return new StorageNode(Path.GetFileName(dir.TrimEnd('\\')) is { Length: > 0 } n ? n : dir, dir, ownBytes, count,
                    children.OrderByDescending(c => c.SizeBytes).ToList());
            }

            var root = ScanDir(rootPath, 0);
            topFiles.AddRange(allFiles.OrderByDescending(f => f.Size).Take(100));
            return root;
        }, ct);
    }

    // --- Clipboard History ---
    public static class ClipboardHistory
    {
        private static readonly string StorePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinToolbox", "clipboard.json");
        private static HwndSource? _hwndSource;
        private static IntPtr _hwnd;
        private static bool _ignoreNext;
        public static bool IsPaused { get; set; }
        public static List<ClipboardEntry> Entries { get; } = new();
        public static event Action? HistoryChanged;

        public static void Attach(IntPtr hwnd)
        {
            if (_hwnd != IntPtr.Zero) return;
            _hwnd = hwnd;
            LoadPersisted();
            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProc);
            AddClipboardFormatListener(hwnd);
        }

        public static void Detach()
        {
            if (_hwnd != IntPtr.Zero)
            {
                RemoveClipboardFormatListener(_hwnd);
                _hwndSource?.RemoveHook(WndProc);
                _hwnd = IntPtr.Zero;
            }
        }

        private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x031D /* WM_CLIPBOARDUPDATE */ && !IsPaused)
            {
                if (_ignoreNext) { _ignoreNext = false; return IntPtr.Zero; }
                CaptureCurrentClipboard();
            }
            return IntPtr.Zero;
        }

        public static void CaptureCurrentClipboard()
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string txt = Clipboard.GetText();
                    if (string.IsNullOrEmpty(txt)) return;
                    if (Entries.FirstOrDefault()?.TextContent == txt) return;
                    string preview = txt.Replace("\r", " ").Replace("\n", " ");
                    if (preview.Length > 140) preview = preview[..140] + "...";
                    Entries.Insert(0, new ClipboardEntry(Guid.NewGuid(), "Text", preview, txt, null, DateTime.Now, false));
                }
                else if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList().Cast<string>().ToArray();
                    if (files.Length == 0) return;
                    Entries.Insert(0, new ClipboardEntry(Guid.NewGuid(), "Files", $"{files.Length} file(s): {Path.GetFileName(files[0])}", null, files, DateTime.Now, false));
                }
                else if (Clipboard.ContainsImage())
                {
                    var img = Clipboard.GetImage();
                    if (img != null)
                        Entries.Insert(0, new ClipboardEntry(Guid.NewGuid(), "Image", $"Image ({img.PixelWidth}×{img.PixelHeight})", null, null, DateTime.Now, false));
                }
                TrimAndSave();
                HistoryChanged?.Invoke();
            }
            catch { }
        }

        public static void CopyEntryBack(ClipboardEntry entry)
        {
            _ignoreNext = true;
            if (entry.TextContent != null) Clipboard.SetText(entry.TextContent);
            else if (entry.Files != null)
            {
                var sc = new System.Collections.Specialized.StringCollection();
                sc.AddRange(entry.Files);
                Clipboard.SetFileDropList(sc);
            }
        }

        public static void TogglePin(Guid id)
        {
            int idx = Entries.FindIndex(e => e.Id == id);
            if (idx >= 0)
            {
                Entries[idx] = Entries[idx] with { Pinned = !Entries[idx].Pinned };
                SavePersisted();
                HistoryChanged?.Invoke();
            }
        }

        public static void ClearUnpinned()
        {
            Entries.RemoveAll(e => !e.Pinned);
            SavePersisted();
            HistoryChanged?.Invoke();
        }

        private static void TrimAndSave()
        {
            while (Entries.Count > 150)
            {
                int idx = Entries.FindLastIndex(e => !e.Pinned);
                if (idx < 0) break;
                Entries.RemoveAt(idx);
            }
            SavePersisted();
        }

        private static void SavePersisted()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
                var textOnly = Entries.Where(e => e.Kind == "Text").Take(80).ToList();
                File.WriteAllText(StorePath, JsonSerializer.Serialize(textOnly));
            }
            catch { }
        }

        private static void LoadPersisted()
        {
            try
            {
                if (File.Exists(StorePath))
                {
                    var loaded = JsonSerializer.Deserialize<List<ClipboardEntry>>(File.ReadAllText(StorePath));
                    if (loaded != null) Entries.AddRange(loaded);
                }
            }
            catch { }
        }
    }
}
