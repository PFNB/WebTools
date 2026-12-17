using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DiffPlex.DiffBuilder.Model;
using Microsoft.Win32;
using WinToolbox.Core;
using WinToolbox.Services;

namespace WinToolbox.Tools.Developer;

// 89. JSON Formatter
public sealed class JsonFormatterTool : UserControl
{
    public JsonFormatterTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var inBox = UiFactory.CreateCodeBox(false, 200, false);
        inBox.Text = "{\"app\":\"Windows Toolbox\",\"tools\":102,\"free\":true}";
        var outBox = UiFactory.CreateCodeBox(true, 200, false);
        var banner = UiFactory.CreateStatusBanner();

        void Run(bool minify, bool sort, int indent = 2)
        {
            var (ok, output, err) = DevToolsService.FormatJson(inBox.Text, minify, sort, indent);
            if (ok) { outBox.Text = output; banner.ShowSuccess(minify ? "Minified valid JSON." : "Formatted valid JSON."); }
            else banner.ShowError(err ?? "Invalid JSON.");
        }

        var fmt2 = UiFactory.CreatePrimaryButton("Format (2 spaces)", "\uE943", (_, _) => Run(false, false, 2));
        var fmt4 = UiFactory.CreateSecondaryButton("Format (4 spaces)", null, (_, _) => Run(false, false, 4));
        var sortBtn = UiFactory.CreateSecondaryButton("Sort Keys", null, (_, _) => Run(false, true, 2));
        var minBtn = UiFactory.CreateSecondaryButton("Minify", null, (_, _) => Run(true, false));
        var copyBtn = UiFactory.CreateSecondaryButton("Copy Output", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        fmt4.Margin = new Thickness(6, 0, 0, 0); sortBtn.Margin = new Thickness(6, 0, 0, 0); minBtn.Margin = new Thickness(6, 0, 0, 0); copyBtn.Margin = new Thickness(6, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
        bar.Children.Add(fmt2); bar.Children.Add(fmt4); bar.Children.Add(sortBtn); bar.Children.Add(minBtn); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(inBox); s.Children.Add(bar); s.Children.Add(banner); s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("JSON Formatter & Validator", s));
        Content = scroll;
    }
}

// 90. Base64
public sealed class Base64Tool : UserControl
{
    public Base64Tool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var plainBox = UiFactory.CreateCodeBox(false, 150, true);
        var b64Box = UiFactory.CreateCodeBox(false, 150, true);
        var urlSafe = UiFactory.CreateCheckBox("URL-safe Base64 (- and _ without padding)", false);
        var banner = UiFactory.CreateStatusBanner();

        var encBtn = UiFactory.CreatePrimaryButton("Encode → Base64", null, (_, _) =>
        {
            b64Box.Text = DevToolsService.EncodeBase64(plainBox.Text, urlSafe.IsChecked == true);
            banner.ShowSuccess("Encoded to Base64.");
        });
        var decBtn = UiFactory.CreateSecondaryButton("Decode ← Base64", null, (_, _) =>
        {
            try { plainBox.Text = DevToolsService.DecodeBase64(b64Box.Text); banner.ShowSuccess("Decoded Base64."); }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        });
        var fileBtn = UiFactory.CreateSecondaryButton("File to Base64...", "\uE8E5", (_, _) =>
        {
            var dlg = new OpenFileDialog();
            if (dlg.ShowDialog() == true)
            {
                b64Box.Text = Convert.ToBase64String(File.ReadAllBytes(dlg.FileName));
                banner.ShowSuccess($"Encoded {Path.GetFileName(dlg.FileName)} ({b64Box.Text.Length:N0} chars).");
            }
        });
        decBtn.Margin = new Thickness(8, 0, 0, 0); fileBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(encBtn); bar.Children.Add(decBtn); bar.Children.Add(fileBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateLabel("Plain Text", true, 12));
        s.Children.Add(plainBox);
        s.Children.Add(urlSafe);
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(UiFactory.CreateLabel("Base64 Output", true, 12));
        s.Children.Add(b64Box);
        root.Children.Add(UiFactory.CreateCard("Base64 Encoder / Decoder", s));
        Content = scroll;
    }
}

// 91. Hash Generator
public sealed class HashGeneratorTool : UserControl
{
    public HashGeneratorTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var textBox = UiFactory.CreateCodeBox(false, 100, true);
        var filePicker = UiFactory.CreateFilePicker("Or Hash a File", "All Files|*.*");
        var outBox = UiFactory.CreateCodeBox(true, 170, false);
        var compareBox = UiFactory.CreateTextBox("Paste expected hash to verify...", "");
        var banner = UiFactory.CreateStatusBanner();
        Dictionary<string, string> lastHashes = new();

        void RenderHashes(Dictionary<string, string> h)
        {
            lastHashes = h;
            outBox.Text = string.Join(Environment.NewLine, h.Select(kv => $"{kv.Key,-8}: {kv.Value}"));
            CheckCompare();
        }

        void CheckCompare()
        {
            string exp = compareBox.Text.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(exp)) return;
            var match = lastHashes.FirstOrDefault(kv => kv.Value.Equals(exp, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(match.Key)) banner.ShowSuccess($"MATCH! Verified {match.Key}.");
            else banner.ShowError("No hash matches the expected value.");
        }

        textBox.TextChanged += (_, _) => RenderHashes(DevToolsService.ComputeAllHashes(Encoding.UTF8.GetBytes(textBox.Text)));
        filePicker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            banner.ShowInfo("Hashing file...");
            var h = await DevToolsService.ComputeFileHashesAsync(p);
            RenderHashes(h);
            banner.ShowSuccess($"Hashed {Path.GetFileName(p)}.");
        };
        compareBox.TextChanged += (_, _) => CheckCompare();
        RenderHashes(DevToolsService.ComputeAllHashes(Array.Empty<byte>()));

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateLabel("Input Text", true, 12));
        s.Children.Add(textBox);
        s.Children.Add(filePicker);
        outBox.Margin = new Thickness(0, 6, 0, 6);
        s.Children.Add(outBox);
        s.Children.Add(UiFactory.CreateSettingRow("Verify Expected Hash", null, compareBox));
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Hash Generator (MD5, SHA-1/256/384/512, CRC32)", s));
        Content = scroll;
    }
}

// 92. UUID Generator
public sealed class UuidGeneratorTool : UserControl
{
    public UuidGeneratorTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var verCombo = UiFactory.CreateComboBox(new[] { "UUID v4 (Random)", "UUID v7 (Time-ordered)", "NIL UUID" }, 0, 210);
        var (cntRow, cntSlider, _) = UiFactory.CreateSliderRow("Count", 1, 100, 5, 1);
        var upper = UiFactory.CreateCheckBox("Uppercase", false);
        var noHyphens = UiFactory.CreateCheckBox("No Hyphens", false);
        var braces = UiFactory.CreateCheckBox("Wrap in {braces}", false);
        var outBox = UiFactory.CreateCodeBox(true, 220, false);

        void Gen()
        {
            string ver = verCombo.SelectedIndex == 1 ? "v7" : verCombo.SelectedIndex == 2 ? "nil" : "v4";
            outBox.Text = string.Join(Environment.NewLine, Enumerable.Range(0, (int)cntSlider.Value)
                .Select(_ => DevToolsService.GenerateUuid(ver, upper.IsChecked == true, noHyphens.IsChecked == true, braces.IsChecked == true)));
        }
        Gen();

        var genBtn = UiFactory.CreatePrimaryButton("Generate", "\uE72C", (_, _) => Gen());
        var copyBtn = UiFactory.CreateSecondaryButton("Copy All", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        copyBtn.Margin = new Thickness(8, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(genBtn); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("UUID Version", null, verCombo));
        s.Children.Add(cntRow);
        s.Children.Add(upper); s.Children.Add(noHyphens); s.Children.Add(braces);
        s.Children.Add(bar); s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("UUID / GUID Generator", s));
        Content = scroll;
    }
}

// 93. JWT Decoder
public sealed class JwtDecoderTool : UserControl
{
    public JwtDecoderTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var jwtBox = UiFactory.CreateCodeBox(false, 100, true);
        var secretBox = UiFactory.CreateTextBox("Optional HS256 secret...", "");
        var headerBox = UiFactory.CreateCodeBox(true, 110, false);
        var payloadBox = UiFactory.CreateCodeBox(true, 160, false);
        var banner = UiFactory.CreateStatusBanner();

        void Decode()
        {
            if (string.IsNullOrWhiteSpace(jwtBox.Text)) return;
            var res = DevToolsService.DecodeJwt(jwtBox.Text);
            if (!res.IsValidFormat) { banner.ShowError(res.Error); return; }
            headerBox.Text = res.HeaderJson;
            payloadBox.Text = res.PayloadJson;
            string expInfo = res.ExpiresAt.HasValue
                ? (res.IsExpired == true ? $"EXPIRED ({res.ExpiresAt:u})" : $"Valid until {res.ExpiresAt:u}")
                : "No expiration claim";
            string sigInfo = "";
            if (!string.IsNullOrEmpty(secretBox.Text))
                sigInfo = DevToolsService.VerifyJwtHs256(jwtBox.Text, secretBox.Text) ? "  •  HS256 Signature VALID" : "  •  HS256 Signature INVALID";
            if (res.IsExpired == true) banner.ShowWarning($"Alg: {res.Algorithm}  •  {expInfo}{sigInfo}");
            else banner.ShowSuccess($"Alg: {res.Algorithm}  •  {expInfo}{sigInfo}");
        }

        jwtBox.TextChanged += (_, _) => Decode();
        secretBox.TextChanged += (_, _) => Decode();

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateLabel("Paste JWT Token", true, 12));
        s.Children.Add(jwtBox);
        s.Children.Add(UiFactory.CreateSettingRow("Verify HS256 Secret (Optional)", null, secretBox));
        s.Children.Add(banner);
        s.Children.Add(UiFactory.CreateLabel("Header", true, 12));
        s.Children.Add(headerBox);
        s.Children.Add(UiFactory.CreateLabel("Payload", true, 12));
        s.Children.Add(payloadBox);
        root.Children.Add(UiFactory.CreateCard("JWT Decoder & Verifier", s));
        Content = scroll;
    }
}

// 94. Timestamp Converter
public sealed class TimestampConverterTool : UserControl
{
    public TimestampConverterTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var liveNow = UiFactory.CreateLabel("", false, 15);
        var tsBox = UiFactory.CreateTextBox("Unix seconds or ms...", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
        var outBox = UiFactory.CreateCodeBox(true, 130, true);
        var dateBox = UiFactory.CreateTextBox("YYYY-MM-DD HH:MM:SS", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => liveNow.Text = $"Current Unix Epoch:  {DateTimeOffset.UtcNow.ToUnixTimeSeconds()} s   |   {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} ms";
        timer.Start();
        Unloaded += (_, _) => timer.Stop();

        void ConvertTs()
        {
            if (!long.TryParse(tsBox.Text.Trim(), out long v)) { outBox.Text = "Enter a valid integer timestamp."; return; }
            var dt = Math.Abs(v) > 99_999_999_999 ? DateTimeOffset.FromUnixTimeMilliseconds(v) : DateTimeOffset.FromUnixTimeSeconds(v);
            outBox.Text =
                $"Local Time:  {dt.ToLocalTime():yyyy-MM-dd HH:mm:ss zzz}\n" +
                $"UTC Time:    {dt.ToUniversalTime():yyyy-MM-dd HH:mm:ss} UTC\n" +
                $"ISO-8601:    {dt:O}\n" +
                $"Relative:    {DevToolsService.FormatRelativeTime(dt)}";
        }
        tsBox.TextChanged += (_, _) => ConvertTs();
        ConvertTs();

        var toEpochBtn = UiFactory.CreateSecondaryButton("Date → Unix", null, (_, _) =>
        {
            if (DateTimeOffset.TryParse(dateBox.Text, out var dt))
                tsBox.Text = dt.ToUnixTimeSeconds().ToString();
        });

        var s = new StackPanel();
        s.Children.Add(liveNow);
        s.Children.Add(UiFactory.CreateSettingRow("Unix Timestamp (s or ms)", null, tsBox));
        s.Children.Add(outBox);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        dateBox.Width = 220; toEpochBtn.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(dateBox); row.Children.Add(toEpochBtn);
        s.Children.Add(UiFactory.CreateSettingRow("Human Date → Unix", null, row));
        root.Children.Add(UiFactory.CreateCard("Unix Timestamp Converter", s));
        Content = scroll;
    }
}

// 95. Diff Checker
public sealed class DiffCheckerTool : UserControl
{
    public DiffCheckerTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var leftBox = UiFactory.CreateCodeBox(false, 160, false);
        var rightBox = UiFactory.CreateCodeBox(false, 160, false);
        var ignoreWs = UiFactory.CreateCheckBox("Ignore whitespace", false);
        var diffOut = UiFactory.CreateCodeBox(true, 220, false);
        var banner = UiFactory.CreateStatusBanner();

        var cmpBtn = UiFactory.CreatePrimaryButton("Compare Text", "\uE943", (_, _) =>
        {
            var model = DevToolsService.BuildSideBySideDiff(leftBox.Text, rightBox.Text, ignoreWs.IsChecked == true);
            var sb = new StringBuilder();
            int added = 0, removed = 0;
            for (int i = 0; i < model.NewText.Lines.Count; i++)
            {
                var n = model.NewText.Lines[i];
                var o = i < model.OldText.Lines.Count ? model.OldText.Lines[i] : null;
                if (n.Type == ChangeType.Inserted) { sb.AppendLine($"+ {n.Text}"); added++; }
                else if (o?.Type == ChangeType.Deleted) { sb.AppendLine($"- {o.Text}"); removed++; }
                else if (n.Type == ChangeType.Modified) { sb.AppendLine($"- {o?.Text}"); sb.AppendLine($"+ {n.Text}"); added++; removed++; }
                else sb.AppendLine($"  {n.Text}");
            }
            diffOut.Text = sb.ToString();
            banner.ShowInfo($"+{added} added/modified, -{removed} removed/modified lines.");
        });

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateTwoColumnGrid(leftBox, rightBox));
        s.Children.Add(ignoreWs);
        cmpBtn.Margin = new Thickness(0, 6, 0, 6);
        s.Children.Add(cmpBtn);
        s.Children.Add(banner);
        s.Children.Add(diffOut);
        root.Children.Add(UiFactory.CreateCard("Diff Checker", s));
        Content = scroll;
    }
}

// 96. Regex Tester
public sealed class RegexTesterTool : UserControl
{
    public RegexTesterTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var patBox = UiFactory.CreateTextBox("Regex pattern...", @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b");
        var ignoreCase = UiFactory.CreateCheckBox("Ignore Case (i)", false);
        var multiline = UiFactory.CreateCheckBox("Multiline (m)", true);
        var testBox = UiFactory.CreateCodeBox(false, 130, true);
        testBox.Text = "Contact support@example.com or sales@company.org for info.";
        var outBox = UiFactory.CreateCodeBox(true, 160, true);
        var banner = UiFactory.CreateStatusBanner();

        void Eval()
        {
            try
            {
                var opts = RegexOptions.None;
                if (ignoreCase.IsChecked == true) opts |= RegexOptions.IgnoreCase;
                if (multiline.IsChecked == true) opts |= RegexOptions.Multiline;
                var matches = Regex.Matches(testBox.Text, patBox.Text, opts);
                var lines = matches.Select((m, idx) => $"Match {idx + 1} [@{m.Index}, len {m.Length}]: {m.Value}");
                outBox.Text = string.Join(Environment.NewLine, lines);
                banner.ShowSuccess($"Found {matches.Count} match(es).");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        }

        patBox.TextChanged += (_, _) => Eval();
        testBox.TextChanged += (_, _) => Eval();
        ignoreCase.Click += (_, _) => Eval();
        multiline.Click += (_, _) => Eval();
        Eval();

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Pattern", null, patBox));
        s.Children.Add(ignoreCase); s.Children.Add(multiline);
        s.Children.Add(testBox);
        s.Children.Add(banner);
        s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("Regex Tester", s));
        Content = scroll;
    }
}

// 97. Clean Links
public sealed class CleanLinksTool : UserControl
{
    public CleanLinksTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var inBox = UiFactory.CreateCodeBox(false, 120, true);
        inBox.Text = "https://example.com/product?id=42&utm_source=newsletter&fbclid=IwAR12345&gclid=abc";
        var outBox = UiFactory.CreateCodeBox(true, 120, true);
        var banner = UiFactory.CreateStatusBanner();

        void Clean()
        {
            var lines = inBox.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var cleaned = new List<string>();
            int removedCount = 0;
            foreach (var l in lines)
            {
                var (c, rem) = DevToolsService.CleanUrl(l);
                cleaned.Add(c);
                removedCount += rem.Count;
            }
            outBox.Text = string.Join(Environment.NewLine, cleaned);
            banner.ShowSuccess($"Stripped {removedCount} tracking parameter(s).");
        }

        inBox.TextChanged += (_, _) => Clean();
        Clean();
        var copyBtn = UiFactory.CreatePrimaryButton("Copy Clean URL(s)", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));

        var s = new StackPanel();
        s.Children.Add(inBox); s.Children.Add(banner); s.Children.Add(outBox);
        copyBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(copyBtn);
        root.Children.Add(UiFactory.CreateCard("Clean Tracking Links (UTM, fbclid, gclid, Amazon ref)", s));
        Content = scroll;
    }
}

// 98. Coordinate Picker (with Global System-Wide Hotkey F8 / F9)
public sealed class CoordinatePickerTool : UserControl
{
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int HOTKEY_ID = 0x7A01;
    private const int WM_HOTKEY = 0x0312;
    private System.Windows.Interop.HwndSource? _hwndSource;
    private IntPtr _hwnd;
    private POINT? _lastPoint;

    public CoordinatePickerTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var liveLbl = new TextBlock { Text = "X: 0, Y: 0", FontSize = 22, FontWeight = FontWeights.Bold };
        liveLbl.SetResourceReference(TextBlock.ForegroundProperty, "AppAccentBrush");
        var hotkeyCombo = UiFactory.CreateComboBox(new[] { "F8 (Global Hotkey)", "F9 (Global Hotkey)", "Ctrl + Shift + X" }, 0, 200);
        var banner = UiFactory.CreateStatusBanner();
        var logBox = UiFactory.CreateCodeBox(true, 220, false);

        void LogPoint()
        {
            if (!GetCursorPos(out var pt)) return;
            string delta = _lastPoint.HasValue
                ? $"   |   ΔX={pt.X - _lastPoint.Value.X}, ΔY={pt.Y - _lastPoint.Value.Y}, Dist={Math.Sqrt(Math.Pow(pt.X - _lastPoint.Value.X, 2) + Math.Pow(pt.Y - _lastPoint.Value.Y, 2)):0.1}px"
                : "";
            _lastPoint = pt;
            logBox.AppendText($"X={pt.X}, Y={pt.Y}   (Norm: {pt.X / SystemParameters.PrimaryScreenWidth:0.000}, {pt.Y / SystemParameters.PrimaryScreenHeight:0.000}){delta}{Environment.NewLine}");
            logBox.ScrollToEnd();
            System.Media.SystemSounds.Asterisk.Play();
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                LogPoint();
                handled = true;
            }
            return IntPtr.Zero;
        }

        void BindHotkey()
        {
            if (_hwnd == IntPtr.Zero) return;
            UnregisterHotKey(_hwnd, HOTKEY_ID);
            (uint mod, uint vk) = hotkeyCombo.SelectedIndex switch
            {
                1 => (0u, 0x78u), // F9
                2 => (0x0002u | 0x0004u, 0x58u), // Ctrl+Shift+X
                _ => (0u, 0x77u) // F8
            };
            bool ok = RegisterHotKey(_hwnd, HOTKEY_ID, mod, vk);
            if (ok) banner.ShowSuccess($"Global hotkey active: press {hotkeyCombo.SelectedItem} anywhere on Windows to log cursor position!");
            else banner.ShowWarning("Could not register global hotkey (may be in use by another app).");
        }

        Loaded += (_, _) =>
        {
            var win = Window.GetWindow(this);
            if (win != null)
            {
                _hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
                _hwndSource = System.Windows.Interop.HwndSource.FromHwnd(_hwnd);
                _hwndSource?.AddHook(WndProc);
                BindHotkey();
            }
        };

        Unloaded += (_, _) =>
        {
            if (_hwnd != IntPtr.Zero) UnregisterHotKey(_hwnd, HOTKEY_ID);
            _hwndSource?.RemoveHook(WndProc);
        };

        hotkeyCombo.SelectionChanged += (_, _) => BindHotkey();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (_, _) =>
        {
            if (GetCursorPos(out var pt))
                liveLbl.Text = $"Physical: ({pt.X}, {pt.Y})   |   Normalized: ({pt.X / SystemParameters.PrimaryScreenWidth:0.000}, {pt.Y / SystemParameters.PrimaryScreenHeight:0.000})";
        };
        timer.Start();
        Unloaded += (_, _) => timer.Stop();

        var capBtn = UiFactory.CreatePrimaryButton("Log Point Now", "\uE81A", (_, _) => LogPoint());
        var copyBtn = UiFactory.CreateSecondaryButton("Copy Log", "\uE8C8", (_, _) => Clipboard.SetText(logBox.Text));
        var clearBtn = UiFactory.CreateSecondaryButton("Clear", "\uE74D", (_, _) => { logBox.Clear(); _lastPoint = null; });
        copyBtn.Margin = new Thickness(8, 0, 0, 0);
        clearBtn.Margin = new Thickness(8, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(capBtn); bar.Children.Add(copyBtn); bar.Children.Add(clearBtn);

        var s = new StackPanel();
        s.Children.Add(liveLbl);
        s.Children.Add(UiFactory.CreateSettingRow("Global Capture Hotkey", "Works even when Kitbox is in the background.", hotkeyCombo));
        s.Children.Add(banner);
        s.Children.Add(bar);
        s.Children.Add(logBox);
        root.Children.Add(UiFactory.CreateCard("Live Screen Coordinate Picker", s));
        Content = scroll;
    }
}

// 99. Unicode Inspector
public sealed class UnicodeInspectorTool : UserControl
{
    public UnicodeInspectorTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var inBox = UiFactory.CreateTextBox("Paste text, emoji, or invisible chars...", "Hello \u200BWorld! 🚀");
        var outBox = UiFactory.CreateCodeBox(true, 230, false);
        var banner = UiFactory.CreateStatusBanner();

        void Inspect()
        {
            var items = DevToolsService.InspectUnicode(inBox.Text);
            int inv = items.Count(i => i.IsInvisible);
            outBox.Text = string.Join(Environment.NewLine,
                items.Select(i => $"{i.Index,3}: {i.DisplayChar,-6} {i.CodePoint,-9} {i.Category,-20} UTF8:[{i.Utf8Hex}]  {i.EscapeSeq}"));
            if (inv > 0) banner.ShowWarning($"Detected {inv} invisible/zero-width character(s)!");
            else banner.ShowInfo($"{items.Count} Unicode scalar value(s).");
        }

        inBox.TextChanged += (_, _) => Inspect();
        Inspect();

        var stripBtn = UiFactory.CreatePrimaryButton("Strip Invisible / Zero-Width Chars", "\uE74D", (_, _) =>
        {
            inBox.Text = DevToolsService.StripInvisibleChars(inBox.Text);
            banner.ShowSuccess("Stripped invisible characters.");
        });
        stripBtn.Margin = new Thickness(0, 8, 0, 0);

        var s = new StackPanel();
        s.Children.Add(inBox); s.Children.Add(banner); s.Children.Add(outBox); s.Children.Add(stripBtn);
        root.Children.Add(UiFactory.CreateCard("Unicode Inspector & Zero-Width Stripper", s));
        Content = scroll;
    }
}

// 100. Lorem Ipsum
public sealed class LoremIpsumTool : UserControl
{
    public LoremIpsumTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var unitCombo = UiFactory.CreateComboBox(new[] { "Paragraphs", "Sentences", "Words" }, 0, 160);
        var (cntRow, cntSlider, _) = UiFactory.CreateSliderRow("Count", 1, 20, 3, 1);
        var htmlCheck = UiFactory.CreateCheckBox("Wrap paragraphs in <p>...</p> tags", false);
        var outBox = UiFactory.CreateCodeBox(true, 230, true);

        void Gen() => outBox.Text = DevToolsService.GenerateLoremIpsum(unitCombo.SelectedItem?.ToString() ?? "Paragraphs", (int)cntSlider.Value, true, htmlCheck.IsChecked == true);
        Gen();

        var genBtn = UiFactory.CreatePrimaryButton("Generate", "\uE72C", (_, _) => Gen());
        var copyBtn = UiFactory.CreateSecondaryButton("Copy", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        copyBtn.Margin = new Thickness(8, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(genBtn); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Unit", null, unitCombo));
        s.Children.Add(cntRow); s.Children.Add(htmlCheck); s.Children.Add(bar); s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("Lorem Ipsum Generator", s));
        Content = scroll;
    }
}

// 101. Password Generator
public sealed class PasswordGeneratorTool : UserControl
{
    public PasswordGeneratorTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var (lenRow, lenSlider, _) = UiFactory.CreateSliderRow("Password Length", 8, 64, 20, 1);
        var up = UiFactory.CreateCheckBox("Uppercase (A-Z)", true);
        var lo = UiFactory.CreateCheckBox("Lowercase (a-z)", true);
        var dg = UiFactory.CreateCheckBox("Digits (0-9)", true);
        var sy = UiFactory.CreateCheckBox("Symbols (!@#$...)", true);
        var amb = UiFactory.CreateCheckBox("Exclude ambiguous (0, O, 1, l, I)", false);
        var outBox = UiFactory.CreateCodeBox(true, 120, false);
        var entLbl = UiFactory.CreateLabel("", false, 13);

        void Gen()
        {
            var lines = new List<string>();
            double ent = 0;
            for (int i = 0; i < 5; i++)
            {
                var (p, e) = DevToolsService.GeneratePassword((int)lenSlider.Value, up.IsChecked == true, lo.IsChecked == true, dg.IsChecked == true, sy.IsChecked == true, amb.IsChecked == true);
                lines.Add(p);
                ent = e;
            }
            outBox.Text = string.Join(Environment.NewLine, lines);
            string strength = ent >= 100 ? "Very Strong" : ent >= 75 ? "Strong" : ent >= 50 ? "Moderate" : "Weak";
            entLbl.Text = $"Cryptographic Entropy: {ent:0.0} bits ({strength})";
        }
        Gen();

        var genBtn = UiFactory.CreatePrimaryButton("Generate 5 Passwords", "\uE72C", (_, _) => Gen());
        var copyBtn = UiFactory.CreateSecondaryButton("Copy First", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text.Split('\n')[0].Trim()));
        copyBtn.Margin = new Thickness(8, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(genBtn); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(lenRow);
        s.Children.Add(up); s.Children.Add(lo); s.Children.Add(dg); s.Children.Add(sy); s.Children.Add(amb);
        s.Children.Add(bar); s.Children.Add(entLbl); outBox.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("Cryptographic Password Generator", s));
        Content = scroll;
    }
}

// 102. CSV <-> JSON
public sealed class CsvJsonTool : UserControl
{
    public CsvJsonTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var csvBox = UiFactory.CreateCodeBox(false, 160, false);
        csvBox.Text = "name,role,city\nAlice,Engineer,Seattle\nBob,Designer,Austin";
        var jsonBox = UiFactory.CreateCodeBox(false, 160, false);
        var delimCombo = UiFactory.CreateComboBox(new[] { "Comma (,)", "Semicolon (;)", "Tab (\\t)", "Pipe (|)" }, 0, 150);
        var banner = UiFactory.CreateStatusBanner();

        char Delim() => delimCombo.SelectedIndex switch { 1 => ';', 2 => '\t', 3 => '|', _ => ',' };

        var toJson = UiFactory.CreatePrimaryButton("CSV → JSON", null, (_, _) =>
        {
            try { jsonBox.Text = DevToolsService.CsvToJson(csvBox.Text, Delim(), true, true); banner.ShowSuccess("Converted CSV to JSON."); }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        });
        var toCsv = UiFactory.CreateSecondaryButton("JSON → CSV", null, (_, _) =>
        {
            try { csvBox.Text = DevToolsService.JsonToCsv(jsonBox.Text, Delim()); banner.ShowSuccess("Converted JSON to CSV."); }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        });
        toCsv.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(toJson); bar.Children.Add(toCsv);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Delimiter", null, delimCombo));
        s.Children.Add(UiFactory.CreateLabel("CSV", true, 12));
        s.Children.Add(csvBox);
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(UiFactory.CreateLabel("JSON", true, 12));
        s.Children.Add(jsonBox);
        root.Children.Add(UiFactory.CreateCard("CSV ↔ JSON Converter", s));
        Content = scroll;
    }
}
