using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinToolbox.Core;
using WinToolbox.Services;

namespace WinToolbox.Tools.Video;

// 2. Burn In Subtitles (Font, Size, Outline Thickness, Colors & Live Video Preview)
public sealed class BurnSubtitlesTool : UserControl
{
    public BurnSubtitlesTool()
    {
        var videoPicker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var subPicker = UiFactory.CreateFilePicker("Subtitle File (.srt, .ass, .vtt)", "Subtitles|*.srt;*.ass;*.vtt|All|*.*");

        var systemFonts = Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        int defaultFontIdx = systemFonts.FindIndex(f => f.Equals("Arial", StringComparison.OrdinalIgnoreCase));
        if (defaultFontIdx < 0) defaultFontIdx = systemFonts.FindIndex(f => f.Equals("Segoe UI", StringComparison.OrdinalIgnoreCase));
        if (defaultFontIdx < 0) defaultFontIdx = 0;

        var fontCombo = UiFactory.CreateComboBox(systemFonts, defaultFontIdx, 260);
        var (sizeRow, sizeSlider, _) = UiFactory.CreateSliderRow("Font Size", 12, 72, 28, 1);
        var (outRow, outSlider, _) = UiFactory.CreateSliderRow("Outline Thickness", 0, 8, 2.5, 0.5, "0.0");
        var colorCombo = UiFactory.CreateComboBox(new[] { "White", "Yellow", "Cyan", "Lime", "Orange", "Black" }, 0, 260);
        var outlineColorCombo = UiFactory.CreateComboBox(new[] { "Black", "Dark Gray", "White", "None" }, 0, 260);
        var posCombo = UiFactory.CreateComboBox(new[] { "Bottom", "Middle", "Top" }, 0, 260);
        var boldCheck = UiFactory.CreateCheckBox("Bold text", true);
        var sampleBox = UiFactory.CreateTextBox("Preview subtitle text...", "Sample subtitle — The quick brown fox jumps over the lazy dog.");

        var previewBgImg = new System.Windows.Controls.Image { Stretch = Stretch.UniformToFill, Opacity = 0.85 };
        var previewTextHost = new Grid { IsHitTestVisible = false, Margin = new Thickness(18, 14, 18, 18) };
        var previewStage = new Border
        {
            Height = 320,
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Background = new LinearGradientBrush(Color.FromRgb(18, 24, 38), Color.FromRgb(42, 54, 78), 45)
        };
        var stageGrid = new Grid();
        stageGrid.Children.Add(previewBgImg);
        stageGrid.Children.Add(previewTextHost);
        previewStage.Child = stageGrid;

        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);
        TextBlock sumVal = null!, sumSub = null!;

        Color GetPrimaryWpfColor() => colorCombo.SelectedIndex switch
        {
            1 => Colors.Yellow,
            2 => Colors.Cyan,
            3 => Colors.Lime,
            4 => Colors.Orange,
            5 => Colors.Black,
            _ => Colors.White
        };

        string GetPrimaryAssColor() => colorCombo.SelectedIndex switch
        {
            1 => "&H0000FFFF",
            2 => "&H00FFFF00",
            3 => "&H0000FF00",
            4 => "&H0000A5FF",
            5 => "&H00000000",
            _ => "&H00FFFFFF"
        };

        Color GetOutlineWpfColor() => outlineColorCombo.SelectedIndex switch
        {
            1 => Color.FromRgb(55, 65, 81),
            2 => Colors.White,
            3 => Colors.Transparent,
            _ => Colors.Black
        };

        string GetOutlineAssColor() => outlineColorCombo.SelectedIndex switch
        {
            1 => "&H00514137",
            2 => "&H00FFFFFF",
            3 => "&HFF000000",
            _ => "&H00000000"
        };

        int GetAssAlignment() => posCombo.SelectedIndex switch { 1 => 5, 2 => 8, _ => 2 };

        void UpdatePreview()
        {
            previewTextHost.Children.Clear();
            string fontName = fontCombo.SelectedItem?.ToString() ?? "Arial";
            double fSize = sizeSlider.Value;
            double outline = outlineColorCombo.SelectedIndex == 3 ? 0 : outSlider.Value;
            var weight = boldCheck.IsChecked == true ? FontWeights.Bold : FontWeights.Normal;
            string sample = string.IsNullOrWhiteSpace(sampleBox.Text) ? "Sample subtitle text" : sampleBox.Text;

            var ft = new FormattedText(
                sample, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily(fontName), FontStyles.Normal, weight, FontStretches.Normal),
                fSize, new SolidColorBrush(GetPrimaryWpfColor()), 1.0)
            {
                MaxTextWidth = 640,
                TextAlignment = TextAlignment.Center
            };

            var geo = ft.BuildGeometry(new Point(0, 0));
            var path = new System.Windows.Shapes.Path
            {
                Data = geo,
                Fill = new SolidColorBrush(GetPrimaryWpfColor()),
                Stroke = outline > 0 ? new SolidColorBrush(GetOutlineWpfColor()) : null,
                StrokeThickness = outline * 1.6,
                StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = posCombo.SelectedIndex switch
                {
                    1 => VerticalAlignment.Center,
                    2 => VerticalAlignment.Top,
                    _ => VerticalAlignment.Bottom
                }
            };
            previewTextHost.Children.Add(path);
            if (sumVal != null)
            {
                sumVal.Text = $"{fontName}";
                sumSub.Text = $"{(int)fSize}px  •  Outline {outline:0.0}px  •  {colorCombo.SelectedItem}";
            }
        }

        fontCombo.SelectionChanged += (_, _) => UpdatePreview();
        sizeSlider.ValueChanged += (_, _) => UpdatePreview();
        outSlider.ValueChanged += (_, _) => UpdatePreview();
        colorCombo.SelectionChanged += (_, _) => UpdatePreview();
        outlineColorCombo.SelectionChanged += (_, _) => UpdatePreview();
        posCombo.SelectionChanged += (_, _) => UpdatePreview();
        boldCheck.Click += (_, _) => UpdatePreview();
        sampleBox.TextChanged += (_, _) => UpdatePreview();

        videoPicker.PathChanged += async p =>
        {
            if (!File.Exists(p)) { previewBgImg.Source = null; return; }
            try
            {
                string tmp = Path.Combine(Path.GetTempPath(), $"wtb_subprev_{Guid.NewGuid():N}.jpg");
                await FfmpegService.RunAsync($"-y -ss 1 -i \"{p}\" -frames:v 1 -q:v 4 \"{tmp}\"");
                if (File.Exists(tmp))
                {
                    previewBgImg.Source = await ImageProcessingService.LoadBitmapSourceAsync(tmp);
                    try { File.Delete(tmp); } catch { }
                }
            }
            catch { }
        };

        var runBtn = UiFactory.CreatePrimaryButton("Burn In Subtitles", "\uE8C1", async (_, _) =>
        {
            if (!File.Exists(videoPicker.SelectedPath) || !File.Exists(subPicker.SelectedPath)) return;
            string input = videoPicker.SelectedPath;
            string sub = subPicker.SelectedPath;
            string output = AppSettings.Current.SuggestOutputFile(input, "_subtitled", ".mp4");
            string fontName = fontCombo.SelectedItem?.ToString() ?? "Arial";
            int fontSize = (int)sizeSlider.Value;
            double outline = outlineColorCombo.SelectedIndex == 3 ? 0 : outSlider.Value;
            string primaryAss = GetPrimaryAssColor();
            string outlineAss = GetOutlineAssColor();
            bool bold = boldCheck.IsChecked == true;
            int align = GetAssAlignment();

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                string esc = FfmpegService.EscapeSubtitlePath(sub);
                string style = FfmpegService.BuildSubtitleForceStyle(fontName, fontSize, outline, primaryAss, outlineAss, bold, align);
                string vf = $"subtitles='{esc}':force_style='{style}'";
                await FfmpegService.RunAsync($"-i \"{input}\" -vf \"{vf}\" -c:v libx264 -crf 20 -c:a copy \"{output}\"", info.DurationSeconds, prog, log, ct);
                return output;
            }, "Burning subtitles...");
        });

        var prevStack = new StackPanel();
        prevStack.Children.Add(previewStage);
        sampleBox.Margin = new Thickness(0, 10, 0, 0);
        prevStack.Children.Add(sampleBox);

        var filesStack = new StackPanel();
        filesStack.Children.Add(videoPicker);
        filesStack.Children.Add(subPicker);

        var mainStack = new StackPanel();
        mainStack.Children.Add(UiFactory.CreateCard("Live Subtitle Preview", prevStack, "Updates instantly as you change font, size, color, or outline."));
        mainStack.Children.Add(UiFactory.CreateCard("Video & Subtitle Files", filesStack));
        mainStack.Children.Add(progress);

        var optStack = new StackPanel();
        optStack.Children.Add(UiFactory.CreateLabel("Font Family", true, 12));
        fontCombo.Margin = new Thickness(0, 4, 0, 8); fontCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(fontCombo);
        optStack.Children.Add(sizeRow);
        optStack.Children.Add(outRow);
        optStack.Children.Add(UiFactory.CreateLabel("Text Color", true, 12));
        colorCombo.Margin = new Thickness(0, 4, 0, 8); colorCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(colorCombo);
        optStack.Children.Add(UiFactory.CreateLabel("Outline Color", true, 12));
        outlineColorCombo.Margin = new Thickness(0, 4, 0, 8); outlineColorCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(outlineColorCombo);
        optStack.Children.Add(UiFactory.CreateLabel("Position", true, 12));
        posCombo.Margin = new Thickness(0, 4, 0, 8); posCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(posCombo);
        optStack.Children.Add(boldCheck);

        var optCard = UiFactory.CreateCard("Subtitle Style", optStack);
        var sumCard = UiFactory.CreateSummaryActionCard("Style", "Arial", "28px • Outline 2.5px • White", runBtn, out sumVal, out sumSub);
        UpdatePreview();
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, optCard, sumCard) };
    }
}

// 3. Change Speed
public sealed class ChangeVideoSpeedTool : UserControl
{
    public ChangeVideoSpeedTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var (spdRow, spdSlider, _) = UiFactory.CreateSliderRow("Speed Multiplier", 0.25, 4.0, 1.5, 0.05, "0.00x");
        var keepAudio = UiFactory.CreateCheckBox("Adjust audio pitch/tempo to match speed", true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Apply Speed", "\uEC4A", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            double speed = spdSlider.Value;
            string output = AppSettings.Current.SuggestOutputFile(input, $"_{speed:0.##}x");
            bool audio = keepAudio.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                string pts = (1.0 / speed).ToString("0.####", CultureInfo.InvariantCulture);
                bool hasAudio = info.Streams.Any(x => x.CodecType == "audio");
                string args = audio && hasAudio
                    ? $"-i \"{input}\" -filter:v \"setpts={pts}*PTS\" -filter:a \"{FfmpegService.BuildAtempoFilter(speed)}\" -c:v libx264 -crf 20 \"{output}\""
                    : $"-i \"{input}\" -filter:v \"setpts={pts}*PTS\" -an -c:v libx264 -crf 20 \"{output}\"";
                await FfmpegService.RunAsync(args, info.DurationSeconds / speed, prog, log, ct);
                return output;
            }, "Changing video speed...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(spdRow);
        s.Children.Add(keepAudio);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Change Video Speed", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 4. Extract Frames
public sealed class ExtractFramesTool : UserControl
{
    public ExtractFramesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var modeCombo = UiFactory.CreateComboBox(new[] { "Every N seconds", "Fixed FPS", "Every Frame" }, 0, 200);
        var valBox = UiFactory.CreateTextBox("1", "1");
        var fmtCombo = UiFactory.CreateComboBox(new[] { "PNG", "JPG" }, 0, 120);
        var outFolder = UiFactory.CreateFolderPicker("Output Folder", AppSettings.Current.ResolveOutputDir());
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Extract Frames", "\uE8B9", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            string dir = string.IsNullOrWhiteSpace(outFolder.SelectedPath) ? AppSettings.Current.ResolveOutputDir(input) : outFolder.SelectedPath;
            string subDir = Path.Combine(dir, Path.GetFileNameWithoutExtension(input) + "_frames");
            Directory.CreateDirectory(subDir);
            string ext = fmtCombo.SelectedIndex == 1 ? "jpg" : "png";
            double.TryParse(valBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double val);
            val = Math.Max(0.1, val);
            int modeIdx = modeCombo.SelectedIndex;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                string vf = modeIdx switch
                {
                    0 => $"-vf \"fps=1/{val.ToString("0.###", CultureInfo.InvariantCulture)}\"",
                    1 => $"-vf \"fps={val.ToString("0.###", CultureInfo.InvariantCulture)}\"",
                    _ => ""
                };
                string pattern = Path.Combine(subDir, $"frame_%05d.{ext}");
                await FfmpegService.RunAsync($"-i \"{input}\" {vf} \"{pattern}\"", info.DurationSeconds, prog, log, ct);
                return subDir;
            }, "Extracting frames...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Extraction Mode", null, modeCombo));
        s.Children.Add(UiFactory.CreateSettingRow("Interval / FPS Value", null, valBox));
        s.Children.Add(UiFactory.CreateSettingRow("Image Format", null, fmtCombo));
        s.Children.Add(outFolder);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Extract Frames", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 6. Compress Video
public sealed class CompressVideoTool : UserControl
{
    public CompressVideoTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var codecCombo = UiFactory.CreateComboBox(new[] { "H.264 (Best Compatibility)", "H.265 / HEVC (Smallest Size)" }, 0, 240);
        var (crfRow, crfSlider, _) = UiFactory.CreateSliderRow("Quality (CRF, lower=better)", 18, 36, 26, 1);
        var maxResCombo = UiFactory.CreateComboBox(new[] { "Keep Original", "1080p", "720p", "480p" }, 0, 160);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Compress Video", "\uE73F", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            string output = AppSettings.Current.SuggestOutputFile(input, "_compressed", ".mp4");
            string vcodec = codecCombo.SelectedIndex == 1 ? "libx265" : "libx264";
            int crf = (int)crfSlider.Value;
            int maxH = maxResCombo.SelectedIndex switch { 1 => 1080, 2 => 720, 3 => 480, _ => 0 };

            await runner.RunAsync(async (ct, prog, log) =>
            {
                long before = new FileInfo(input).Length;
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                string vf = maxH > 0 ? $"-vf \"scale=-2:'min({maxH},ih)'\"" : "";
                await FfmpegService.RunAsync($"-i \"{input}\" {vf} -c:v {vcodec} -crf {crf} -preset medium -c:a aac -b:a 128k \"{output}\"", info.DurationSeconds, prog, log, ct);
                long after = new FileInfo(output).Length;
                double saved = before > 0 ? (1.0 - after / (double)before) * 100.0 : 0;
                log($"Size: {before / 1048576.0:0.00} MB -> {after / 1048576.0:0.00} MB ({saved:0.0}% saved)");
                return output;
            }, "Compressing video...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Video Codec", null, codecCombo));
        s.Children.Add(crfRow);
        s.Children.Add(UiFactory.CreateSettingRow("Max Resolution", null, maxResCombo));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Compress Video", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 7. Convert Video
public sealed class ConvertVideoTool : UserControl
{
    public ConvertVideoTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Video Files", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.wmv;*.flv|All|*.*", false);
        var fmtCombo = UiFactory.CreateComboBox(new[] { "mp4", "mkv", "mov", "webm", "avi", "wmv" }, 0, 140);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert Videos", "\uE8AB", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            string ext = fmtCombo.SelectedItem?.ToString() ?? "mp4";

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_converted", "." + ext);
                    string codecs = ext == "webm" ? "-c:v libvpx-vp9 -crf 30 -b:v 0 -c:a libopus" : "-c:v libx264 -crf 20 -c:a aac";
                    await FfmpegService.RunAsync($"-i \"{f}\" {codecs} \"{outPath}\"", null, null, log, ct);
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Converting videos...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Target Format", null, fmtCombo));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Convert Video", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 8. Resize Video
public sealed class ResizeVideoTool : UserControl
{
    public ResizeVideoTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var presetCombo = UiFactory.CreateComboBox(new[] { "1080p (1920×Auto)", "720p (1280×Auto)", "480p (854×Auto)", "4K (3840×Auto)", "Custom Dimensions" }, 0, 220);
        var wBox = UiFactory.CreateTextBox("1920", "1920");
        var hBox = UiFactory.CreateTextBox("-2", "-2");
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        presetCombo.SelectionChanged += (_, _) =>
        {
            (wBox.Text, hBox.Text) = presetCombo.SelectedIndex switch
            {
                0 => ("1920", "-2"),
                1 => ("1280", "-2"),
                2 => ("854", "-2"),
                3 => ("3840", "-2"),
                _ => (wBox.Text, hBox.Text)
            };
        };

        var runBtn = UiFactory.CreatePrimaryButton("Resize Video", "\uE740", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            string output = AppSettings.Current.SuggestOutputFile(input, "_resized");
            string w = wBox.Text.Trim();
            string h = hBox.Text.Trim();

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                await FfmpegService.RunAsync($"-i \"{input}\" -vf \"scale={w}:{h}\" -c:v libx264 -crf 20 -c:a copy \"{output}\"", info.DurationSeconds, prog, log, ct);
                return output;
            }, "Resizing video...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Preset", null, presetCombo));
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Width (-2 = auto)", null, wBox),
            UiFactory.CreateSettingRow("Height (-2 = auto)", null, hBox)));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Resize Video", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 9. Crop & Rotate Video
public sealed class CropRotateVideoTool : UserControl
{
    public CropRotateVideoTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var rotCombo = UiFactory.CreateComboBox(new[] { "No Rotation", "Rotate 90° CW", "Rotate 90° CCW", "Rotate 180°" }, 0, 180);
        var flipH = UiFactory.CreateCheckBox("Flip Horizontal", false);
        var flipV = UiFactory.CreateCheckBox("Flip Vertical", false);
        var aspectCombo = UiFactory.CreateComboBox(new[] { "No Crop", "16:9 Widescreen", "9:16 Vertical", "1:1 Square", "4:3 Classic", "Custom Pixels" }, 0, 180);
        var cx = UiFactory.CreateTextBox("0", "0");
        var cy = UiFactory.CreateTextBox("0", "0");
        var cw = UiFactory.CreateTextBox("1280", "1280");
        var ch = UiFactory.CreateTextBox("720", "720");
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Apply Crop & Rotate", "\uE7A8", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            string output = AppSettings.Current.SuggestOutputFile(input, "_edited");
            int rot = rotCombo.SelectedIndex;
            bool fh = flipH.IsChecked == true, fv = flipV.IsChecked == true;
            int asp = aspectCombo.SelectedIndex;
            string xVal = cx.Text.Trim(), yVal = cy.Text.Trim(), wVal = cw.Text.Trim(), hVal = ch.Text.Trim();

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                var filters = new List<string>();
                if (asp == 1) filters.Add("crop=ih*16/9:ih");
                else if (asp == 2) filters.Add("crop=ih*9/16:ih");
                else if (asp == 3) filters.Add("crop=min(iw\\,ih):min(iw\\,ih)");
                else if (asp == 4) filters.Add("crop=ih*4/3:ih");
                else if (asp == 5) filters.Add($"crop={wVal}:{hVal}:{xVal}:{yVal}");

                if (rot == 1) filters.Add("transpose=1");
                else if (rot == 2) filters.Add("transpose=2");
                else if (rot == 3) filters.Add("transpose=2,transpose=2");
                if (fh) filters.Add("hflip");
                if (fv) filters.Add("vflip");

                string vf = filters.Count > 0 ? $"-vf \"{string.Join(",", filters)}\"" : "";
                await FfmpegService.RunAsync($"-i \"{input}\" {vf} -c:v libx264 -crf 20 -c:a copy \"{output}\"", info.DurationSeconds, prog, log, ct);
                return output;
            }, "Processing video...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Rotation", null, rotCombo));
        s.Children.Add(flipH);
        s.Children.Add(flipV);
        s.Children.Add(UiFactory.CreateSettingRow("Crop Mode", null, aspectCombo));
        s.Children.Add(UiFactory.CreateTwoColumnGrid(UiFactory.CreateSettingRow("Custom X", null, cx), UiFactory.CreateSettingRow("Custom Y", null, cy)));
        s.Children.Add(UiFactory.CreateTwoColumnGrid(UiFactory.CreateSettingRow("Custom W", null, cw), UiFactory.CreateSettingRow("Custom H", null, ch)));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Crop & Rotate Video", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 12. Merge Videos
public sealed class MergeVideosTool : UserControl
{
    public MergeVideosTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Videos to Merge (in order)", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*", true);
        var normalizeCheck = UiFactory.CreateCheckBox("Normalize resolution & codecs (use if clips have different sizes/formats)", false);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Merge Videos", "\uE898", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count < 2) return;
            string output = AppSettings.Current.SuggestOutputFile(files[0], "_merged", ".mp4");
            bool norm = normalizeCheck.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                if (!norm)
                {
                    string listFile = Path.Combine(Path.GetTempPath(), $"wtb_concat_{Guid.NewGuid():N}.txt");
                    await File.WriteAllLinesAsync(listFile, files.Select(f => $"file '{f.Replace("'", "'\\''")}'"), ct);
                    try
                    {
                        await FfmpegService.RunAsync($"-f concat -safe 0 -i \"{listFile}\" -c copy \"{output}\"", null, prog, log, ct);
                    }
                    finally { try { File.Delete(listFile); } catch { } }
                }
                else
                {
                    var inputs = string.Join(" ", files.Select(f => $"-i \"{f}\""));
                    var vFilters = string.Join("", Enumerable.Range(0, files.Count).Select(i =>
                        $"[{i}:v]scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2,setsar=1[v{i}];"));
                    var pairs = string.Join("", Enumerable.Range(0, files.Count).Select(i => $"[v{i}][{i}:a]"));
                    string fc = $"{vFilters}{pairs}concat=n={files.Count}:v=1:a=1[outv][outa]";
                    await FfmpegService.RunAsync($"{inputs} -filter_complex \"{fc}\" -map \"[outv]\" -map \"[outa]\" -c:v libx264 -crf 21 -c:a aac \"{output}\"", null, prog, log, ct);
                }
                return output;
            }, "Merging videos...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(normalizeCheck);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Merge Videos", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 13. Mute Video
public sealed class MuteVideoTool : UserControl
{
    public MuteVideoTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Videos to Mute", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*", false);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Remove Audio Track", "\uE74F", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_muted");
                    await FfmpegService.RunAsync($"-i \"{f}\" -c:v copy -an \"{outPath}\"", null, null, log, ct);
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Removing audio...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Mute Video (Lossless)", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 14. Replace Audio
public sealed class ReplaceAudioTool : UserControl
{
    public ReplaceAudioTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var videoPicker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var audioPicker = UiFactory.CreateFilePicker("Audio File", "Audio|*.mp3;*.wav;*.m4a;*.flac;*.ogg;*.aac|All|*.*");
        var mixCheck = UiFactory.CreateCheckBox("Mix with original video audio (instead of replacing)", false);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Apply Audio to Video", "\uE8D6", async (_, _) =>
        {
            if (!File.Exists(videoPicker.SelectedPath) || !File.Exists(audioPicker.SelectedPath)) return;
            string v = videoPicker.SelectedPath;
            string a = audioPicker.SelectedPath;
            string output = AppSettings.Current.SuggestOutputFile(v, "_newaudio", ".mp4");
            bool mix = mixCheck.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(v, ct);
                string args = mix
                    ? $"-i \"{v}\" -i \"{a}\" -filter_complex \"[0:a][1:a]amix=inputs=2:duration=first[aout]\" -map 0:v -map \"[aout]\" -c:v copy -c:a aac \"{output}\""
                    : $"-i \"{v}\" -i \"{a}\" -map 0:v:0 -map 1:a:0 -c:v copy -c:a aac -shortest \"{output}\"";
                await FfmpegService.RunAsync(args, info.DurationSeconds, prog, log, ct);
                return output;
            }, "Updating video audio...");
        });

        var s = new StackPanel();
        s.Children.Add(videoPicker);
        s.Children.Add(audioPicker);
        s.Children.Add(mixCheck);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Replace or Mix Video Audio", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 15. Video to GIF
public sealed class VideoToGifTool : UserControl
{
    public VideoToGifTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Video File", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var (fpsRow, fpsSlider, _) = UiFactory.CreateSliderRow("GIF FPS", 5, 30, 15, 1);
        var (widthRow, widthSlider, _) = UiFactory.CreateSliderRow("Width (px)", 240, 1080, 480, 40);
        var startBox = UiFactory.CreateTextBox("00:00:00", "00:00:00");
        var durBox = UiFactory.CreateTextBox("5", "5");
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Create High-Quality GIF", "\uEB9F", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            string output = AppSettings.Current.SuggestOutputFile(input, "", ".gif");
            int fps = (int)fpsSlider.Value;
            int w = (int)widthSlider.Value;
            string ss = startBox.Text.Trim();
            string t = durBox.Text.Trim();

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string vf = $"fps={fps},scale={w}:-1:flags=lanczos,split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse";
                await FfmpegService.RunAsync($"-ss {ss} -t {t} -i \"{input}\" -vf \"{vf}\" -loop 0 \"{output}\"", null, prog, log, ct);
                return output;
            }, "Generating GIF...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(fpsRow);
        s.Children.Add(widthRow);
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Start Time", null, startBox),
            UiFactory.CreateSettingRow("Duration (sec)", null, durBox)));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Video to Animated GIF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}
