using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using SixLabors.ImageSharp.PixelFormats;
using WinToolbox.Core;
using WinToolbox.Services;
using WinToolbox.Windows;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Image = System.Windows.Controls.Image;
using Path = System.IO.Path;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace WinToolbox.Tools.Images;

// 21. Screenshot (New!) — Full Screen, Region, Delayed, and Scrolling Screenshot
public sealed class ScreenshotTool : UserControl
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    private BitmapSource? _captured;

    public ScreenshotTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var modeCombo = UiFactory.CreateComboBox(new[] { "Select Region", "Full Virtual Screen", "Scrolling Screenshot (Auto-Scroll & Stitch)" }, 0, 290);
        var delayCombo = UiFactory.CreateComboBox(new[] { "No Delay", "3 seconds", "5 seconds", "10 seconds" }, 0, 140);
        var (scrollsRow, scrollsSlider, _) = UiFactory.CreateSliderRow("Max Scrolls (Scrolling mode)", 2, 20, 6, 1);
        var previewImg = new Image { MaxHeight = 360, Stretch = Stretch.Uniform };
        var banner = UiFactory.CreateStatusBanner();

        var captureBtn = UiFactory.CreatePrimaryButton("Capture Screenshot", "\uE722", async (_, _) =>
        {
            int delaySec = delayCombo.SelectedIndex switch { 1 => 3, 2 => 5, 3 => 10, _ => 0 };
            int mode = modeCombo.SelectedIndex;
            var hostWin = Window.GetWindow(this);

            if (delaySec > 0)
            {
                banner.ShowInfo($"Capturing in {delaySec} seconds...");
                await Task.Delay(delaySec * 1000);
            }

            if (mode == 1) // Full Virtual Screen
            {
                hostWin?.Hide();
                await Task.Delay(180);
                try
                {
                    int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77);
                    int vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
                    using var bmp = new Bitmap(vw, vh, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(vx, vy, 0, 0, new System.Drawing.Size(vw, vh));
                    _captured = BitmapToSource(bmp);
                    previewImg.Source = _captured;
                    Clipboard.SetImage(_captured);
                    banner.ShowSuccess($"Captured {vw}×{vh} and copied to clipboard!");
                }
                finally { hostWin?.Show(); }
            }
            else if (mode == 0) // Region
            {
                hostWin?.Hide();
                await Task.Delay(150);
                try
                {
                    var rect = RegionCaptureWindow.CaptureRegion(null);
                    if (rect.HasValue)
                    {
                        using var bmp = new Bitmap(rect.Value.Width, rect.Value.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(rect.Value.X, rect.Value.Y, 0, 0, rect.Value.Size);
                        _captured = BitmapToSource(bmp);
                        previewImg.Source = _captured;
                        Clipboard.SetImage(_captured);
                        banner.ShowSuccess($"Captured {rect.Value.Width}×{rect.Value.Height} and copied to clipboard!");
                    }
                }
                finally { hostWin?.Show(); }
            }
            else // Scrolling Screenshot
            {
                hostWin?.Hide();
                await Task.Delay(150);
                var frames = new List<Bitmap>();
                try
                {
                    var rect = RegionCaptureWindow.CaptureRegion(null);
                    if (rect.HasValue)
                    {
                        int maxScrolls = (int)scrollsSlider.Value;
                        for (int i = 0; i < maxScrolls; i++)
                        {
                            var bmp = new Bitmap(rect.Value.Width, rect.Value.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(rect.Value.X, rect.Value.Y, 0, 0, rect.Value.Size);
                            frames.Add(bmp);
                            if (i < maxScrolls - 1)
                            {
                                WindowsNativeService.SendMouseWheel(-5);
                                await Task.Delay(320);
                            }
                        }
                        using var stitched = ImageProcessingService.StitchScrollingFrames(frames);
                        _captured = BitmapToSource(stitched);
                        previewImg.Source = _captured;
                        Clipboard.SetImage(_captured);
                        banner.ShowSuccess($"Stitched {frames.Count} frames ({stitched.Width}×{stitched.Height}) & copied to clipboard!");
                    }
                }
                finally
                {
                    foreach (var f in frames) f.Dispose();
                    hostWin?.Show();
                }
            }
        });

        var copyBtn = UiFactory.CreateSecondaryButton("Copy PNG", "\uE8C8", (_, _) =>
        {
            if (_captured != null) { Clipboard.SetImage(_captured); banner.ShowSuccess("Copied to clipboard."); }
        });
        var saveBtn = UiFactory.CreateSecondaryButton("Save PNG...", "\uE74E", (_, _) =>
        {
            if (_captured == null) return;
            var dlg = new SaveFileDialog { Filter = "PNG Image|*.png", FileName = $"Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png" };
            if (dlg.ShowDialog() == true)
            {
                ImageProcessingService.SaveBitmapSourceToPng(_captured, dlg.FileName);
                banner.ShowSuccess($"Saved to {dlg.FileName}");
            }
        });
        copyBtn.Margin = new Thickness(8, 0, 0, 0);
        saveBtn.Margin = new Thickness(8, 0, 0, 0);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        btnRow.Children.Add(captureBtn);
        btnRow.Children.Add(copyBtn);
        btnRow.Children.Add(saveBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Capture Mode", null, modeCombo));
        s.Children.Add(UiFactory.CreateSettingRow("Timer Delay", null, delayCombo));
        s.Children.Add(scrollsRow);
        s.Children.Add(btnRow);
        s.Children.Add(banner);
        s.Children.Add(new Border { CornerRadius = new CornerRadius(6), Child = previewImg });
        root.Children.Add(UiFactory.CreateCard("Screenshot & Scrolling Capture", s));
        Content = scroll;
    }

    private static BitmapSource BitmapToSource(Bitmap bmp)
    {
        IntPtr hBmp = bmp.GetHbitmap();
        try
        {
            var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bs.Freeze();
            return bs;
        }
        finally
        {
            DeleteObject(hBmp);
        }
    }
}

// 22. Blur Faces (Native WinRT FaceDetector + Blur/Pixelate/Black)
public sealed class BlurFacesTool : UserControl
{
    private readonly List<(Rect PxRect, bool Active)> _faces = new();

    public BlurFacesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Photo", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All|*.*");
        var styleCombo = UiFactory.CreateComboBox(new[] { "Gaussian Blur", "Pixelate", "Solid Black" }, 0, 160);
        var (strRow, strSlider, _) = UiFactory.CreateSliderRow("Strength", 6, 40, 20, 2);
        var overlayCanvas = new Canvas { Background = Brushes.Transparent, ClipToBounds = true };
        var imgView = new Image { MaxHeight = 560, Stretch = Stretch.Uniform };
        var stageGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        stageGrid.Children.Add(imgView);
        stageGrid.Children.Add(overlayCanvas);
        var banner = UiFactory.CreateStatusBanner();
        int imgW = 1, imgH = 1;

        void RedrawBoxes()
        {
            overlayCanvas.Children.Clear();
            if (imgView.ActualWidth <= 0 || imgW <= 0) return;
            double sx = imgView.ActualWidth / imgW;
            double sy = imgView.ActualHeight / imgH;

            for (int i = 0; i < _faces.Count; i++)
            {
                var (r, active) = _faces[i];
                var box = new Border
                {
                    Width = r.Width * sx,
                    Height = r.Height * sy,
                    BorderBrush = active ? Brushes.LimeGreen : Brushes.Gray,
                    BorderThickness = new Thickness(2),
                    Background = active ? new SolidColorBrush(Color.FromArgb(45, 0, 200, 80)) : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Tag = i
                };
                box.MouseLeftButtonDown += (_, e) =>
                {
                    int idx = (int)box.Tag;
                    _faces[idx] = (_faces[idx].PxRect, !_faces[idx].Active);
                    RedrawBoxes();
                    e.Handled = true;
                };
                Canvas.SetLeft(box, r.X * sx);
                Canvas.SetTop(box, r.Y * sy);
                overlayCanvas.Children.Add(box);
            }
        }

        imgView.SizeChanged += (_, _) => RedrawBoxes();

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            try
            {
                banner.ShowInfo("Loading image & detecting faces...");
                var bmp = await ImageProcessingService.LoadBitmapSourceAsync(p);
                imgW = bmp.PixelWidth; imgH = bmp.PixelHeight;
                imgView.Source = bmp;
                _faces.Clear();
                var detected = await Task.Run(() => WinRtVisionService.DetectFacesAsync(p));
                foreach (var f in detected) _faces.Add((f, true));
                RedrawBoxes();
                banner.ShowSuccess($"Detected {detected.Count} face(s). Click any box to toggle.");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        };

        var applyBtn = UiFactory.CreatePrimaryButton("Blur Selected Faces & Save", "\uE74E", async (_, _) =>
        {
            string input = picker.SelectedPath;
            if (!File.Exists(input)) return;
            var activeRects = _faces.Where(f => f.Active).Select(f => f.PxRect).ToList();
            if (activeRects.Count == 0) { banner.ShowWarning("No faces selected."); return; }
            banner.ShowInfo("Applying blur...");
            var style = (RedactionStyle)styleCombo.SelectedIndex;
            int str = (int)strSlider.Value;
            string outPath = AppSettings.Current.SuggestOutputFile(input, "_faces_blurred", ".png");
            await ImageProcessingService.ApplyRedactionsAsync(input, outPath, activeRects, style, str);
            imgView.Source = await ImageProcessingService.LoadBitmapSourceAsync(outPath);
            _faces.Clear();
            RedrawBoxes();
            banner.ShowSuccess($"Saved to {outPath}");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Effect Style", null, styleCombo));
        s.Children.Add(strRow);
        s.Children.Add(applyBtn);
        s.Children.Add(banner);
        s.Children.Add(stageGrid);

        root.Children.Add(UiFactory.CreateCard("Blur Faces (Offline Windows AI)", s));
        Content = scroll;
    }
}

// 23. Beautify Screenshot
public sealed class BeautifyScreenshotTool : UserControl
{
    private BitmapSource? _source;
    private BitmapSource? _rendered;

    public BeautifyScreenshotTool()
    {
        var picker = UiFactory.CreateFilePicker("Screenshot Image", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All|*.*");
        var pasteBtn = UiFactory.CreateSecondaryButton("Paste", "\uE77F");
        var gradCombo = UiFactory.CreateComboBox(new[]
        {
            "Ocean Blue", "Sunset Peach", "Midnight Purple", "Mint Emerald", "Warm Gold", "Slate Dark", "Pure White", "Soft Gray"
        }, 0, 220);
        var frameCombo = UiFactory.CreateComboBox(new[] { "No Window Frame", "macOS Dots", "Windows 11 Titlebar" }, 2, 220);
        var (padRow, padSlider, _) = UiFactory.CreateSliderRow("Padding", 16, 160, 64, 4);
        var (radRow, radSlider, _) = UiFactory.CreateSliderRow("Radius", 0, 36, 14, 2);
        var (shdRow, shdSlider, _) = UiFactory.CreateSliderRow("Shadow", 0, 60, 28, 2);
        var previewImg = new Image { MaxHeight = 560, Stretch = Stretch.Uniform };
        var banner = UiFactory.CreateStatusBanner();

        TextBlock sumVal = null!, sumSub = null!;

        System.Windows.Media.Brush GetBg() => gradCombo.SelectedIndex switch
        {
            0 => new LinearGradientBrush(Color.FromRgb(0, 120, 212), Color.FromRgb(0, 183, 195), 45),
            1 => new LinearGradientBrush(Color.FromRgb(255, 110, 127), Color.FromRgb(255, 180, 110), 45),
            2 => new LinearGradientBrush(Color.FromRgb(75, 45, 150), Color.FromRgb(180, 70, 170), 45),
            3 => new LinearGradientBrush(Color.FromRgb(16, 150, 110), Color.FromRgb(70, 210, 170), 45),
            4 => new LinearGradientBrush(Color.FromRgb(240, 170, 40), Color.FromRgb(255, 220, 120), 45),
            5 => new LinearGradientBrush(Color.FromRgb(30, 34, 45), Color.FromRgb(60, 68, 86), 45),
            6 => Brushes.White,
            _ => new SolidColorBrush(Color.FromRgb(238, 240, 244))
        };

        void Render()
        {
            if (_source == null) return;
            _rendered = ImageProcessingService.RenderBeautifiedScreenshot(_source, GetBg(), padSlider.Value, radSlider.Value, shdSlider.Value, frameCombo.SelectedIndex);
            previewImg.Source = _rendered;
            sumVal.Text = $"{_rendered.PixelWidth} × {_rendered.PixelHeight}";
            sumSub.Text = "Ready to copy or save PNG";
        }

        picker.PathChanged += async p => { if (File.Exists(p)) { _source = await ImageProcessingService.LoadBitmapSourceAsync(p); Render(); } };
        pasteBtn.Click += (_, _) =>
        {
            if (Clipboard.ContainsImage()) { _source = Clipboard.GetImage(); Render(); }
            else banner.ShowWarning("No image in clipboard.");
        };

        var debounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
        debounce.Tick += (_, _) => { debounce.Stop(); Render(); };
        void ScheduleRender() { debounce.Stop(); debounce.Start(); }

        gradCombo.SelectionChanged += (_, _) => Render();
        frameCombo.SelectionChanged += (_, _) => Render();
        padSlider.ValueChanged += (_, _) => ScheduleRender();
        radSlider.ValueChanged += (_, _) => ScheduleRender();
        shdSlider.ValueChanged += (_, _) => ScheduleRender();

        var copyBtn = UiFactory.CreateSecondaryButton("Copy PNG", "\uE8C8", (_, _) =>
        {
            if (_rendered != null) { Clipboard.SetImage(_rendered); banner.ShowSuccess("Copied to clipboard!"); }
        });
        var saveBtn = UiFactory.CreatePrimaryButton("Beautify & Save", "\uE74E", (_, _) =>
        {
            if (_rendered == null) return;
            var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = $"Beautified_{DateTime.Now:yyyyMMdd_HHmmss}.png" };
            if (dlg.ShowDialog() == true) { ImageProcessingService.SaveBitmapSourceToPng(_rendered, dlg.FileName); banner.ShowSuccess($"Saved to {dlg.FileName}"); }
        });

        var mainStack = new StackPanel();
        var prevInset = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Child = previewImg };
        prevInset.SetResourceReference(Border.BackgroundProperty, "AppCardInsetBrush");
        mainStack.Children.Add(UiFactory.CreateCard("Preview", prevInset));

        var fileBar = new DockPanel();
        pasteBtn.Margin = new Thickness(8, 0, 0, 0);
        copyBtn.Margin = new Thickness(6, 0, 0, 0);
        var actStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
        actStack.Children.Add(pasteBtn); actStack.Children.Add(copyBtn);
        DockPanel.SetDock(actStack, Dock.Right);
        fileBar.Children.Add(actStack);
        fileBar.Children.Add(picker);
        mainStack.Children.Add(UiFactory.CreateCard("Files", fileBar));
        mainStack.Children.Add(banner);

        var optStack = new StackPanel();
        optStack.Children.Add(UiFactory.CreateLabel("Background", true, 12));
        gradCombo.Margin = new Thickness(0, 4, 0, 10); gradCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(gradCombo);
        optStack.Children.Add(UiFactory.CreateLabel("Window Frame", true, 12));
        frameCombo.Margin = new Thickness(0, 4, 0, 10); frameCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(frameCombo);
        optStack.Children.Add(padRow);
        optStack.Children.Add(radRow);
        optStack.Children.Add(shdRow);
        var optCard = UiFactory.CreateCard("Options", optStack, "Saved at full resolution.");

        var sumCard = UiFactory.CreateSummaryActionCard("Framed", "Ready", "Drop a screenshot or paste", saveBtn, out sumVal, out sumSub);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, optCard, sumCard) };
    }
}

// 24. Remove Background (AI Cutout + Smart Auto Matting + Pick Color, Async Proxy)
public sealed class RemoveBackgroundTool : UserControl
{
    private SixLabors.ImageSharp.Image<Rgba32>? _orig;
    private SixLabors.ImageSharp.Image<Rgba32>? _proxy;
    private SixLabors.ImageSharp.Image<Rgba32>? _proxyResult;

    public RemoveBackgroundTool()
    {
        var picker = UiFactory.CreateFilePicker("Image File", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All|*.*");
        var modeCombo = UiFactory.CreateComboBox(new[]
        {
            "AI Subject Cutout (Recommended — 4.7 MB)",
            "Smart Auto Matting (Instant)",
            "Pick Color (Click Image)",
            "Global Color Match"
        }, ImageProcessingService.IsBgAiModelDownloaded() ? 0 : 1, 260);
        var (tolRow, tolSlider, _) = UiFactory.CreateSliderRow("Tolerance", 5, 90, 32, 1);
        var (featRow, featSlider, _) = UiFactory.CreateSliderRow("Edge Feather", 0, 5, 2, 1);
        var aiModelBtn = UiFactory.CreateSecondaryButton("Download AI Model (4.7 MB)", "\uE896");
        aiModelBtn.Visibility = ImageProcessingService.IsBgAiModelDownloaded() ? Visibility.Collapsed : Visibility.Visible;
        var beforeImg = new Image { MaxHeight = 520, Stretch = Stretch.Uniform, Cursor = Cursors.Cross };
        var previewImg = new Image { MaxHeight = 520, Stretch = Stretch.Uniform, Cursor = Cursors.Cross };
        var banner = UiFactory.CreateStatusBanner();
        var opts = new BgRemoveOptions();
        TextBlock sumVal = null!, sumSub = null!;
        bool busy = false;
        bool rerunPending = false;

        async Task ProcessPreviewAsync()
        {
            if (_proxy == null) return;
            if (busy) { rerunPending = true; return; }
            busy = true;
            rerunPending = false;

            int mode = modeCombo.SelectedIndex;
            int feather = (int)featSlider.Value;
            var proxySnap = _proxy;

            try
            {
                if (mode == 0)
                {
                    if (!ImageProcessingService.IsBgAiModelDownloaded())
                    {
                        banner.ShowInfo("Downloading 4.7 MB offline AI cutout model...");
                        await ImageProcessingService.DownloadBgAiModelAsync();
                        aiModelBtn.Visibility = Visibility.Collapsed;
                    }
                    var (resImg, bs) = await Task.Run(() =>
                    {
                        var r = ImageProcessingService.RemoveBackgroundAi(proxySnap, ImageProcessingService.BgAiModelPath, feather);
                        return (r, ImageProcessingService.ImageSharpToBitmapSource(r));
                    });
                    _proxyResult?.Dispose();
                    _proxyResult = resImg;
                    previewImg.Source = bs;
                }
                else
                {
                    opts.PickColorMode = mode >= 2;
                    opts.ContiguousOnly = mode == 2;
                    opts.Tolerance = tolSlider.Value;
                    opts.Feather = feather;
                    var optSnap = new BgRemoveOptions
                    {
                        PickColorMode = opts.PickColorMode, ContiguousOnly = opts.ContiguousOnly,
                        TargetR = opts.TargetR, TargetG = opts.TargetG, TargetB = opts.TargetB,
                        SeedX = (int)(opts.SeedX * ((double)proxySnap.Width / Math.Max(1, _orig?.Width ?? 1))),
                        SeedY = (int)(opts.SeedY * ((double)proxySnap.Height / Math.Max(1, _orig?.Height ?? 1))),
                        Tolerance = opts.Tolerance, Feather = opts.Feather
                    };

                    var (resImg, bs) = await Task.Run(() =>
                    {
                        var r = ImageProcessingService.RemoveBackground(proxySnap, optSnap);
                        return (r, ImageProcessingService.ImageSharpToBitmapSource(r));
                    });
                    _proxyResult?.Dispose();
                    _proxyResult = resImg;
                    previewImg.Source = bs;
                }

                if (_orig != null)
                {
                    sumVal.Text = "1 of 1";
                    sumSub.Text = $"{_orig.Width} × {_orig.Height} transparent PNG";
                }
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
            finally
            {
                busy = false;
                if (rerunPending)
                {
                    rerunPending = false;
                    _ = ProcessPreviewAsync();
                }
            }
        }

        var debounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        debounce.Tick += async (_, _) => { debounce.Stop(); await ProcessPreviewAsync(); };

        aiModelBtn.Click += async (_, _) =>
        {
            try
            {
                banner.ShowInfo("Downloading AI cutout model (4.7 MB)...");
                await ImageProcessingService.DownloadBgAiModelAsync();
                aiModelBtn.Visibility = Visibility.Collapsed;
                modeCombo.SelectedIndex = 0;
                banner.ShowSuccess("AI Subject Cutout model ready offline!");
                await ProcessPreviewAsync();
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        };

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            banner.ShowInfo("Loading image...");
            _orig?.Dispose(); _proxy?.Dispose();
            var loaded = await ImageProcessingService.LoadImageAsync(p);
            var (px, beforeBs) = await Task.Run(() =>
            {
                var prx = ImageProcessingService.CreateScaledProxy(loaded, 750);
                return (prx, ImageProcessingService.ImageSharpToBitmapSource(prx));
            });
            _orig = loaded;
            _proxy = px;
            beforeImg.Source = beforeBs;
            await ProcessPreviewAsync();
            banner.ShowSuccess("Background removed. Adjust sliders or click either image in 'Pick Color' mode.");
        };

        async void PickFromImage(Image targetImg, MouseButtonEventArgs e)
        {
            if (_orig == null || targetImg.ActualWidth <= 0) return;
            var pt = e.GetPosition(targetImg);
            int px = Math.Clamp((int)(pt.X / targetImg.ActualWidth * _orig.Width), 0, _orig.Width - 1);
            int py = Math.Clamp((int)(pt.Y / targetImg.ActualHeight * _orig.Height), 0, _orig.Height - 1);
            var c = _orig[px, py];
            opts.SeedX = px; opts.SeedY = py;
            opts.TargetR = c.R; opts.TargetG = c.G; opts.TargetB = c.B;
            if (modeCombo.SelectedIndex < 2) modeCombo.SelectedIndex = 2;
            await ProcessPreviewAsync();
        }
        beforeImg.MouseLeftButtonDown += (_, e) => PickFromImage(beforeImg, e);
        previewImg.MouseLeftButtonDown += (_, e) => PickFromImage(previewImg, e);

        modeCombo.SelectionChanged += (_, _) => { debounce.Stop(); debounce.Start(); };
        tolSlider.ValueChanged += (_, _) => { debounce.Stop(); debounce.Start(); };
        featSlider.ValueChanged += (_, _) => { debounce.Stop(); debounce.Start(); };

        var saveBtn = UiFactory.CreatePrimaryButton("Save PNG", "\uE74E", async (_, _) =>
        {
            if (_orig == null) return;
            banner.ShowInfo("Exporting full-resolution transparent PNG...");
            string outPath = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_nobg", ".png");
            var origSnap = _orig;
            int mode = modeCombo.SelectedIndex;
            int feather = (int)featSlider.Value;
            SixLabors.ImageSharp.Image<Rgba32> fullRes;
            if (mode == 0 && ImageProcessingService.IsBgAiModelDownloaded())
            {
                fullRes = await Task.Run(() => ImageProcessingService.RemoveBackgroundAi(origSnap, ImageProcessingService.BgAiModelPath, feather));
            }
            else
            {
                var optSnap = new BgRemoveOptions
                {
                    PickColorMode = mode >= 2, ContiguousOnly = mode == 2,
                    TargetR = opts.TargetR, TargetG = opts.TargetG, TargetB = opts.TargetB,
                    SeedX = opts.SeedX, SeedY = opts.SeedY, Tolerance = tolSlider.Value, Feather = feather
                };
                fullRes = await Task.Run(() => ImageProcessingService.RemoveBackground(origSnap, optSnap));
            }
            using (fullRes)
                await ImageProcessingService.SaveImageAsync(fullRes, outPath, "png");
            banner.ShowSuccess($"Saved full-res PNG to {outPath}");
        });

        var checker = new Border { CornerRadius = new CornerRadius(8), Background = CreateCheckerBrush(), Child = previewImg };
        var sideBySide = UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateCard("Before", beforeImg),
            UiFactory.CreateCard("After", checker, "Transparent PNG"));

        var mainStack = new StackPanel();
        mainStack.Children.Add(sideBySide);
        mainStack.Children.Add(UiFactory.CreateCard("Files", picker));
        mainStack.Children.Add(banner);

        var optStack = new StackPanel();
        optStack.Children.Add(UiFactory.CreateLabel("Method", true, 12));
        modeCombo.Margin = new Thickness(0, 4, 0, 8); modeCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(modeCombo);
        aiModelBtn.Margin = new Thickness(0, 0, 0, 8);
        optStack.Children.Add(aiModelBtn);
        optStack.Children.Add(tolRow);
        optStack.Children.Add(featRow);
        var optCard = UiFactory.CreateCard("Options", optStack, "AI Cutout works best on portraits & products; Smart Auto is instant.");

        var sumCard = UiFactory.CreateSummaryActionCard("Cutouts", "0 of 1", "Ready when you are", saveBtn, out sumVal, out sumSub);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, optCard, sumCard) };
    }

    private static DrawingBrush CreateCheckerBrush()
    {
        var g = new DrawingGroup();
        g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(220, 220, 220)), null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        g.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        g.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(8, 8, 8, 8))));
        return new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute };
    }
}

// 30. Color Picker
public sealed class ColorPickerTool : UserControl
{
    public ColorPickerTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var swatch = new Border { Width = 80, Height = 80, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Background = new SolidColorBrush(Color.FromRgb(0, 103, 192)) };
        swatch.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");

        var (rGrid, rSlider, _) = UiFactory.CreateSliderRow("Red (R)", 0, 255, 0, 1);
        var (gGrid, gSlider, _) = UiFactory.CreateSliderRow("Green (G)", 0, 255, 103, 1);
        var (bGrid, bSlider, _) = UiFactory.CreateSliderRow("Blue (B)", 0, 255, 192, 1);

        var hexBox = UiFactory.CreateTextBox("", "#0067C0", true);
        var rgbBox = UiFactory.CreateTextBox("", "rgb(0, 103, 192)", true);
        var hslBox = UiFactory.CreateTextBox("", "", true);
        var cmykBox = UiFactory.CreateTextBox("", "", true);
        var contrastLabel = UiFactory.CreateLabel("", false, 13);

        void UpdateFromSliders()
        {
            byte r = (byte)rSlider.Value, g = (byte)gSlider.Value, b = (byte)bSlider.Value;
            swatch.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
            hexBox.Text = $"#{r:X2}{g:X2}{b:X2}";
            rgbBox.Text = $"rgb({r}, {g}, {b})";

            double rd = r / 255.0, gd = g / 255.0, bd = b / 255.0;
            double max = Math.Max(rd, Math.Max(gd, bd)), min = Math.Min(rd, Math.Min(gd, bd));
            double l = (max + min) / 2, h = 0, s = 0;
            if (max != min)
            {
                double d = max - min;
                s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
                if (max == rd) h = (gd - bd) / d + (gd < bd ? 6 : 0);
                else if (max == gd) h = (bd - rd) / d + 2;
                else h = (rd - gd) / d + 4;
                h *= 60;
            }
            hslBox.Text = $"hsl({h:0}, {s * 100:0}%, {l * 100:0}%)";

            double k = 1 - max;
            double c = k < 1 ? (1 - rd - k) / (1 - k) : 0;
            double m = k < 1 ? (1 - gd - k) / (1 - k) : 0;
            double y = k < 1 ? (1 - bd - k) / (1 - k) : 0;
            cmykBox.Text = $"cmyk({c * 100:0}%, {m * 100:0}%, {y * 100:0}%, {k * 100:0}%)";

            double relLum = 0.2126 * Linear(rd) + 0.7152 * Linear(gd) + 0.0722 * Linear(bd);
            double onWhite = (1.0 + 0.05) / (relLum + 0.05);
            double onBlack = (relLum + 0.05) / 0.05;
            contrastLabel.Text = $"WCAG Contrast — vs White: {onWhite:0.00}:1 ({(onWhite >= 4.5 ? "AA Pass" : "Fail")})   |   vs Black: {onBlack:0.00}:1 ({(onBlack >= 4.5 ? "AA Pass" : "Fail")})";
        }

        static double Linear(double c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

        rSlider.ValueChanged += (_, _) => UpdateFromSliders();
        gSlider.ValueChanged += (_, _) => UpdateFromSliders();
        bSlider.ValueChanged += (_, _) => UpdateFromSliders();
        UpdateFromSliders();

        var pickScreenBtn = UiFactory.CreatePrimaryButton("Pick Color from Screen", "\uEF3C", (_, _) =>
        {
            var picked = ColorPickerOverlayWindow.PickScreenColor(Window.GetWindow(this));
            if (picked.HasValue)
            {
                rSlider.Value = picked.Value.R;
                gSlider.Value = picked.Value.G;
                bSlider.Value = picked.Value.B;
            }
        });

        UIElement MakeCopyRow(string lbl, TextBox box)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = UiFactory.CreateLabel(lbl, true); l.VerticalAlignment = VerticalAlignment.Center;
            var b = UiFactory.CreateSecondaryButton("Copy", "\uE8C8", (_, _) => Clipboard.SetText(box.Text));
            b.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(l, 0); Grid.SetColumn(box, 1); Grid.SetColumn(b, 2);
            g.Children.Add(l); g.Children.Add(box); g.Children.Add(b);
            return g;
        }

        var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        topRow.Children.Add(swatch);
        var btnWrap = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        btnWrap.Children.Add(pickScreenBtn);
        contrastLabel.Margin = new Thickness(0, 8, 0, 0);
        btnWrap.Children.Add(contrastLabel);
        topRow.Children.Add(btnWrap);

        var s = new StackPanel();
        s.Children.Add(topRow);
        s.Children.Add(rGrid);
        s.Children.Add(gGrid);
        s.Children.Add(bGrid);
        s.Children.Add(MakeCopyRow("HEX", hexBox));
        s.Children.Add(MakeCopyRow("RGB", rgbBox));
        s.Children.Add(MakeCopyRow("HSL", hslBox));
        s.Children.Add(MakeCopyRow("CMYK", cmykBox));

        root.Children.Add(UiFactory.CreateCard("Screen Color Picker & Converter", s));
        Content = scroll;
    }
}

// 31. Redact Image
public sealed class RedactImageTool : UserControl
{
    private readonly List<Rect> _rects = new();
    private Point _dragStart;
    private bool _dragging;
    private int _imgW = 1, _imgH = 1;

    public RedactImageTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Image", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All|*.*");
        var styleCombo = UiFactory.CreateComboBox(new[] { "Blur", "Pixelate", "Solid Black" }, 0, 150);
        var (strRow, strSlider, _) = UiFactory.CreateSliderRow("Strength", 6, 40, 20, 2);
        var overlayCanvas = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Cross, ClipToBounds = true };
        var imgView = new Image { MaxHeight = 560, Stretch = Stretch.Uniform };
        var stageGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        stageGrid.Children.Add(imgView);
        stageGrid.Children.Add(overlayCanvas);
        var banner = UiFactory.CreateStatusBanner();

        void Redraw()
        {
            overlayCanvas.Children.Clear();
            if (imgView.ActualWidth <= 0 || _imgW <= 0) return;
            double sx = imgView.ActualWidth / _imgW, sy = imgView.ActualHeight / _imgH;
            foreach (var r in _rects)
            {
                var box = new Rectangle
                {
                    Width = r.Width * sx,
                    Height = r.Height * sy,
                    Stroke = Brushes.Red,
                    StrokeThickness = 2,
                    Fill = new SolidColorBrush(Color.FromArgb(65, 255, 0, 0))
                };
                Canvas.SetLeft(box, r.X * sx);
                Canvas.SetTop(box, r.Y * sy);
                overlayCanvas.Children.Add(box);
            }
        }

        imgView.SizeChanged += (_, _) => Redraw();

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            var bmp = await ImageProcessingService.LoadBitmapSourceAsync(p);
            _imgW = bmp.PixelWidth; _imgH = bmp.PixelHeight;
            imgView.Source = bmp;
            _rects.Clear();
            Redraw();
        };

        overlayCanvas.MouseLeftButtonDown += (_, e) =>
        {
            if (imgView.Source == null) return;
            _dragStart = e.GetPosition(imgView);
            _dragging = true;
            overlayCanvas.CaptureMouse();
        };

        overlayCanvas.MouseLeftButtonUp += (_, e) =>
        {
            if (!_dragging) return;
            _dragging = false;
            overlayCanvas.ReleaseMouseCapture();
            var end = e.GetPosition(imgView);
            double sx = _imgW / Math.Max(1, imgView.ActualWidth);
            double sy = _imgH / Math.Max(1, imgView.ActualHeight);
            var r = new Rect(
                Math.Min(_dragStart.X, end.X) * sx,
                Math.Min(_dragStart.Y, end.Y) * sy,
                Math.Abs(end.X - _dragStart.X) * sx,
                Math.Abs(end.Y - _dragStart.Y) * sy);
            if (r.Width >= 4 && r.Height >= 4) _rects.Add(r);
            Redraw();
        };

        var undoBtn = UiFactory.CreateSecondaryButton("Undo", "\uE7A7", (_, _) => { if (_rects.Count > 0) { _rects.RemoveAt(_rects.Count - 1); Redraw(); } });
        var applyBtn = UiFactory.CreatePrimaryButton("Apply Redaction & Save", "\uE74E", async (_, _) =>
        {
            string input = picker.SelectedPath;
            if (!File.Exists(input) || _rects.Count == 0) return;
            string outPath = AppSettings.Current.SuggestOutputFile(input, "_redacted", ".png");
            await ImageProcessingService.ApplyRedactionsAsync(input, outPath, _rects, (RedactionStyle)styleCombo.SelectedIndex, (int)strSlider.Value);
            imgView.Source = await ImageProcessingService.LoadBitmapSourceAsync(outPath);
            _rects.Clear();
            Redraw();
            banner.ShowSuccess($"Saved redacted image to {outPath}");
        });
        applyBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(undoBtn);
        bar.Children.Add(applyBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Redaction Style", "Drag rectangles directly on the image below.", styleCombo));
        s.Children.Add(strRow);
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(stageGrid);

        root.Children.Add(UiFactory.CreateCard("Redact Sensitive Parts of Image", s));
        Content = scroll;
    }
}

// 32. Annotate Screenshot
public sealed class AnnotateScreenshotTool : UserControl
{
    private enum DrawTool { Arrow, Rect, Ellipse, Freehand, StepBadge }
    private sealed record DrawItem(DrawTool Tool, Point A, Point B, Color Color, double Thickness, List<Point>? Points, int StepNum);

    private readonly List<DrawItem> _items = new();
    private List<Point>? _curFreehand;
    private Point _start;
    private bool _drawing;
    private int _stepCounter = 1;
    private BitmapSource? _baseBmp;

    public AnnotateScreenshotTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Screenshot / Image", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All|*.*");
        var toolCombo = UiFactory.CreateComboBox(new[] { "Arrow", "Rectangle", "Ellipse", "Freehand Pen", "Numbered Step (1, 2, 3)" }, 0, 210);
        var colorCombo = UiFactory.CreateComboBox(new[] { "Red", "Yellow", "Blue", "Green", "White", "Black" }, 0, 120);
        var (thickRow, thickSlider, _) = UiFactory.CreateSliderRow("Stroke Width", 2, 12, 4, 1);

        var overlayCanvas = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Cross, ClipToBounds = true };
        var imgView = new Image { MaxHeight = 560, Stretch = Stretch.Uniform };
        var stageGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        stageGrid.Children.Add(imgView);
        stageGrid.Children.Add(overlayCanvas);
        var banner = UiFactory.CreateStatusBanner();

        Color CurColor() => colorCombo.SelectedIndex switch
        {
            1 => Colors.Gold, 2 => Colors.DodgerBlue, 3 => Colors.LimeGreen, 4 => Colors.White, 5 => Colors.Black, _ => Colors.Red
        };

        void Redraw()
        {
            overlayCanvas.Children.Clear();
            foreach (var item in _items) RenderShapeOnCanvas(overlayCanvas, item);
        }

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            _baseBmp = await ImageProcessingService.LoadBitmapSourceAsync(p);
            imgView.Source = _baseBmp;
            _items.Clear();
            _stepCounter = 1;
            Redraw();
        };

        var pasteBtn = UiFactory.CreateSecondaryButton("Paste Image", "\uE77F", (_, _) =>
        {
            if (Clipboard.ContainsImage())
            {
                _baseBmp = Clipboard.GetImage();
                imgView.Source = _baseBmp;
                _items.Clear();
                _stepCounter = 1;
                Redraw();
            }
        });

        overlayCanvas.MouseLeftButtonDown += (_, e) =>
        {
            if (_baseBmp == null) return;
            _start = e.GetPosition(overlayCanvas);
            var tool = (DrawTool)toolCombo.SelectedIndex;
            if (tool == DrawTool.StepBadge)
            {
                _items.Add(new DrawItem(tool, _start, _start, CurColor(), thickSlider.Value, null, _stepCounter++));
                Redraw();
                return;
            }
            _drawing = true;
            if (tool == DrawTool.Freehand) _curFreehand = new List<Point> { _start };
            overlayCanvas.CaptureMouse();
        };

        overlayCanvas.MouseMove += (_, e) =>
        {
            if (!_drawing || _curFreehand == null) return;
            _curFreehand.Add(e.GetPosition(overlayCanvas));
        };

        overlayCanvas.MouseLeftButtonUp += (_, e) =>
        {
            if (!_drawing) return;
            _drawing = false;
            overlayCanvas.ReleaseMouseCapture();
            var end = e.GetPosition(overlayCanvas);
            var tool = (DrawTool)toolCombo.SelectedIndex;
            _items.Add(new DrawItem(tool, _start, end, CurColor(), thickSlider.Value, _curFreehand, 0));
            _curFreehand = null;
            Redraw();
        };

        BitmapSource RenderFullRes()
        {
            double sx = _baseBmp!.PixelWidth / Math.Max(1, imgView.ActualWidth);
            double sy = _baseBmp.PixelHeight / Math.Max(1, imgView.ActualHeight);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(_baseBmp, new Rect(0, 0, _baseBmp.PixelWidth, _baseBmp.PixelHeight));
                foreach (var it in _items)
                {
                    var brush = new SolidColorBrush(it.Color);
                    var pen = new System.Windows.Media.Pen(brush, it.Thickness * sx);
                    var p1 = new Point(it.A.X * sx, it.A.Y * sy);
                    var p2 = new Point(it.B.X * sx, it.B.Y * sy);

                    if (it.Tool == DrawTool.Rect)
                        dc.DrawRectangle(null, pen, new Rect(p1, p2));
                    else if (it.Tool == DrawTool.Ellipse)
                        dc.DrawEllipse(null, pen, new Point((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2), Math.Abs(p2.X - p1.X) / 2, Math.Abs(p2.Y - p1.Y) / 2);
                    else if (it.Tool == DrawTool.Arrow)
                    {
                        dc.DrawLine(pen, p1, p2);
                        double angle = Math.Atan2(p2.Y - p1.Y, p2.X - p1.X);
                        double head = 14 * sx;
                        dc.DrawLine(pen, p2, new Point(p2.X - head * Math.Cos(angle - 0.45), p2.Y - head * Math.Sin(angle - 0.45)));
                        dc.DrawLine(pen, p2, new Point(p2.X - head * Math.Cos(angle + 0.45), p2.Y - head * Math.Sin(angle + 0.45)));
                    }
                    else if (it.Tool == DrawTool.Freehand && it.Points != null && it.Points.Count > 1)
                    {
                        for (int i = 1; i < it.Points.Count; i++)
                            dc.DrawLine(pen, new Point(it.Points[i - 1].X * sx, it.Points[i - 1].Y * sy), new Point(it.Points[i].X * sx, it.Points[i].Y * sy));
                    }
                    else if (it.Tool == DrawTool.StepBadge)
                    {
                        double rad = 14 * sx;
                        dc.DrawEllipse(brush, new System.Windows.Media.Pen(Brushes.White, 2 * sx), p1, rad, rad);
                        var ft = new FormattedText(it.StepNum.ToString(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                            new Typeface("Segoe UI"), 14 * sx, Brushes.White, 1.0);
                        dc.DrawText(ft, new Point(p1.X - ft.Width / 2, p1.Y - ft.Height / 2));
                    }
                }
            }
            var rtb = new RenderTargetBitmap(_baseBmp.PixelWidth, _baseBmp.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        var undoBtn = UiFactory.CreateSecondaryButton("Undo", "\uE7A7", (_, _) => { if (_items.Count > 0) { _items.RemoveAt(_items.Count - 1); Redraw(); } });
        var copyBtn = UiFactory.CreateSecondaryButton("Copy PNG", "\uE8C8", (_, _) =>
        {
            if (_baseBmp == null) return;
            Clipboard.SetImage(RenderFullRes());
            banner.ShowSuccess("Annotated image copied to clipboard!");
        });
        var saveBtn = UiFactory.CreatePrimaryButton("Save PNG...", "\uE74E", (_, _) =>
        {
            if (_baseBmp == null) return;
            var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = $"Annotated_{DateTime.Now:yyyyMMdd_HHmmss}.png" };
            if (dlg.ShowDialog() == true)
            {
                ImageProcessingService.SaveBitmapSourceToPng(RenderFullRes(), dlg.FileName);
                banner.ShowSuccess($"Saved to {dlg.FileName}");
            }
        });

        undoBtn.Margin = new Thickness(6, 0, 0, 0);
        copyBtn.Margin = new Thickness(6, 0, 0, 0);
        saveBtn.Margin = new Thickness(6, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(pasteBtn);
        bar.Children.Add(undoBtn);
        bar.Children.Add(copyBtn);
        bar.Children.Add(saveBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Annotation Tool", null, toolCombo),
            UiFactory.CreateSettingRow("Color", null, colorCombo)));
        s.Children.Add(thickRow);
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(stageGrid);

        root.Children.Add(UiFactory.CreateCard("Annotate Screenshot", s));
        Content = scroll;
    }

    private static void RenderShapeOnCanvas(Canvas canvas, DrawItem it)
    {
        var brush = new SolidColorBrush(it.Color);
        if (it.Tool == DrawTool.Rect)
        {
            var r = new Rectangle { Width = Math.Abs(it.B.X - it.A.X), Height = Math.Abs(it.B.Y - it.A.Y), Stroke = brush, StrokeThickness = it.Thickness };
            Canvas.SetLeft(r, Math.Min(it.A.X, it.B.X)); Canvas.SetTop(r, Math.Min(it.A.Y, it.B.Y));
            canvas.Children.Add(r);
        }
        else if (it.Tool == DrawTool.Ellipse)
        {
            var el = new Ellipse { Width = Math.Abs(it.B.X - it.A.X), Height = Math.Abs(it.B.Y - it.A.Y), Stroke = brush, StrokeThickness = it.Thickness };
            Canvas.SetLeft(el, Math.Min(it.A.X, it.B.X)); Canvas.SetTop(el, Math.Min(it.A.Y, it.B.Y));
            canvas.Children.Add(el);
        }
        else if (it.Tool == DrawTool.Arrow)
        {
            canvas.Children.Add(new Line { X1 = it.A.X, Y1 = it.A.Y, X2 = it.B.X, Y2 = it.B.Y, Stroke = brush, StrokeThickness = it.Thickness });
            double a = Math.Atan2(it.B.Y - it.A.Y, it.B.X - it.A.X);
            canvas.Children.Add(new Line { X1 = it.B.X, Y1 = it.B.Y, X2 = it.B.X - 14 * Math.Cos(a - 0.45), Y2 = it.B.Y - 14 * Math.Sin(a - 0.45), Stroke = brush, StrokeThickness = it.Thickness });
            canvas.Children.Add(new Line { X1 = it.B.X, Y1 = it.B.Y, X2 = it.B.X - 14 * Math.Cos(a + 0.45), Y2 = it.B.Y - 14 * Math.Sin(a + 0.45), Stroke = brush, StrokeThickness = it.Thickness });
        }
        else if (it.Tool == DrawTool.Freehand && it.Points != null)
        {
            var pl = new Polyline { Stroke = brush, StrokeThickness = it.Thickness };
            foreach (var p in it.Points) pl.Points.Add(p);
            canvas.Children.Add(pl);
        }
        else if (it.Tool == DrawTool.StepBadge)
        {
            var bd = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = brush, BorderBrush = Brushes.White, BorderThickness = new Thickness(1.5),
                Child = new TextBlock { Text = it.StepNum.ToString(), Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            Canvas.SetLeft(bd, it.A.X - 13); Canvas.SetTop(bd, it.A.Y - 13);
            canvas.Children.Add(bd);
        }
    }
}
