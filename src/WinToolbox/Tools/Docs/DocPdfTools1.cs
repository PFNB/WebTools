using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using WinToolbox.Core;
using WinToolbox.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Image = System.Windows.Controls.Image;
using Path = System.IO.Path;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace WinToolbox.Tools.Docs;

// 34. Scan Document (WIA Scanner + Photo-to-Scan Enhancer -> PDF)
public sealed class ScanDocumentTool : UserControl
{
    public ScanDocumentTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Document Photos / Scans (or use WIA Scanner below)", "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.webp|All|*.*", true);
        var filterCombo = UiFactory.CreateComboBox(new[] { "Crisp B&W Document", "Magic Contrast Color", "Grayscale", "Original" }, 0, 210);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);
        var banner = UiFactory.CreateStatusBanner();

        var wiaBtn = UiFactory.CreateSecondaryButton("Scan from WIA Scanner...", "\uE8F3", (_, _) =>
        {
            try
            {
                var dlgType = Type.GetTypeFromProgID("WIA.CommonDialog");
                if (dlgType == null) { banner.ShowWarning("Windows Image Acquisition (WIA) is not available."); return; }
                dynamic dlg = Activator.CreateInstance(dlgType)!;
                dynamic? imgFile = dlg.ShowAcquireImage();
                if (imgFile != null)
                {
                    string tmp = Path.Combine(Path.GetTempPath(), $"wtb_scan_{Guid.NewGuid():N}.png");
                    imgFile.SaveFile(tmp);
                    picker.AddFiles(new[] { tmp });
                    banner.ShowSuccess("Page scanned from WIA scanner!");
                }
            }
            catch (Exception ex) { banner.ShowWarning($"Scanner: {ex.Message}"); }
        });

        var savePdfBtn = UiFactory.CreatePrimaryButton("Enhance & Save as PDF", "\uE8A5", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            int mode = filterCombo.SelectedIndex;
            string outPdf = AppSettings.Current.SuggestOutputFile(files[0], "_scanned", ".pdf");

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var tempImgs = new List<string>();
                try
                {
                    for (int i = 0; i < files.Count; i++)
                    {
                        using var img = await ImageProcessingService.LoadImageAsync(files[i]);
                        if (mode == 0) // Crisp B&W
                            img.Mutate(c => c.Grayscale().Contrast(1.55f).Brightness(1.08f));
                        else if (mode == 1) // Magic Color
                            img.Mutate(c => c.Contrast(1.35f).Saturate(1.2f).Brightness(1.05f));
                        else if (mode == 2)
                            img.Mutate(c => c.Grayscale());

                        string t = Path.Combine(Path.GetTempPath(), $"wtb_scn_{Guid.NewGuid():N}.png");
                        await img.SaveAsPngAsync(t, ct);
                        tempImgs.Add(t);
                        prog.Report((i + 1) * 70.0 / files.Count);
                    }
                    await PdfService.ImagesToPdfAsync(tempImgs, outPdf, "A4", 16);
                    prog.Report(100);
                    return outPdf;
                }
                finally
                {
                    foreach (var t in tempImgs) try { File.Delete(t); } catch { }
                }
            }, "Creating scanned PDF...");
        });

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        bar.Children.Add(savePdfBtn);
        wiaBtn.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(wiaBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Enhancement Filter", null, filterCombo));
        s.Children.Add(bar);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Scan Document to PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 35. Redact PDF
public sealed class RedactPdfTool : UserControl
{
    private readonly Dictionary<int, List<NormRect>> _redactions = new();
    private int _pageIdx;
    private int _pageCount;
    private Point _start;
    private bool _dragging;

    public RedactPdfTool()
    {
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var pageLabel = UiFactory.CreateLabel("Page 0 / 0", true);
        var overlayCanvas = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Cross, ClipToBounds = true };
        var imgView = new Image { Stretch = Stretch.None };
        var stageGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        stageGrid.Children.Add(imgView);
        stageGrid.Children.Add(overlayCanvas);
        var zoomViewer = new ZoomablePreviewControl(stageGrid, 560, 760);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);
        var listBox = UiFactory.CreateLabel("Drag over anything on the page to black it out.", true, 12);
        TextBlock sumVal = null!, sumSub = null!;

        void UpdateCounter()
        {
            int total = _redactions.Values.Sum(l => l.Count);
            sumVal.Text = total.ToString();
            sumSub.Text = total == 0 ? "Drag on the page to black out an area." : $"{total} redaction box(es) across {_redactions.Count} page(s).";
            listBox.Text = total == 0
                ? "Drag over anything on the page to black it out."
                : string.Join(Environment.NewLine, _redactions.Select(kv => $"Page {kv.Key + 1}: {kv.Value.Count} box(es)"));
        }

        async Task LoadPage(bool fit = false)
        {
            if (!File.Exists(picker.SelectedPath) || _pageCount == 0) return;
            var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(picker.SelectedPath, _pageIdx, 200);
            var bi = WinRtVisionService.BytesToBitmapImage(png);
            imgView.Source = bi;
            pageLabel.Text = $"Page {_pageIdx + 1} / {_pageCount}";
            if (fit) zoomViewer.FitToViewport(bi.PixelWidth, bi.PixelHeight);
            RedrawBoxes();
        }

        void RedrawBoxes()
        {
            overlayCanvas.Children.Clear();
            if (!_redactions.TryGetValue(_pageIdx, out var list) || imgView.ActualWidth <= 0) return;
            foreach (var r in list)
            {
                var rect = new Rectangle
                {
                    Width = r.W * imgView.ActualWidth,
                    Height = r.H * imgView.ActualHeight,
                    Fill = Brushes.Black,
                    Stroke = Brushes.Red,
                    StrokeThickness = 1.5
                };
                Canvas.SetLeft(rect, r.X * imgView.ActualWidth);
                Canvas.SetTop(rect, r.Y * imgView.ActualHeight);
                overlayCanvas.Children.Add(rect);
            }
        }

        imgView.SizeChanged += (_, _) => RedrawBoxes();

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            _redactions.Clear();
            _pageIdx = 0;
            _pageCount = await WinRtVisionService.GetPdfPageCountAsync(p);
            UpdateCounter();
            await LoadPage(fit: true);
        };

        overlayCanvas.MouseLeftButtonDown += (_, e) =>
        {
            if (_pageCount == 0) return;
            _start = e.GetPosition(imgView);
            _dragging = true;
            overlayCanvas.CaptureMouse();
        };

        overlayCanvas.MouseLeftButtonUp += (_, e) =>
        {
            if (!_dragging) return;
            _dragging = false;
            overlayCanvas.ReleaseMouseCapture();
            var end = e.GetPosition(imgView);
            double w = Math.Max(1, imgView.ActualWidth), h = Math.Max(1, imgView.ActualHeight);
            double x = Math.Clamp(Math.Min(_start.X, end.X) / w, 0, 1);
            double y = Math.Clamp(Math.Min(_start.Y, end.Y) / h, 0, 1);
            double rw = Math.Abs(end.X - _start.X) / w;
            double rh = Math.Abs(end.Y - _start.Y) / h;
            if (rw > 0.01 && rh > 0.01)
            {
                if (!_redactions.TryGetValue(_pageIdx, out var list)) _redactions[_pageIdx] = list = new();
                list.Add(new NormRect(x, y, rw, rh));
                RedrawBoxes();
                UpdateCounter();
            }
        };

        var prevBtn = UiFactory.CreateSecondaryButton("Prev", "\uE76B", async (_, _) => { if (_pageIdx > 0) { _pageIdx--; await LoadPage(); } });
        var nextBtn = UiFactory.CreateSecondaryButton("Next", "\uE76C", async (_, _) => { if (_pageIdx + 1 < _pageCount) { _pageIdx++; await LoadPage(); } });
        var undoBtn = UiFactory.CreateSecondaryButton("Undo Box", "\uE7A7", (_, _) =>
        {
            if (_redactions.TryGetValue(_pageIdx, out var l) && l.Count > 0) { l.RemoveAt(l.Count - 1); RedrawBoxes(); UpdateCounter(); }
        });
        var applyBtn = UiFactory.CreatePrimaryButton("Export Redacted PDF", "\uE74E", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath) || _redactions.Count == 0) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_redacted", ".pdf");
            await runner.RunAsync(async (_, prog, _) =>
            {
                await PdfService.RedactPdfAsync(picker.SelectedPath, outPdf, _redactions, prog);
                return outPdf;
            }, "Burning redactions into PDF...");
        });

        nextBtn.Margin = new Thickness(6, 0, 0, 0);
        undoBtn.Margin = new Thickness(6, 0, 0, 0);
        pageLabel.Margin = new Thickness(12, 0, 0, 0);
        pageLabel.VerticalAlignment = VerticalAlignment.Center;

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8) };
        bar.Children.Add(prevBtn); bar.Children.Add(nextBtn); bar.Children.Add(undoBtn); bar.Children.Add(pageLabel);

        var docStack = new StackPanel();
        docStack.Children.Add(picker);
        docStack.Children.Add(bar);
        docStack.Children.Add(zoomViewer);

        var mainStack = new StackPanel();
        mainStack.Children.Add(UiFactory.CreateCard("Document Viewer", docStack));
        mainStack.Children.Add(progress);

        var sideCard = UiFactory.CreateCard("Redactions", listBox, "Pages are permanently rasterized.");
        var sumCard = UiFactory.CreateSummaryActionCard("Redactions", "0", "Drag on the page to black out an area.", applyBtn, out sumVal, out sumSub);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, sideCard, sumCard) };
    }
}

// 36. Fill & Flatten Forms
public sealed class FillFormsPdfTool : UserControl
{
    public FillFormsPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF Form File", "PDF|*.pdf");
        var fieldsPanel = new StackPanel();
        var flattenCheck = UiFactory.CreateCheckBox("Flatten form fields (lock values permanently into PDF)", true);
        var banner = UiFactory.CreateStatusBanner();
        var inputs = new Dictionary<string, Control>();

        picker.PathChanged += p =>
        {
            fieldsPanel.Children.Clear();
            inputs.Clear();
            if (!File.Exists(p)) return;
            try
            {
                var fields = PdfService.ReadFormFields(p);
                if (fields.Count == 0) { banner.ShowWarning("No AcroForm fields detected in this PDF."); return; }
                banner.ShowSuccess($"Loaded {fields.Count} form field(s).");
                foreach (var f in fields)
                {
                    if (f.Type == "CheckBox")
                    {
                        var cb = UiFactory.CreateCheckBox(f.Name, f.Value.Equals("true", StringComparison.OrdinalIgnoreCase));
                        inputs[f.Name] = cb;
                        fieldsPanel.Children.Add(cb);
                    }
                    else
                    {
                        var tb = UiFactory.CreateTextBox("", f.Value);
                        inputs[f.Name] = tb;
                        fieldsPanel.Children.Add(UiFactory.CreateSettingRow(f.Name, f.Type, tb));
                    }
                }
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        };

        var saveBtn = UiFactory.CreatePrimaryButton("Save Filled PDF", "\uE74E", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            var values = new Dictionary<string, string>();
            foreach (var kv in inputs)
            {
                values[kv.Key] = kv.Value is CheckBox cb ? (cb.IsChecked == true ? "true" : "false")
                    : kv.Value is TextBox tb ? tb.Text : "";
            }
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, flattenCheck.IsChecked == true ? "_flattened" : "_filled");
            PdfService.FillAndFlattenForms(picker.SelectedPath, outPdf, values, flattenCheck.IsChecked == true);
            banner.ShowSuccess($"Saved to {outPdf}");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(banner);
        s.Children.Add(fieldsPanel);
        s.Children.Add(flattenCheck);
        saveBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(saveBtn);
        root.Children.Add(UiFactory.CreateCard("Fill & Flatten PDF Forms", s));
        Content = scroll;
    }
}

// 37. Make PDF Searchable (OCR)
public sealed class MakePdfSearchableTool : UserControl
{
    public MakePdfSearchableTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Scanned PDF File", "PDF|*.pdf");
        var langs = WinRtVisionService.GetAvailableOcrLanguages();
        var langCombo = UiFactory.CreateComboBox(langs.Select(l => $"{l.DisplayName} [{l.Tag}]"), 0, 260);
        var (dpiRow, dpiSlider, _) = UiFactory.CreateSliderRow("OCR Render DPI", 150, 300, 200, 25);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Run OCR & Make Searchable", "\uE8A5", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string? tag = langs.Count > 0 && langCombo.SelectedIndex >= 0 ? langs[langCombo.SelectedIndex].Tag : null;
            double dpi = dpiSlider.Value;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_searchable");

            await runner.RunAsync(async (ct, prog, _) =>
            {
                await PdfService.MakeSearchablePdfAsync(picker.SelectedPath, outPdf, tag, dpi, prog, ct);
                return outPdf;
            }, "Running Windows OCR on PDF pages...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("OCR Language", null, langCombo));
        s.Children.Add(dpiRow);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Make PDF Searchable (Offline OCR)", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 38. PDF to Word
public sealed class PdfToWordTool : UserControl
{
    public PdfToWordTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var previewBox = UiFactory.CreateCodeBox(readOnly: true, height: 220, wrap: true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert PDF to Word (.docx)", "\uE8A5", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string outDocx = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "", ".docx");
            await runner.RunAsync(async (_, prog, _) =>
            {
                string preview = await Task.Run(() => PdfService.PdfToWord(picker.SelectedPath, outDocx));
                await Dispatcher.InvokeAsync(() => previewBox.Text = preview);
                prog.Report(100);
                return outDocx;
            }, "Converting PDF to Word...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        runBtn.Margin = new Thickness(0, 6, 0, 8);
        s.Children.Add(runBtn);
        s.Children.Add(previewBox);
        root.Children.Add(UiFactory.CreateCard("PDF to Word (.docx)", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 39. Sign PDF (Zoomable Viewer + Placement Guide + Draw/Type Pad)
public sealed class SignPdfTool : UserControl
{
    private readonly List<List<Point>> _strokes = new();
    private List<Point>? _curStroke;
    private int _pageIdx;
    private int _pageCount;
    private double _normX = 0.60, _normY = 0.78;

    public SignPdfTool()
    {
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var sigCanvas = new Canvas { Width = 280, Height = 105, Background = Brushes.White, Cursor = Cursors.Pen };
        var sigBorder = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = sigCanvas, HorizontalAlignment = HorizontalAlignment.Stretch };
        sigBorder.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
        var typedBox = UiFactory.CreateTextBox("Or type signature name...", "");
        var pageLabel = UiFactory.CreateLabel("Page 0 / 0", true);
        var pdfPreview = new Image { Stretch = Stretch.None, Cursor = Cursors.Hand };
        var markerCanvas = new Canvas { IsHitTestVisible = false };
        var stageGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        stageGrid.Children.Add(pdfPreview);
        stageGrid.Children.Add(markerCanvas);
        var zoomViewer = new ZoomablePreviewControl(stageGrid, 560, 760);
        var banner = UiFactory.CreateStatusBanner();
        TextBlock sumVal = null!, sumSub = null!;

        void RedrawMarker()
        {
            markerCanvas.Children.Clear();
            if (pdfPreview.ActualWidth <= 0 || _pageCount == 0) return;
            var box = new Border
            {
                Width = pdfPreview.ActualWidth * 0.25,
                Height = pdfPreview.ActualHeight * 0.08,
                BorderBrush = Brushes.DodgerBlue,
                BorderThickness = new Thickness(2),
                Background = new SolidColorBrush(Color.FromArgb(40, 30, 144, 255)),
                CornerRadius = new CornerRadius(4),
                Child = new TextBlock { Text = "Signature", Foreground = Brushes.DodgerBlue, FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            Canvas.SetLeft(box, _normX * pdfPreview.ActualWidth);
            Canvas.SetTop(box, _normY * pdfPreview.ActualHeight);
            markerCanvas.Children.Add(box);
        }

        pdfPreview.SizeChanged += (_, _) => RedrawMarker();

        sigCanvas.MouseLeftButtonDown += (_, e) => { _curStroke = new List<Point> { e.GetPosition(sigCanvas) }; _strokes.Add(_curStroke); sigCanvas.CaptureMouse(); };
        sigCanvas.MouseMove += (_, e) =>
        {
            if (_curStroke == null) return;
            var pt = e.GetPosition(sigCanvas);
            var prev = _curStroke[^1];
            _curStroke.Add(pt);
            sigCanvas.Children.Add(new Line { X1 = prev.X, Y1 = prev.Y, X2 = pt.X, Y2 = pt.Y, Stroke = Brushes.MidnightBlue, StrokeThickness = 2.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        };
        sigCanvas.MouseLeftButtonUp += (_, _) => { _curStroke = null; sigCanvas.ReleaseMouseCapture(); };

        async Task LoadPage(bool fit = false)
        {
            if (!File.Exists(picker.SelectedPath) || _pageCount == 0) return;
            var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(picker.SelectedPath, _pageIdx, 200);
            var bi = WinRtVisionService.BytesToBitmapImage(png);
            pdfPreview.Source = bi;
            pageLabel.Text = $"Page {_pageIdx + 1} / {_pageCount} (Click PDF to position signature)";
            if (fit) zoomViewer.FitToViewport(bi.PixelWidth, bi.PixelHeight);
            RedrawMarker();
        }

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            _pageIdx = 0;
            _pageCount = await WinRtVisionService.GetPdfPageCountAsync(p);
            sumVal.Text = $"Page 1 / {_pageCount}";
            sumSub.Text = "Click anywhere on the PDF to place your signature.";
            await LoadPage(fit: true);
        };

        pdfPreview.MouseLeftButtonDown += (_, e) =>
        {
            if (pdfPreview.ActualWidth <= 0) return;
            var pt = e.GetPosition(pdfPreview);
            _normX = Math.Clamp(pt.X / pdfPreview.ActualWidth - 0.125, 0, 0.75);
            _normY = Math.Clamp(pt.Y / pdfPreview.ActualHeight - 0.04, 0, 0.92);
            RedrawMarker();
            banner.ShowInfo($"Signature placement set at ({_normX:P0}, {_normY:P0}) on Page {_pageIdx + 1}.");
        };

        var clearSigBtn = UiFactory.CreateSecondaryButton("Clear Pad", "\uE74D", (_, _) => { _strokes.Clear(); sigCanvas.Children.Clear(); });
        var prevBtn = UiFactory.CreateSecondaryButton("Prev", "\uE76B", async (_, _) => { if (_pageIdx > 0) { _pageIdx--; sumVal.Text = $"Page {_pageIdx + 1} / {_pageCount}"; await LoadPage(); } });
        var nextBtn = UiFactory.CreateSecondaryButton("Next", "\uE76C", async (_, _) => { if (_pageIdx + 1 < _pageCount) { _pageIdx++; sumVal.Text = $"Page {_pageIdx + 1} / {_pageCount}"; await LoadPage(); } });

        var signBtn = UiFactory.CreatePrimaryButton("Sign & Save PDF", "\uE74E", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (!string.IsNullOrWhiteSpace(typedBox.Text))
                {
                    var ft = new FormattedText(typedBox.Text.Trim(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe Script"), FontStyles.Italic, FontWeights.SemiBold, FontStretches.Normal), 42, Brushes.MidnightBlue, 1.0);
                    dc.DrawText(ft, new Point(10, 30));
                }
                else
                {
                    var pen = new Pen(Brushes.MidnightBlue, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    foreach (var st in _strokes)
                        for (int i = 1; i < st.Count; i++)
                            dc.DrawLine(pen, st[i - 1], st[i]);
                }
            }
            var rtb = new RenderTargetBitmap(360, 120, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var ms = new MemoryStream();
            enc.Save(ms);

            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_signed");
            PdfService.SignPdf(picker.SelectedPath, outPdf, _pageIdx, new NormRect(_normX, _normY, 0.25, 0.08), ms.ToArray());
            banner.ShowSuccess($"Signed PDF saved to {outPdf}");
        });

        nextBtn.Margin = new Thickness(6, 0, 0, 0);
        pageLabel.Margin = new Thickness(12, 0, 0, 0);
        pageLabel.VerticalAlignment = VerticalAlignment.Center;
        var navBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8) };
        navBar.Children.Add(prevBtn); navBar.Children.Add(nextBtn); navBar.Children.Add(pageLabel);

        var docStack = new StackPanel();
        docStack.Children.Add(picker);
        docStack.Children.Add(navBar);
        docStack.Children.Add(zoomViewer);
        docStack.Children.Add(banner);

        var mainStack = new StackPanel();
        mainStack.Children.Add(UiFactory.CreateCard("Document Viewer", docStack));

        var sigStack = new StackPanel();
        sigStack.Children.Add(UiFactory.CreateLabel("Draw signature below:", true, 12));
        sigBorder.Margin = new Thickness(0, 4, 0, 6);
        sigStack.Children.Add(sigBorder);
        clearSigBtn.HorizontalAlignment = HorizontalAlignment.Left;
        clearSigBtn.Margin = new Thickness(0, 0, 0, 10);
        sigStack.Children.Add(clearSigBtn);
        sigStack.Children.Add(UiFactory.CreateLabel("Or type signature name:", true, 12));
        typedBox.Margin = new Thickness(0, 4, 0, 4);
        sigStack.Children.Add(typedBox);

        var optCard = UiFactory.CreateCard("Signature", sigStack);
        var sumCard = UiFactory.CreateSummaryActionCard("Placement", "No PDF", "Load a PDF and click where to sign.", signBtn, out sumVal, out sumSub);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, optCard, sumCard) };
    }
}

// 40. Merge PDFs
public sealed class MergePdfsTool : UserControl
{
    public MergePdfsTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("PDFs to Merge (in order)", "PDF|*.pdf", true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Merge PDFs", "\uE898", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count < 2) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(files[0], "_merged", ".pdf");
            await runner.RunAsync(async (_, prog, _) =>
            {
                await Task.Run(() => PdfService.MergePdfs(files, outPdf));
                prog.Report(100);
                return outPdf;
            }, "Merging PDFs...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Merge PDFs", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 41. Split PDF
public sealed class SplitPdfTool : UserControl
{
    public SplitPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var modeCombo = UiFactory.CreateComboBox(new[] { "Every N Pages", "All Individual Pages", "Custom Ranges (e.g. 1-3, 4-6)" }, 0, 250);
        var paramBox = UiFactory.CreateTextBox("2", "2");
        var outFolder = UiFactory.CreateFolderPicker("Output Folder", AppSettings.Current.ResolveOutputDir());
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Split PDF", "\uE8C6", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            string dir = string.IsNullOrWhiteSpace(outFolder.SelectedPath) ? AppSettings.Current.ResolveOutputDir(input) : outFolder.SelectedPath;
            int mode = modeCombo.SelectedIndex;
            string param = paramBox.Text.Trim();

            await runner.RunAsync(async (_, prog, log) =>
            {
                int total = PdfService.GetPageCount(input);
                var groups = new List<List<int>>();
                if (mode == 1)
                {
                    for (int i = 0; i < total; i++) groups.Add(new List<int> { i });
                }
                else if (mode == 0)
                {
                    int n = Math.Max(1, int.TryParse(param, out var v) ? v : 1);
                    for (int i = 0; i < total; i += n)
                        groups.Add(Enumerable.Range(i, Math.Min(n, total - i)).ToList());
                }
                else
                {
                    foreach (var chunk in param.Split(';', StringSplitOptions.RemoveEmptyEntries))
                        groups.Add(PdfService.ParsePageRanges(chunk, total));
                    if (groups.Count == 0) groups.Add(PdfService.ParsePageRanges(param, total));
                }

                var outs = await Task.Run(() => PdfService.SplitPdfByRanges(input, groups, dir));
                log($"Created {outs.Count} PDF file(s).");
                prog.Report(100);
                return outs.FirstOrDefault() ?? dir;
            }, "Splitting PDF...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Split Mode", null, modeCombo));
        s.Children.Add(UiFactory.CreateSettingRow("Pages per split / Ranges", null, paramBox));
        s.Children.Add(outFolder);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Split PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}
