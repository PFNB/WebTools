using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using QRCoder;
using WinToolbox.Core;
using WinToolbox.Services;

namespace WinToolbox.Tools.Files;

// 66. QR Code
public sealed class QrCodeTool : UserControl
{
    private byte[]? _pngBytes;

    public QrCodeTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var typeCombo = UiFactory.CreateComboBox(new[] { "Text / URL", "Wi-Fi Network", "Email", "Phone" }, 0, 180);
        var mainInput = UiFactory.CreateTextBox("https://github.com", "https://microsoft.com");
        var extraInput = UiFactory.CreateTextBox("Password (for Wi-Fi)", "");
        var eccCombo = UiFactory.CreateComboBox(new[] { "L (7%)", "M (15%)", "Q (25%)", "H (30%)" }, 1, 130);
        var qrImg = new Image { Width = 220, Height = 220, Margin = new Thickness(0, 10, 0, 10) };
        var banner = UiFactory.CreateStatusBanner();

        void Regenerate()
        {
            string payload = typeCombo.SelectedIndex switch
            {
                1 => $"WIFI:T:WPA;S:{mainInput.Text};P:{extraInput.Text};;",
                2 => $"mailto:{mainInput.Text}",
                3 => $"tel:{mainInput.Text}",
                _ => mainInput.Text
            };
            if (string.IsNullOrWhiteSpace(payload)) return;
            var ecc = (QRCodeGenerator.ECCLevel)eccCombo.SelectedIndex;
            _pngBytes = FileToolsService.GenerateQrPng(payload, ecc, System.Drawing.Color.Black, System.Drawing.Color.White, 12);
            qrImg.Source = WinRtVisionService.BytesToBitmapImage(_pngBytes);
        }

        mainInput.TextChanged += (_, _) => Regenerate();
        extraInput.TextChanged += (_, _) => Regenerate();
        typeCombo.SelectionChanged += (_, _) => Regenerate();
        eccCombo.SelectionChanged += (_, _) => Regenerate();
        Regenerate();

        var savePng = UiFactory.CreatePrimaryButton("Save PNG...", "\uE74E", (_, _) =>
        {
            if (_pngBytes == null) return;
            var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = "qrcode.png" };
            if (dlg.ShowDialog() == true) { File.WriteAllBytes(dlg.FileName, _pngBytes); banner.ShowSuccess($"Saved {dlg.FileName}"); }
        });
        var saveSvg = UiFactory.CreateSecondaryButton("Save SVG...", "\uE943", (_, _) =>
        {
            var dlg = new SaveFileDialog { Filter = "SVG|*.svg", FileName = "qrcode.svg" };
            if (dlg.ShowDialog() == true)
            {
                string svg = FileToolsService.GenerateQrSvg(mainInput.Text, (QRCodeGenerator.ECCLevel)eccCombo.SelectedIndex);
                File.WriteAllText(dlg.FileName, svg);
                banner.ShowSuccess($"Saved {dlg.FileName}");
            }
        });
        var copyBtn = UiFactory.CreateSecondaryButton("Copy Image", "\uE8C8", (_, _) =>
        {
            if (_pngBytes != null) { Clipboard.SetImage(WinRtVisionService.BytesToBitmapImage(_pngBytes)); banner.ShowSuccess("Copied QR code to clipboard."); }
        });
        saveSvg.Margin = new Thickness(8, 0, 0, 0);
        copyBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(savePng); bar.Children.Add(saveSvg); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("QR Type", null, typeCombo),
            UiFactory.CreateSettingRow("Error Correction", null, eccCombo)));
        s.Children.Add(UiFactory.CreateSettingRow("Content / SSID / Email", null, mainInput));
        s.Children.Add(UiFactory.CreateSettingRow("Wi-Fi Password (if Wi-Fi)", null, extraInput));
        s.Children.Add(qrImg);
        s.Children.Add(bar);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("QR Code Generator", s));
        Content = scroll;
    }
}

// 67. Batch Rename
public sealed class BatchRenameTool : UserControl
{
    private List<(string OldPath, string NewPath)> _lastHistory = new();

    public BatchRenameTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Files to Rename", "All Files|*.*", true);
        var findBox = UiFactory.CreateTextBox("Find text...", "");
        var repBox = UiFactory.CreateTextBox("Replace with...", "");
        var regexCheck = UiFactory.CreateCheckBox("Use Regular Expression for Find/Replace", false);
        var prefixBox = UiFactory.CreateTextBox("Prefix...", "");
        var suffixBox = UiFactory.CreateTextBox("Suffix...", "");
        var numCheck = UiFactory.CreateCheckBox("Append sequential number", false);
        var startBox = UiFactory.CreateTextBox("1", "1");
        var padBox = UiFactory.CreateTextBox("3", "3");
        var caseCombo = UiFactory.CreateComboBox(new[] { "None", "Lower", "Upper", "Title" }, 0, 140);
        var extBox = UiFactory.CreateTextBox("Optional new ext (e.g. jpg)", "");
        var previewBox = UiFactory.CreateCodeBox(readOnly: true, height: 180, wrap: false);
        var banner = UiFactory.CreateStatusBanner();

        List<RenamePreviewItem> BuildPlan()
        {
            int.TryParse(startBox.Text, out int st);
            int.TryParse(padBox.Text, out int pad);
            var opts = new RenameRuleOptions(findBox.Text, repBox.Text, regexCheck.IsChecked == true,
                prefixBox.Text, suffixBox.Text, numCheck.IsChecked == true, Math.Max(0, st), Math.Max(1, pad),
                caseCombo.SelectedItem?.ToString() ?? "None", extBox.Text.Trim());
            return FileToolsService.PreviewBatchRename(picker.Files, opts);
        }

        void RefreshPreview()
        {
            try
            {
                var plan = BuildPlan();
                previewBox.Text = string.Join(Environment.NewLine,
                    plan.Select(p => $"{p.OriginalName}  ->  {p.NewName}{(p.HasConflict ? "  [CONFLICT]" : "")}"));
            }
            catch (Exception ex) { previewBox.Text = ex.Message; }
        }

        picker.FilesChanged += RefreshPreview;
        findBox.TextChanged += (_, _) => RefreshPreview();
        repBox.TextChanged += (_, _) => RefreshPreview();
        prefixBox.TextChanged += (_, _) => RefreshPreview();
        suffixBox.TextChanged += (_, _) => RefreshPreview();
        extBox.TextChanged += (_, _) => RefreshPreview();
        numCheck.Click += (_, _) => RefreshPreview();
        regexCheck.Click += (_, _) => RefreshPreview();
        caseCombo.SelectionChanged += (_, _) => RefreshPreview();

        var applyBtn = UiFactory.CreatePrimaryButton("Rename Files", "\uE8AC", (_, _) =>
        {
            try
            {
                var plan = BuildPlan();
                if (plan.Count == 0) return;
                _lastHistory = FileToolsService.ExecuteBatchRename(plan);
                picker.FileList.Items.Clear();
                foreach (var p in plan) picker.FileList.Items.Add(p.NewPath);
                RefreshPreview();
                banner.ShowSuccess($"Renamed {_lastHistory.Count} file(s).");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        });

        var undoBtn = UiFactory.CreateSecondaryButton("Undo Last Rename", "\uE7A7", (_, _) =>
        {
            if (_lastHistory.Count == 0) return;
            FileToolsService.UndoBatchRename(_lastHistory);
            _lastHistory.Clear();
            banner.ShowInfo("Reverted last batch rename.");
        });
        undoBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
        bar.Children.Add(applyBtn); bar.Children.Add(undoBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Find", null, findBox),
            UiFactory.CreateSettingRow("Replace", null, repBox)));
        s.Children.Add(regexCheck);
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Prefix", null, prefixBox),
            UiFactory.CreateSettingRow("Suffix", null, suffixBox)));
        s.Children.Add(numCheck);
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Start Number", null, startBox),
            UiFactory.CreateSettingRow("Zero-Pad Digits", null, padBox)));
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Case", null, caseCombo),
            UiFactory.CreateSettingRow("New Extension", null, extBox)));
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(previewBox);
        root.Children.Add(UiFactory.CreateCard("Batch Rename Files", s));
        Content = scroll;
    }
}

// 68. Find Duplicates
public sealed class FindDuplicatesTool : UserControl
{
    private List<DuplicateGroup> _groups = new();

    public FindDuplicatesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var folderPicker = UiFactory.CreateFolderPicker("Folder to Scan", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        var minKbBox = UiFactory.CreateTextBox("10", "10");
        var resultsPanel = new StackPanel();
        var banner = UiFactory.CreateStatusBanner();
        var checkBoxes = new List<(CheckBox Cb, string FilePath)>();

        var scanBtn = UiFactory.CreatePrimaryButton("Scan for Duplicates", "\uE721", async (_, _) =>
        {
            if (!Directory.Exists(folderPicker.SelectedPath)) return;
            long.TryParse(minKbBox.Text, out long minKb);
            resultsPanel.Children.Clear();
            checkBoxes.Clear();
            banner.ShowInfo("Scanning files (3-stage SHA-256)...");

            _groups = await FileToolsService.FindDuplicatesAsync(new[] { folderPicker.SelectedPath }, minKb * 1024);
            if (_groups.Count == 0) { banner.ShowSuccess("No duplicate files found!"); return; }

            long wasted = _groups.Sum(g => g.FileSize * (g.FilePaths.Count - 1));
            banner.ShowWarning($"Found {_groups.Count} duplicate group(s) wasting {wasted / 1048576.0:0.00} MB.");

            foreach (var g in _groups)
            {
                var grpStack = new StackPanel();
                grpStack.Children.Add(UiFactory.CreateLabel($"{g.FileSize / 1024.0:0.0} KB × {g.FilePaths.Count} copies  (SHA-256: {g.Hash[..12]}...)", false, 12.5));
                for (int i = 0; i < g.FilePaths.Count; i++)
                {
                    var cb = UiFactory.CreateCheckBox(g.FilePaths[i], i > 0); // keep first by default
                    checkBoxes.Add((cb, g.FilePaths[i]));
                    grpStack.Children.Add(cb);
                }
                resultsPanel.Children.Add(UiFactory.CreateCard(null, grpStack));
            }
        });

        var deleteBtn = UiFactory.CreateDangerButton("Move Checked Duplicates to Recycle Bin", "\uE74D", (_, _) =>
        {
            var targets = checkBoxes.Where(x => x.Cb.IsChecked == true && File.Exists(x.FilePath)).ToList();
            int removed = 0;
            foreach (var t in targets)
            {
                if (WindowsNativeService.SendToRecycleBin(t.FilePath)) removed++;
            }
            banner.ShowSuccess($"Moved {removed} duplicate file(s) to the Recycle Bin.");
        });
        deleteBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(scanBtn); bar.Children.Add(deleteBtn);

        var s = new StackPanel();
        s.Children.Add(folderPicker);
        s.Children.Add(UiFactory.CreateSettingRow("Minimum File Size (KB)", null, minKbBox));
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(resultsPanel);
        root.Children.Add(UiFactory.CreateCard("Find Duplicate Files", s));
        Content = scroll;
    }
}

// 69. Zip & Unzip (ZIP, RAR, 7Z, TAR, GZ)
public sealed class ZipUnzipTool : UserControl
{
    public ZipUnzipTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var archivePicker = UiFactory.CreateFilePicker("Archive to Extract (.zip, .rar, .7z, .tar, .gz)", "Archives|*.zip;*.rar;*.7z;*.tar;*.gz;*.bz2;*.xz|All|*.*");
        var entriesBox = UiFactory.CreateCodeBox(readOnly: true, height: 140, wrap: false);
        var extractOut = UiFactory.CreateFolderPicker("Extract To", AppSettings.Current.ResolveOutputDir());
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        archivePicker.PathChanged += p =>
        {
            if (!File.Exists(p)) return;
            try
            {
                var entries = FileToolsService.ListArchiveEntries(p);
                entriesBox.Text = string.Join(Environment.NewLine, entries.Take(200).Select(e => $"{e.Key}  ({e.Size:N0} bytes)"));
            }
            catch (Exception ex) { entriesBox.Text = ex.Message; }
        };

        var extractBtn = UiFactory.CreatePrimaryButton("Extract Archive", "\uE8B7", async (_, _) =>
        {
            if (!File.Exists(archivePicker.SelectedPath)) return;
            string dir = string.IsNullOrWhiteSpace(extractOut.SelectedPath) ? AppSettings.Current.ResolveOutputDir(archivePicker.SelectedPath) : extractOut.SelectedPath;
            string sub = Path.Combine(dir, Path.GetFileNameWithoutExtension(archivePicker.SelectedPath));
            await runner.RunAsync(async (ct, prog, _) =>
            {
                await FileToolsService.ExtractArchiveAsync(archivePicker.SelectedPath, sub, prog, ct);
                return sub;
            }, "Extracting archive...");
        });

        var s1 = new StackPanel();
        s1.Children.Add(archivePicker);
        s1.Children.Add(entriesBox);
        s1.Children.Add(extractOut);
        extractBtn.Margin = new Thickness(0, 8, 0, 0);
        s1.Children.Add(extractBtn);
        root.Children.Add(UiFactory.CreateCard("Extract Archive (ZIP, RAR, 7Z, TAR, GZ)", s1));

        // Compress section
        var compPicker = UiFactory.CreateMultiFilePicker("Files to Compress", "All Files|*.*", false);
        var fmtCombo = UiFactory.CreateComboBox(new[] { ".zip", ".tar.gz" }, 0, 140);
        var createBtn = UiFactory.CreatePrimaryButton("Create Archive", "\uF012", async (_, _) =>
        {
            var files = compPicker.Files;
            if (files.Count == 0) return;
            bool tarGz = fmtCombo.SelectedIndex == 1;
            string outPath = AppSettings.Current.SuggestOutputFile(files[0], "_archive", tarGz ? ".tar.gz" : ".zip");
            await runner.RunAsync(async (ct, prog, _) =>
            {
                await FileToolsService.CreateArchiveAsync(files, outPath, tarGz, prog, ct);
                return outPath;
            }, "Creating archive...");
        });

        var s2 = new StackPanel();
        s2.Children.Add(compPicker);
        s2.Children.Add(UiFactory.CreateSettingRow("Archive Format", null, fmtCombo));
        createBtn.Margin = new Thickness(0, 8, 0, 0);
        s2.Children.Add(createBtn);
        root.Children.Add(UiFactory.CreateCard("Create Archive", s2));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 70. Organize Downloads
public sealed class OrganizeDownloadsTool : UserControl
{
    private List<(string Src, string Dst)> _lastMoved = new();

    public OrganizeDownloadsTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var folderPicker = UiFactory.CreateFolderPicker("Folder to Organize", Directory.Exists(dl) ? dl : "");
        var modeCombo = UiFactory.CreateComboBox(new[] { "By File Category (Images, Videos, Docs...)", "By File Extension", "By Download Source Domain (Zone.Identifier)" }, 0, 320);
        var previewBox = UiFactory.CreateCodeBox(readOnly: true, height: 220, wrap: false);
        var banner = UiFactory.CreateStatusBanner();

        void Preview()
        {
            var plan = FileToolsService.PlanOrganizeDownloads(folderPicker.SelectedPath, modeCombo.SelectedIndex);
            previewBox.Text = plan.Count == 0
                ? "No top-level files found to organize."
                : string.Join(Environment.NewLine, plan.Select(p => $"{p.FileName}  ->  {p.TargetFolder}\\"));
            banner.ShowInfo($"{plan.Count} file(s) ready to organize.");
        }

        var prevBtn = UiFactory.CreateSecondaryButton("Preview Plan", "\uE890", (_, _) => Preview());
        var applyBtn = UiFactory.CreatePrimaryButton("Organize Now", "\uE8B7", (_, _) =>
        {
            var plan = FileToolsService.PlanOrganizeDownloads(folderPicker.SelectedPath, modeCombo.SelectedIndex);
            if (plan.Count == 0) return;
            _lastMoved = FileToolsService.ExecuteOrganize(plan);
            banner.ShowSuccess($"Organized {_lastMoved.Count} file(s)!");
            Preview();
        });
        var undoBtn = UiFactory.CreateSecondaryButton("Undo", "\uE7A7", (_, _) =>
        {
            if (_lastMoved.Count == 0) return;
            FileToolsService.UndoOrganize(_lastMoved);
            _lastMoved.Clear();
            banner.ShowInfo("Reverted organized files.");
            Preview();
        });
        applyBtn.Margin = new Thickness(8, 0, 0, 0);
        undoBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(prevBtn); bar.Children.Add(applyBtn); bar.Children.Add(undoBtn);

        var s = new StackPanel();
        s.Children.Add(folderPicker);
        s.Children.Add(UiFactory.CreateSettingRow("Grouping Rule", null, modeCombo));
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(previewBox);
        root.Children.Add(UiFactory.CreateCard("Organize Downloads", s));
        Content = scroll;
    }
}
