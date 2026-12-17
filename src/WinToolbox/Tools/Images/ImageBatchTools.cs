using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinToolbox.Core;
using WinToolbox.Services;

namespace WinToolbox.Tools.Images;

// 25. Convert Images (supports HEIC/WebP/RAW/PNG/JPG/BMP/TIFF/GIF/ICO)
public sealed class ConvertImagesTool : UserControl
{
    public ConvertImagesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Images (PNG, JPG, WebP, HEIC, AVIF, BMP, TIFF, RAW)",
            "Images|*.png;*.jpg;*.jpeg;*.webp;*.heic;*.heif;*.avif;*.bmp;*.tif;*.tiff;*.gif;*.ico;*.dng;*.cr2;*.nef|All|*.*", false);
        var fmtCombo = UiFactory.CreateComboBox(new[] { "png", "jpg", "webp", "bmp", "tiff", "gif", "ico" }, 0, 140);
        var (qRow, qSlider, _) = UiFactory.CreateSliderRow("Quality (JPG / WebP)", 10, 100, 90, 1);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert Images", "\uE8AB", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            string fmt = fmtCombo.SelectedItem?.ToString() ?? "png";
            int q = (int)qSlider.Value;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_converted", "." + fmt);
                    await ImageProcessingService.ConvertOrCompressAsync(f, outPath, fmt, q);
                    log($"Converted {Path.GetFileName(f)} -> {Path.GetFileName(outPath)}");
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Converting images...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Output Format", null, fmtCombo));
        s.Children.Add(qRow);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Convert Images", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 26. Compress Images
public sealed class CompressImagesTool : UserControl
{
    public CompressImagesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Images to Compress", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All|*.*", false);
        var fmtCombo = UiFactory.CreateComboBox(new[] { "Keep Original", "jpg", "webp", "png" }, 0, 160);
        var (qRow, qSlider, _) = UiFactory.CreateSliderRow("Quality", 15, 98, 75, 1);
        var quantCheck = UiFactory.CreateCheckBox("Quantize PNG palette (256 colors for massive PNG savings)", true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Compress Images", "\uE73F", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            string mode = fmtCombo.SelectedItem?.ToString() ?? "Keep Original";
            int q = (int)qSlider.Value;
            bool quant = quantCheck.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                long totB = 0, totA = 0;
                for (int i = 0; i < files.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string f = files[i];
                    string ext = mode == "Keep Original" ? Path.GetExtension(f).TrimStart('.') : mode;
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_compressed", "." + ext);
                    var (b, a) = await ImageProcessingService.ConvertOrCompressAsync(f, outPath, ext, q, quant);
                    totB += b; totA += a;
                    double pct = b > 0 ? (1.0 - a / (double)b) * 100.0 : 0;
                    log($"{Path.GetFileName(f)}: {b / 1024.0:0.0} KB -> {a / 1024.0:0.0} KB ({pct:0.0}% saved)");
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                double totPct = totB > 0 ? (1.0 - totA / (double)totB) * 100.0 : 0;
                log($"Total saved: {(totB - totA) / 1024.0:0.0} KB ({totPct:0.0}%)");
                return last;
            }, "Compressing images...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Output Format", null, fmtCombo));
        s.Children.Add(qRow);
        s.Children.Add(quantCheck);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Compress Images", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 27. Resize Images
public sealed class ResizeImagesTool : UserControl
{
    public ResizeImagesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Images to Resize", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.tiff|All|*.*", false);
        var presetCombo = UiFactory.CreateComboBox(new[] { "Custom Pixels", "Percentage (%)", "1920 × 1080", "1280 × 720", "1080 × 1080", "800 × 600" }, 0, 180);
        var wBox = UiFactory.CreateTextBox("1280", "1280");
        var hBox = UiFactory.CreateTextBox("720", "720");
        var pctBox = UiFactory.CreateTextBox("50", "50");
        var keepAspect = UiFactory.CreateCheckBox("Keep aspect ratio (fit within Width × Height)", true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        presetCombo.SelectionChanged += (_, _) =>
        {
            if (presetCombo.SelectedIndex == 2) { wBox.Text = "1920"; hBox.Text = "1080"; }
            else if (presetCombo.SelectedIndex == 3) { wBox.Text = "1280"; hBox.Text = "720"; }
            else if (presetCombo.SelectedIndex == 4) { wBox.Text = "1080"; hBox.Text = "1080"; }
            else if (presetCombo.SelectedIndex == 5) { wBox.Text = "800"; hBox.Text = "600"; }
        };

        var runBtn = UiFactory.CreatePrimaryButton("Resize Images", "\uE740", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            bool byPct = presetCombo.SelectedIndex == 1;
            int.TryParse(wBox.Text, out int w);
            int.TryParse(hBox.Text, out int h);
            double.TryParse(pctBox.Text, out double pct);
            bool aspect = keepAspect.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_resized");
                    int tw = Math.Max(1, w), th = Math.Max(1, h);
                    if (byPct)
                    {
                        using var img = await ImageProcessingService.LoadImageAsync(f);
                        tw = Math.Max(1, (int)Math.Round(img.Width * pct / 100.0));
                        th = Math.Max(1, (int)Math.Round(img.Height * pct / 100.0));
                    }
                    await ImageProcessingService.ResizeAsync(f, outPath, tw, th, aspect);
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Resizing images...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Mode / Preset", null, presetCombo));
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Width (px)", null, wBox),
            UiFactory.CreateSettingRow("Height (px)", null, hBox)));
        s.Children.Add(UiFactory.CreateSettingRow("Percentage (if % mode)", null, pctBox));
        s.Children.Add(keepAspect);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Resize Images", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 28. Rotate Images
public sealed class RotateImagesTool : UserControl
{
    public RotateImagesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Images to Rotate / Flip", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.tiff|All|*.*", false);
        var rotCombo = UiFactory.CreateComboBox(new[] { "90° Clockwise", "90° Counter-Clockwise", "180°", "0° (Flip Only)" }, 0, 200);
        var flipH = UiFactory.CreateCheckBox("Flip Horizontal", false);
        var flipV = UiFactory.CreateCheckBox("Flip Vertical", false);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Rotate / Flip", "\uE7AD", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            float deg = rotCombo.SelectedIndex switch { 0 => 90f, 1 => -90f, 2 => 180f, _ => 0f };
            bool fh = flipH.IsChecked == true, fv = flipV.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_rotated");
                    await ImageProcessingService.RotateFlipAsync(f, outPath, deg, fh, fv);
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Rotating images...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Rotation", null, rotCombo));
        s.Children.Add(flipH);
        s.Children.Add(flipV);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Rotate & Flip Images", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 29. Remove Metadata (EXIF/GPS/IPTC)
public sealed class RemoveMetadataTool : UserControl
{
    public RemoveMetadataTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Images to Inspect & Strip Metadata", "Images|*.jpg;*.jpeg;*.png;*.webp;*.tiff;*.heic|All|*.*", false);
        var metaBox = UiFactory.CreateCodeBox(readOnly: true, height: 220, wrap: true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        picker.FilesChanged += () =>
        {
            var first = picker.Files.FirstOrDefault();
            if (first == null || !File.Exists(first)) { metaBox.Clear(); return; }
            try
            {
                var tags = ImageProcessingService.ReadMetadata(first);
                metaBox.Text = tags.Count == 0
                    ? "No EXIF/IPTC/XMP metadata tags found."
                    : string.Join(Environment.NewLine, tags.Select(t => $"[{t.Directory}] {t.Tag}: {t.Value}"));
            }
            catch (Exception ex) { metaBox.Text = ex.Message; }
        };

        var stripBtn = UiFactory.CreatePrimaryButton("Strip All EXIF / GPS Metadata", "\uE74D", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_clean");
                    await ImageProcessingService.StripMetadataAsync(f, outPath);
                    log($"Stripped metadata: {Path.GetFileName(outPath)}");
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Stripping metadata...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateLabel("Metadata detected in first image:", true, 12));
        metaBox.Margin = new Thickness(0, 4, 0, 8);
        s.Children.Add(metaBox);
        s.Children.Add(stripBtn);
        root.Children.Add(UiFactory.CreateCard("Remove Image Metadata (EXIF / GPS)", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 33. Watermark (Async Proxy Preview + Debounced Sliders = Zero UI Freeze)
public sealed class WatermarkTool : UserControl
{
    private BitmapSource? _proxySrc;
    private BitmapSource? _logoSrc;

    public WatermarkTool()
    {
        var picker = UiFactory.CreateMultiFilePicker("Images to Watermark", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All|*.*", false);
        var textBox = UiFactory.CreateTextBox("© Your Name", "© WebTools");
        var logoPicker = UiFactory.CreateFilePicker("Optional Logo PNG (leave empty for text)", "PNG/Images|*.png;*.jpg;*.webp|All|*.*");
        var posCombo = UiFactory.CreateComboBox(Enum.GetNames<WatermarkPosition>(), 8 /* BottomRight */, 220);
        var colorCombo = UiFactory.CreateComboBox(new[] { "White", "Black", "Red", "Blue", "Yellow" }, 0, 220);
        var (sizeRow, sizeSlider, _) = UiFactory.CreateSliderRow("Font Size", 14, 160, 42, 2);
        var (opRow, opSlider, _) = UiFactory.CreateSliderRow("Opacity", 10, 100, 55, 5, "0%");
        var (rotRow, rotSlider, _) = UiFactory.CreateSliderRow("Rotation (°)", -90, 90, 0, 5, "0°");
        var previewImg = new Image { MaxHeight = 560, Stretch = Stretch.Uniform };
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);
        TextBlock sumVal = null!, sumSub = null!;

        Color GetColor() => colorCombo.SelectedIndex switch
        {
            1 => Colors.Black,
            2 => Colors.Red,
            3 => Colors.DeepSkyBlue,
            4 => Colors.Yellow,
            _ => Colors.White
        };

        void RenderPreview()
        {
            if (_proxySrc == null) return;
            try
            {
                var pos = (WatermarkPosition)Math.Max(0, posCombo.SelectedIndex);
                previewImg.Source = ImageProcessingService.RenderWatermark(
                    _proxySrc, _logoSrc == null ? textBox.Text : null, GetColor(), sizeSlider.Value, _logoSrc, opSlider.Value / 100.0, rotSlider.Value, pos);
            }
            catch { }
        }

        var debounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        debounce.Tick += (_, _) => { debounce.Stop(); RenderPreview(); };
        void SchedulePreview() { debounce.Stop(); debounce.Start(); }

        picker.FilesChanged += async () =>
        {
            var first = picker.Files.FirstOrDefault();
            sumVal.Text = $"{picker.Files.Count} image(s)";
            sumSub.Text = picker.Files.Count > 0 ? "Adjust options and apply to all." : "Select images to watermark.";
            if (first == null || !File.Exists(first)) { _proxySrc = null; previewImg.Source = null; return; }
            try
            {
                using var loaded = await ImageProcessingService.LoadImageAsync(first);
                _proxySrc = await Task.Run(() =>
                {
                    using var px = ImageProcessingService.CreateScaledProxy(loaded, 900);
                    return ImageProcessingService.ImageSharpToBitmapSource(px);
                });
                RenderPreview();
            }
            catch { }
        };

        logoPicker.PathChanged += async p =>
        {
            if (File.Exists(p))
            {
                try { _logoSrc = await ImageProcessingService.LoadBitmapSourceAsync(p); }
                catch { _logoSrc = null; }
            }
            else _logoSrc = null;
            RenderPreview();
        };

        textBox.TextChanged += (_, _) => SchedulePreview();
        posCombo.SelectionChanged += (_, _) => SchedulePreview();
        colorCombo.SelectionChanged += (_, _) => SchedulePreview();
        sizeSlider.ValueChanged += (_, _) => SchedulePreview();
        opSlider.ValueChanged += (_, _) => SchedulePreview();
        rotSlider.ValueChanged += (_, _) => SchedulePreview();

        var applyBtn = UiFactory.CreatePrimaryButton("Apply Watermark to All", "\uE8E5", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            string txt = textBox.Text;
            string logoPath = logoPicker.SelectedPath;
            var col = GetColor();
            double fSize = sizeSlider.Value;
            double op = opSlider.Value / 100.0;
            double rot = rotSlider.Value;
            var pos = (WatermarkPosition)Math.Max(0, posCombo.SelectedIndex);

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                BitmapSource? logo = File.Exists(logoPath) ? await ImageProcessingService.LoadBitmapSourceAsync(logoPath) : null;
                for (int i = 0; i < files.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_watermarked", ".png");
                    var src = await ImageProcessingService.LoadBitmapSourceAsync(f);
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        var res = ImageProcessingService.RenderWatermark(src, logo == null ? txt : null, col, fSize, logo, op, rot, pos);
                        ImageProcessingService.SaveBitmapSourceToPng(res, outPath);
                    });
                    log($"Watermarked {Path.GetFileName(f)}");
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Applying watermark...");
        });

        var prevInset = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Child = previewImg };
        prevInset.SetResourceReference(Border.BackgroundProperty, "AppCardInsetBrush");

        var mainStack = new StackPanel();
        mainStack.Children.Add(UiFactory.CreateCard("Live Preview", prevInset));
        mainStack.Children.Add(UiFactory.CreateCard("Images", picker));
        mainStack.Children.Add(progress);

        var optStack = new StackPanel();
        optStack.Children.Add(UiFactory.CreateLabel("Watermark Text", true, 12));
        textBox.Margin = new Thickness(0, 4, 0, 8);
        optStack.Children.Add(textBox);
        optStack.Children.Add(logoPicker);
        optStack.Children.Add(UiFactory.CreateLabel("Position", true, 12));
        posCombo.Margin = new Thickness(0, 4, 0, 8); posCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(posCombo);
        optStack.Children.Add(UiFactory.CreateLabel("Text Color", true, 12));
        colorCombo.Margin = new Thickness(0, 4, 0, 8); colorCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(colorCombo);
        optStack.Children.Add(sizeRow);
        optStack.Children.Add(opRow);
        optStack.Children.Add(rotRow);

        var optCard = UiFactory.CreateCard("Watermark Options", optStack);
        var sumCard = UiFactory.CreateSummaryActionCard("Batch", "0 image(s)", "Select images to watermark.", applyBtn, out sumVal, out sumSub);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, optCard, sumCard) };
    }
}
