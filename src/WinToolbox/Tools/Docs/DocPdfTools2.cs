using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinToolbox.Core;
using WinToolbox.Services;

namespace WinToolbox.Tools.Docs;

// 42. Organize PDF (Visual Thumbnail Grid: Reorder, Rotate, Duplicate, Delete)
public sealed class OrganizePdfTool : UserControl
{
    private readonly List<(int SourceIdx, int RotDeg, ImageSource Thumb)> _pages = new();

    public OrganizePdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var (zoomRow, zoomSlider, _) = UiFactory.CreateSliderRow("Thumbnail Zoom", 120, 320, 190, 10, "0 px");
        var grid = new WrapPanel { Margin = new Thickness(0, 8, 0, 8) };
        var banner = UiFactory.CreateStatusBanner();

        void RebuildGrid()
        {
            grid.Children.Clear();
            double thumbH = zoomSlider.Value;
            double cardW = Math.Round(thumbH * 0.92 + 24);
            for (int i = 0; i < _pages.Count; i++)
            {
                int idx = i;
                var p = _pages[i];
                var img = new Image { Source = p.Thumb, Height = thumbH, Stretch = Stretch.Uniform, LayoutTransform = new RotateTransform(p.RotDeg) };

                var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
                Button Mini(string txt, Action act)
                {
                    var b = new Button { Content = txt, Padding = new Thickness(5, 2, 5, 2), Margin = new Thickness(2, 0, 2, 0), FontSize = 11 };
                    b.SetResourceReference(StyleProperty, "SecondaryButtonStyle");
                    b.Click += (_, _) => { act(); RebuildGrid(); };
                    return b;
                }
                btns.Children.Add(Mini("←", () => { if (idx > 0) (_pages[idx - 1], _pages[idx]) = (_pages[idx], _pages[idx - 1]); }));
                btns.Children.Add(Mini("→", () => { if (idx + 1 < _pages.Count) (_pages[idx + 1], _pages[idx]) = (_pages[idx], _pages[idx + 1]); }));
                btns.Children.Add(Mini("↻", () => { _pages[idx] = (p.SourceIdx, (p.RotDeg + 90) % 360, p.Thumb); }));
                btns.Children.Add(Mini("✕", () => { _pages.RemoveAt(idx); }));

                var cardStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                cardStack.Children.Add(img);
                var lbl = UiFactory.CreateLabel($"Page {p.SourceIdx + 1}", true, 11);
                lbl.HorizontalAlignment = HorizontalAlignment.Center;
                lbl.Margin = new Thickness(0, 4, 0, 0);
                cardStack.Children.Add(lbl);
                cardStack.Children.Add(btns);

                var card = new Border { Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(8), Width = cardW, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Child = cardStack };
                card.SetResourceReference(Border.BackgroundProperty, "AppCodeBgBrush");
                card.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
                grid.Children.Add(card);
            }
        }

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            _pages.Clear();
            grid.Children.Clear();
            banner.ShowInfo("Rendering page thumbnails...");
            int count = await WinRtVisionService.GetPdfPageCountAsync(p);
            for (int i = 0; i < Math.Min(count, 60); i++)
            {
                var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(p, i, 110);
                _pages.Add((i, 0, WinRtVisionService.BytesToBitmapImage(png)));
            }
            for (int i = 60; i < count; i++) _pages.Add((i, 0, _pages[0].Thumb));
            RebuildGrid();
            banner.ShowSuccess($"Loaded {count} page(s). Reorder, rotate, or delete pages, then Save.");
        };

        var saveBtn = UiFactory.CreatePrimaryButton("Save Organized PDF", "\uE74E", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath) || _pages.Count == 0) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_organized");
            PdfService.OrganizePdf(picker.SelectedPath, _pages.Select(p => new PdfPageSpec(p.SourceIdx, p.RotDeg)), outPdf);
            banner.ShowSuccess($"Saved to {outPdf}");
        });

        zoomSlider.ValueChanged += (_, _) => { if (_pages.Count > 0) RebuildGrid(); };

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(zoomRow);
        s.Children.Add(saveBtn);
        s.Children.Add(banner);
        s.Children.Add(grid);
        root.Children.Add(UiFactory.CreateCard("Organize PDF Pages", s));
        Content = scroll;
    }
}

// 43. Delete Pages
public sealed class DeletePagesTool : UserControl
{
    public DeletePagesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var infoLbl = UiFactory.CreateLabel("Select a PDF to view page count.", true);
        var rangeBox = UiFactory.CreateTextBox("e.g. 2, 5-7", "1");
        var banner = UiFactory.CreateStatusBanner();

        picker.PathChanged += p =>
        {
            if (File.Exists(p)) infoLbl.Text = $"Total pages: {PdfService.GetPageCount(p)}";
        };

        var runBtn = UiFactory.CreatePrimaryButton("Delete Pages & Save", "\uE74D", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            int total = PdfService.GetPageCount(picker.SelectedPath);
            var toDel = PdfService.ParsePageRanges(rangeBox.Text, total).ToHashSet();
            if (toDel.Count == 0 || toDel.Count >= total) { banner.ShowWarning("Specify valid pages to delete (must leave at least 1 page)."); return; }
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_trimmed");
            PdfService.DeletePages(picker.SelectedPath, toDel, outPdf);
            banner.ShowSuccess($"Deleted {toDel.Count} page(s). Saved to {outPdf}");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(infoLbl);
        s.Children.Add(UiFactory.CreateSettingRow("Pages to Delete", "Comma-separated pages or ranges (e.g. 1, 3-5)", rangeBox));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Delete Pages from PDF", s));
        Content = scroll;
    }
}

// 44. Extract Pages
public sealed class ExtractPagesTool : UserControl
{
    public ExtractPagesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var infoLbl = UiFactory.CreateLabel("Select a PDF to view page count.", true);
        var rangeBox = UiFactory.CreateTextBox("e.g. 1-3, 5", "1");
        var banner = UiFactory.CreateStatusBanner();

        picker.PathChanged += p =>
        {
            if (File.Exists(p)) infoLbl.Text = $"Total pages: {PdfService.GetPageCount(p)}";
        };

        var runBtn = UiFactory.CreatePrimaryButton("Extract Pages & Save", "\uE8E5", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            int total = PdfService.GetPageCount(picker.SelectedPath);
            var keep = PdfService.ParsePageRanges(rangeBox.Text, total);
            if (keep.Count == 0) { banner.ShowWarning("Specify valid pages to extract."); return; }
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_extracted");
            PdfService.ExtractPages(picker.SelectedPath, keep, outPdf);
            banner.ShowSuccess($"Extracted {keep.Count} page(s) to {outPdf}");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(infoLbl);
        s.Children.Add(UiFactory.CreateSettingRow("Pages to Extract", "Comma-separated pages or ranges (e.g. 1-3, 6)", rangeBox));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Extract Pages from PDF", s));
        Content = scroll;
    }
}

// 45. Images to PDF
public sealed class ImagesToPdfTool : UserControl
{
    public ImagesToPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Images (PNG, JPG, WebP, HEIC, BMP, TIFF)",
            "Images|*.png;*.jpg;*.jpeg;*.webp;*.heic;*.bmp;*.tif;*.tiff|All|*.*", true);
        var sizeCombo = UiFactory.CreateComboBox(new[] { "Fit", "A4", "Letter" }, 1, 140);
        var (margRow, margSlider, _) = UiFactory.CreateSliderRow("Margin (pt)", 0, 72, 20, 4);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Create PDF from Images", "\uE8A5", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            string size = sizeCombo.SelectedItem?.ToString() ?? "A4";
            double margin = margSlider.Value;
            string outPdf = AppSettings.Current.SuggestOutputFile(files[0], "_combined", ".pdf");

            await runner.RunAsync(async (_, prog, _) =>
            {
                await PdfService.ImagesToPdfAsync(files, outPdf, size, margin);
                prog.Report(100);
                return outPdf;
            }, "Building PDF...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Page Size", null, sizeCombo));
        s.Children.Add(margRow);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Images to PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 46. Crop PDF (Zoomable Page Preview + Live Crop Guides)
public sealed class CropPdfTool : UserControl
{
    public CropPdfTool()
    {
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var (tRow, tSlider, _) = UiFactory.CreateSliderRow("Crop Top (pt)", 0, 200, 24, 2);
        var (bRow, bSlider, _) = UiFactory.CreateSliderRow("Crop Bottom (pt)", 0, 200, 24, 2);
        var (lRow, lSlider, _) = UiFactory.CreateSliderRow("Crop Left (pt)", 0, 200, 24, 2);
        var (rRow, rSlider, _) = UiFactory.CreateSliderRow("Crop Right (pt)", 0, 200, 24, 2);
        var imgView = new Image { Stretch = Stretch.None };
        var guideCanvas = new Canvas { IsHitTestVisible = false };
        var stageGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        stageGrid.Children.Add(imgView);
        stageGrid.Children.Add(guideCanvas);
        var zoomViewer = new ZoomablePreviewControl(stageGrid, 540, 740);
        var banner = UiFactory.CreateStatusBanner();
        TextBlock sumVal = null!, sumSub = null!;

        void RedrawGuides()
        {
            guideCanvas.Children.Clear();
            if (imgView.ActualWidth <= 0 || imgView.ActualHeight <= 0) return;
            // Approximate pt -> px at 200 DPI (200/72 = 2.777)
            double scale = 200.0 / 72.0;
            double top = Math.Min(imgView.ActualHeight * 0.45, tSlider.Value * scale);
            double bot = Math.Min(imgView.ActualHeight * 0.45, bSlider.Value * scale);
            double left = Math.Min(imgView.ActualWidth * 0.45, lSlider.Value * scale);
            double right = Math.Min(imgView.ActualWidth * 0.45, rSlider.Value * scale);
            var shade = new SolidColorBrush(Color.FromArgb(75, 220, 38, 38));

            void AddShade(double x, double y, double w, double h)
            {
                if (w <= 0 || h <= 0) return;
                var r = new System.Windows.Shapes.Rectangle { Width = w, Height = h, Fill = shade };
                Canvas.SetLeft(r, x); Canvas.SetTop(r, y);
                guideCanvas.Children.Add(r);
            }
            AddShade(0, 0, imgView.ActualWidth, top);
            AddShade(0, imgView.ActualHeight - bot, imgView.ActualWidth, bot);
            AddShade(0, top, left, imgView.ActualHeight - top - bot);
            AddShade(imgView.ActualWidth - right, top, right, imgView.ActualHeight - top - bot);
        }

        imgView.SizeChanged += (_, _) => RedrawGuides();
        tSlider.ValueChanged += (_, _) => RedrawGuides();
        bSlider.ValueChanged += (_, _) => RedrawGuides();
        lSlider.ValueChanged += (_, _) => RedrawGuides();
        rSlider.ValueChanged += (_, _) => RedrawGuides();

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(p, 0, 200);
            var bi = WinRtVisionService.BytesToBitmapImage(png);
            imgView.Source = bi;
            zoomViewer.FitToViewport(bi.PixelWidth, bi.PixelHeight);
            sumVal.Text = $"{PdfService.GetPageCount(p)} page(s)";
            sumSub.Text = "Red shaded margins will be cropped.";
            RedrawGuides();
        };

        var runBtn = UiFactory.CreatePrimaryButton("Crop All Pages & Save", "\uE7A8", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_cropped");
            PdfService.CropPdf(picker.SelectedPath, outPdf, lSlider.Value, tSlider.Value, rSlider.Value, bSlider.Value);
            banner.ShowSuccess($"Cropped PDF saved to {outPdf}");
        });

        var docStack = new StackPanel();
        docStack.Children.Add(picker);
        docStack.Children.Add(zoomViewer);
        docStack.Children.Add(banner);

        var mainStack = new StackPanel();
        mainStack.Children.Add(UiFactory.CreateCard("Crop Preview (Page 1)", docStack));

        var optStack = new StackPanel();
        optStack.Children.Add(tRow); optStack.Children.Add(bRow); optStack.Children.Add(lRow); optStack.Children.Add(rRow);
        var optCard = UiFactory.CreateCard("Crop Margins", optStack);
        var sumCard = UiFactory.CreateSummaryActionCard("Crop PDF", "No PDF", "Load a PDF to preview margins.", runBtn, out sumVal, out sumSub);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, optCard, sumCard) };
    }
}

// 47. Compress PDF
public sealed class CompressPdfTool : UserControl
{
    public CompressPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var modeCombo = UiFactory.CreateComboBox(new[] { "Lossless Stream Compression (Sharp Text)", "Balanced (150 DPI JPEG)", "Compact / Smallest (96 DPI JPEG)" }, 1, 280);
        var (qRow, qSlider, _) = UiFactory.CreateSliderRow("Image Quality", 35, 95, 75, 5);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Compress PDF", "\uE73F", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_compressed");
            int mode = modeCombo.SelectedIndex;
            int q = (int)qSlider.Value;

            await runner.RunAsync(async (_, prog, log) =>
            {
                var (b, a) = await PdfService.CompressPdfAsync(picker.SelectedPath, outPdf, mode, q, prog);
                double pct = b > 0 ? (1.0 - a / (double)b) * 100.0 : 0;
                log($"Size: {b / 1024.0:0.0} KB -> {a / 1024.0:0.0} KB ({pct:0.0}% saved)");
                return outPdf;
            }, "Compressing PDF...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Compression Mode", null, modeCombo));
        s.Children.Add(qRow);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Compress PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 48. Add Password
public sealed class AddPdfPasswordTool : UserControl
{
    public AddPdfPasswordTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var userPwd = new PasswordBox { Padding = new Thickness(8, 6, 8, 6), Width = 240 };
        var ownerPwd = new PasswordBox { Padding = new Thickness(8, 6, 8, 6), Width = 240 };
        var allowPrint = UiFactory.CreateCheckBox("Allow Printing", true);
        var allowCopy = UiFactory.CreateCheckBox("Allow Copying Text", true);
        var allowMod = UiFactory.CreateCheckBox("Allow Modifying", false);
        var banner = UiFactory.CreateStatusBanner();

        var runBtn = UiFactory.CreatePrimaryButton("Protect PDF with Password", "\uE72E", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath) || string.IsNullOrEmpty(userPwd.Password))
            {
                banner.ShowWarning("Select a PDF and enter a password.");
                return;
            }
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_protected");
            PdfService.AddPassword(picker.SelectedPath, outPdf, userPwd.Password, ownerPwd.Password,
                allowPrint.IsChecked == true, allowCopy.IsChecked == true, allowMod.IsChecked == true);
            banner.ShowSuccess($"Password-protected PDF saved to {outPdf}");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Open Password (Required)", null, userPwd));
        s.Children.Add(UiFactory.CreateSettingRow("Owner Password (Optional)", null, ownerPwd));
        s.Children.Add(allowPrint); s.Children.Add(allowCopy); s.Children.Add(allowMod);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Add Password to PDF", s));
        Content = scroll;
    }
}

// 49. Remove Password
public sealed class RemovePdfPasswordTool : UserControl
{
    public RemovePdfPasswordTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Protected PDF File", "PDF|*.pdf");
        var pwdBox = new PasswordBox { Padding = new Thickness(8, 6, 8, 6), Width = 240 };
        var banner = UiFactory.CreateStatusBanner();

        var runBtn = UiFactory.CreatePrimaryButton("Unlock & Save Unprotected PDF", "\uE785", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            try
            {
                string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_unlocked");
                PdfService.RemovePassword(picker.SelectedPath, pwdBox.Password, outPdf);
                banner.ShowSuccess($"Unlocked PDF saved to {outPdf}");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Current PDF Password", null, pwdBox));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Remove Password from PDF", s));
        Content = scroll;
    }
}

// 50. PDF to Images
public sealed class PdfToImagesTool : UserControl
{
    public PdfToImagesTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PDF File", "PDF|*.pdf");
        var fmtCombo = UiFactory.CreateComboBox(new[] { "png", "jpg", "webp" }, 0, 120);
        var (dpiRow, dpiSlider, _) = UiFactory.CreateSliderRow("Resolution (DPI)", 72, 300, 150, 25);
        var outFolder = UiFactory.CreateFolderPicker("Output Folder", AppSettings.Current.ResolveOutputDir());
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Export Pages as Images", "\uEB9F", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string dir = string.IsNullOrWhiteSpace(outFolder.SelectedPath) ? AppSettings.Current.ResolveOutputDir(picker.SelectedPath) : outFolder.SelectedPath;
            string sub = Path.Combine(dir, Path.GetFileNameWithoutExtension(picker.SelectedPath) + "_pages");
            string fmt = fmtCombo.SelectedItem?.ToString() ?? "png";
            double dpi = dpiSlider.Value;

            await runner.RunAsync(async (_, prog, log) =>
            {
                var outs = await PdfService.PdfToImagesAsync(picker.SelectedPath, sub, fmt, dpi, null, prog);
                log($"Exported {outs.Count} image(s) to {sub}");
                return sub;
            }, "Rendering PDF pages...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Image Format", null, fmtCombo));
        s.Children.Add(dpiRow);
        s.Children.Add(outFolder);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("PDF to Images", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 51. Convert Documents
public sealed class ConvertDocumentsTool : UserControl
{
    public ConvertDocumentsTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Document (.docx, .md, .txt, .html, .pdf)", "Documents|*.docx;*.md;*.txt;*.html;*.pdf;*.csv|All|*.*");
        var fmtCombo = UiFactory.CreateComboBox(new[] { "pdf", "docx", "html", "txt", "md", "rtf" }, 0, 140);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert Document", "\uE8AB", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string ext = "." + (fmtCombo.SelectedItem?.ToString() ?? "pdf");
            string outPath = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "_converted", ext);
            await runner.RunAsync(async (ct, prog, _) =>
            {
                await PdfService.ConvertDocumentAsync(picker.SelectedPath, outPath, ct);
                prog.Report(100);
                return outPath;
            }, "Converting document...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Target Format", null, fmtCombo));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Convert Documents", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 52. Word to PDF
public sealed class WordToPdfTool : UserControl
{
    public WordToPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Word Document (.docx)", "Word|*.docx|All|*.*");
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert Word to PDF", "\uE8A5", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "", ".pdf");
            await runner.RunAsync(async (ct, prog, _) =>
            {
                await PdfService.WordToPdfAsync(picker.SelectedPath, outPdf, ct);
                prog.Report(100);
                return outPdf;
            }, "Converting Word to PDF...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Word to PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 53. PowerPoint to PDF
public sealed class PowerPointToPdfTool : UserControl
{
    public PowerPointToPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("PowerPoint Presentation (.pptx)", "PowerPoint|*.pptx|All|*.*");
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert PowerPoint to PDF", "\uE8A5", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "", ".pdf");
            await runner.RunAsync(async (ct, prog, _) =>
            {
                await PdfService.PowerPointToPdfAsync(picker.SelectedPath, outPdf, ct);
                prog.Report(100);
                return outPdf;
            }, "Converting PowerPoint to PDF...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("PowerPoint to PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 54. Excel to PDF
public sealed class ExcelToPdfTool : UserControl
{
    public ExcelToPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Excel / CSV File (.xlsx, .csv)", "Spreadsheets|*.xlsx;*.xlsm;*.csv|All|*.*");
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert Excel to PDF", "\uE8A5", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string outPdf = AppSettings.Current.SuggestOutputFile(picker.SelectedPath, "", ".pdf");
            await runner.RunAsync(async (ct, prog, _) =>
            {
                await PdfService.ExcelToPdfAsync(picker.SelectedPath, outPdf, ct);
                prog.Report(100);
                return outPdf;
            }, "Converting Excel to PDF...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Excel to PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 55. Web Page to PDF
public sealed class WebPageToPdfTool : UserControl
{
    public WebPageToPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var urlBox = UiFactory.CreateTextBox("https://example.com", "https://example.com");
        var landscapeCheck = UiFactory.CreateCheckBox("Landscape orientation", false);
        var outFile = UiFactory.CreateFilePicker("Save PDF As", "PDF|*.pdf", isSave: true);
        outFile.SelectedPath = Path.Combine(AppSettings.Current.ResolveOutputDir(), "webpage.pdf");
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Save Web Page as PDF", "\uE774", async (_, _) =>
        {
            string url = urlBox.Text.Trim();
            if (string.IsNullOrEmpty(url)) return;
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase) && File.Exists(url))
                url = new Uri(url).AbsoluteUri;
            string outPdf = outFile.SelectedPath;
            bool land = landscapeCheck.IsChecked == true;

            await runner.RunAsync(async (ct, prog, _) =>
            {
                await EdgePdfService.RenderUrlToPdfAsync(url, outPdf, land, true, true, ct);
                prog.Report(100);
                return outPdf;
            }, "Rendering web page to PDF...");
        });

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateLabel("Web Page URL (or local HTML file path)", true, 12));
        urlBox.Margin = new Thickness(0, 4, 0, 6);
        s.Children.Add(urlBox);
        s.Children.Add(landscapeCheck);
        s.Children.Add(outFile);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Web Page to PDF", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 56. Markdown to PDF
public sealed class MarkdownToPdfTool : UserControl
{
    public MarkdownToPdfTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var mdBox = UiFactory.CreateCodeBox(readOnly: false, height: 260, wrap: true);
        mdBox.Text = "# Markdown to PDF\n\nWrite or load **Markdown** here.\n\n- Clean typography\n- Tables & code blocks\n\n```csharp\nConsole.WriteLine(\"Hello Windows Toolbox!\");\n```";
        var themeCombo = UiFactory.CreateComboBox(new[] { "Light", "Dark" }, 0, 120);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var loadBtn = UiFactory.CreateSecondaryButton("Load .md File", "\uE8E5", (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Markdown|*.md;*.txt|All|*.*" };
            if (dlg.ShowDialog() == true) mdBox.Text = File.ReadAllText(dlg.FileName);
        });

        var pdfBtn = UiFactory.CreatePrimaryButton("Export to PDF", "\uE8A5", async (_, _) =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "PDF|*.pdf", FileName = "document.pdf" };
            if (dlg.ShowDialog() != true) return;
            string md = mdBox.Text;
            string theme = themeCombo.SelectedItem?.ToString() ?? "Light";
            await runner.RunAsync(async (ct, prog, _) =>
            {
                await PdfService.MarkdownToPdfAsync(md, dlg.FileName, theme, ct);
                prog.Report(100);
                return dlg.FileName;
            }, "Rendering Markdown to PDF...");
        });

        var htmlBtn = UiFactory.CreateSecondaryButton("Export HTML", "\uE943", (_, _) =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "HTML|*.html", FileName = "document.html" };
            if (dlg.ShowDialog() == true)
                File.WriteAllText(dlg.FileName, PdfService.MarkdownToHtml(mdBox.Text, themeCombo.SelectedItem?.ToString() ?? "Light"));
        });

        loadBtn.Margin = new Thickness(0, 0, 8, 0);
        htmlBtn.Margin = new Thickness(8, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        bar.Children.Add(loadBtn); bar.Children.Add(pdfBtn); bar.Children.Add(htmlBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Document Theme", null, themeCombo));
        s.Children.Add(mdBox);
        s.Children.Add(bar);
        root.Children.Add(UiFactory.CreateCard("Markdown to PDF / HTML", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}
