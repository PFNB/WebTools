using System.IO;
using System.Net;
using System.Text;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.AcroForms;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Security;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using UglyToad.PdfPig.Content;
using PdfPigDocument = UglyToad.PdfPig.PdfDocument;
using PdfSharpDocument = PdfSharp.Pdf.PdfDocument;
using PdfPageSize = PdfSharp.PageSize;

namespace WinToolbox.Services;

public sealed class WindowsFontResolver : IFontResolver
{
    public static void EnsureRegistered()
    {
        if (GlobalFontSettings.FontResolver is not WindowsFontResolver)
        {
            GlobalFontSettings.FontResolver = new WindowsFontResolver();
        }
    }

    public byte[]? GetFont(string faceName)
    {
        var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string file = faceName.ToLowerInvariant() switch
        {
            "segoe-ui-bold" => "segoeuib.ttf",
            "segoe-ui-italic" => "segoeuii.ttf",
            "segoe-ui" => "segoeui.ttf",
            "segoe-script" => "segoesc.ttf",
            "consolas" => "consola.ttf",
            "arial-bold" => "arialbd.ttf",
            _ => "arial.ttf"
        };
        var path = Path.Combine(fontsDir, file);
        if (!File.Exists(path)) path = Path.Combine(fontsDir, "arial.ttf");
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
    {
        string fam = familyName.ToLowerInvariant();
        if (fam.Contains("segoe script")) return new FontResolverInfo("segoe-script");
        if (fam.Contains("consolas") || fam.Contains("courier")) return new FontResolverInfo("consolas");
        if (fam.Contains("segoe"))
        {
            if (bold) return new FontResolverInfo("segoe-ui-bold");
            if (italic) return new FontResolverInfo("segoe-ui-italic");
            return new FontResolverInfo("segoe-ui");
        }
        return new FontResolverInfo(bold ? "arial-bold" : "arial");
    }
}

public sealed record PdfPageSpec(int SourceIndex, int RotationDegrees);
public sealed record PdfFormFieldInfo(string Name, string Type, string Value, int PageIndex, XRect Rect);
public sealed record NormRect(double X, double Y, double W, double H);

public static class PdfService
{
    static PdfService() => WindowsFontResolver.EnsureRegistered();

    public static int GetPageCount(string path, string? password = null)
    {
        using var doc = string.IsNullOrEmpty(password)
            ? PdfReader.Open(path, PdfDocumentOpenMode.Import)
            : PdfReader.Open(path, password, PdfDocumentOpenMode.Import);
        return doc.PageCount;
    }

    public static void MergePdfs(IEnumerable<string> inputPaths, string outputPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var output = new PdfSharpDocument();
        foreach (var path in inputPaths)
        {
            using var input = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            for (int i = 0; i < input.PageCount; i++)
                output.AddPage(input.Pages[i]);
        }
        output.Save(outputPath);
    }

    public static List<string> SplitPdfByRanges(string inputPath, List<List<int>> pageGroups, string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        string baseName = Path.GetFileNameWithoutExtension(inputPath);
        var outputs = new List<string>();
        using var input = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import);

        int part = 1;
        foreach (var group in pageGroups)
        {
            if (group.Count == 0) continue;
            using var outDoc = new PdfSharpDocument();
            foreach (int idx in group)
            {
                if (idx >= 0 && idx < input.PageCount)
                    outDoc.AddPage(input.Pages[idx]);
            }
            if (outDoc.PageCount > 0)
            {
                string outFile = Path.Combine(outputDir, $"{baseName}_part{part++}.pdf");
                outDoc.Save(outFile);
                outputs.Add(outFile);
            }
        }
        return outputs;
    }

    public static void OrganizePdf(string inputPath, IEnumerable<PdfPageSpec> specs, string outputPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var input = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import);
        using var output = new PdfSharpDocument();
        foreach (var spec in specs)
        {
            if (spec.SourceIndex < 0 || spec.SourceIndex >= input.PageCount) continue;
            var page = output.AddPage(input.Pages[spec.SourceIndex]);
            page.Rotate = (page.Rotate + spec.RotationDegrees) % 360;
        }
        output.Save(outputPath);
    }

    public static void DeletePages(string inputPath, HashSet<int> zeroBasedToDelete, string outputPath)
    {
        using var input = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import);
        var specs = Enumerable.Range(0, input.PageCount)
            .Where(i => !zeroBasedToDelete.Contains(i))
            .Select(i => new PdfPageSpec(i, 0));
        OrganizePdf(inputPath, specs, outputPath);
    }

    public static void ExtractPages(string inputPath, IEnumerable<int> zeroBasedToKeep, string outputPath)
    {
        var specs = zeroBasedToKeep.Select(i => new PdfPageSpec(i, 0));
        OrganizePdf(inputPath, specs, outputPath);
    }

    public static List<int> ParsePageRanges(string rangeText, int pageCount)
    {
        var result = new List<int>();
        foreach (var part in rangeText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Contains('-'))
            {
                var bounds = part.Split('-', 2, StringSplitOptions.TrimEntries);
                if (int.TryParse(bounds[0], out int s) && int.TryParse(bounds[1], out int e))
                {
                    s = Math.Clamp(s, 1, pageCount);
                    e = Math.Clamp(e, 1, pageCount);
                    for (int p = Math.Min(s, e); p <= Math.Max(s, e); p++)
                        result.Add(p - 1);
                }
            }
            else if (int.TryParse(part, out int single) && single >= 1 && single <= pageCount)
            {
                result.Add(single - 1);
            }
        }
        return result.Distinct().ToList();
    }

    public static async Task ImagesToPdfAsync(IEnumerable<string> imagePaths, string outputPath, string pageSizeMode = "Fit", double marginPt = 20)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var doc = new PdfSharpDocument();

        foreach (var imgPath in imagePaths)
        {
            using var img = await ImageProcessingService.LoadImageAsync(imgPath);
            using var ms = new MemoryStream();
            await img.SaveAsPngAsync(ms);
            ms.Position = 0;

            using var xImg = XImage.FromStream(ms);
            var page = doc.AddPage();

            if (pageSizeMode == "A4")
            {
                page.Size = PdfPageSize.A4;
                if (xImg.PixelWidth > xImg.PixelHeight) page.Orientation = PageOrientation.Landscape;
            }
            else if (pageSizeMode == "Letter")
            {
                page.Size = PdfPageSize.Letter;
                if (xImg.PixelWidth > xImg.PixelHeight) page.Orientation = PageOrientation.Landscape;
            }
            else
            {
                page.Width = XUnit.FromPoint(xImg.PointWidth + marginPt * 2);
                page.Height = XUnit.FromPoint(xImg.PointHeight + marginPt * 2);
            }

            using var gfx = XGraphics.FromPdfPage(page);
            double availW = Math.Max(10, page.Width.Point - marginPt * 2);
            double availH = Math.Max(10, page.Height.Point - marginPt * 2);
            double scale = Math.Min(availW / xImg.PointWidth, availH / xImg.PointHeight);
            double drawW = xImg.PointWidth * scale;
            double drawH = xImg.PointHeight * scale;
            double x = (page.Width.Point - drawW) / 2;
            double y = (page.Height.Point - drawH) / 2;
            gfx.DrawImage(xImg, x, y, drawW, drawH);
        }

        doc.Save(outputPath);
    }

    public static void CropPdf(string inputPath, string outputPath, double leftPt, double topPt, double rightPt, double bottomPt, HashSet<int>? pagesZeroBased = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var doc = PdfReader.Open(inputPath, PdfDocumentOpenMode.Modify);
        for (int i = 0; i < doc.PageCount; i++)
        {
            if (pagesZeroBased != null && !pagesZeroBased.Contains(i)) continue;
            var page = doc.Pages[i];
            var media = page.MediaBox;
            double x1 = media.X1 + leftPt;
            double y1 = media.Y1 + bottomPt;
            double x2 = Math.Max(x1 + 20, media.X2 - rightPt);
            double y2 = Math.Max(y1 + 20, media.Y2 - topPt);
            page.CropBox = new PdfRectangle(new XPoint(x1, y1), new XPoint(x2, y2));
            page.MediaBox = page.CropBox;
        }
        doc.Save(outputPath);
    }

    public static async Task<(long Before, long After)> CompressPdfAsync(
        string inputPath, string outputPath, int mode /* 0=Lossless, 1=Balanced 150dpi, 2=Compact 96dpi */, int jpegQuality = 75, IProgress<double>? progress = null)
    {
        long before = new FileInfo(inputPath).Length;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        if (mode == 0)
        {
            using var doc = PdfReader.Open(inputPath, PdfDocumentOpenMode.Modify);
            doc.Options.FlateEncodeMode = PdfFlateEncodeMode.BestCompression;
            doc.Options.UseFlateDecoderForJpegImages = PdfUseFlateDecoderForJpegImages.Automatic;
            doc.Options.NoCompression = false;
            doc.Info.Author = "";
            doc.Info.Creator = "";
            doc.Info.Keywords = "";
            doc.Save(outputPath);
            progress?.Report(100);
        }
        else
        {
            double dpi = mode == 1 ? 150 : 96;
            int count = await WinRtVisionService.GetPdfPageCountAsync(inputPath);
            using var outDoc = new PdfSharpDocument();
            outDoc.Options.FlateEncodeMode = PdfFlateEncodeMode.BestCompression;

            for (int i = 0; i < count; i++)
            {
                var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(inputPath, i, dpi);
                using var img = SixLabors.ImageSharp.Image.Load<Rgba32>(png);
                using var jpgMs = new MemoryStream();
                await img.SaveAsJpegAsync(jpgMs, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = jpegQuality });
                jpgMs.Position = 0;

                using var xImg = XImage.FromStream(jpgMs);
                var page = outDoc.AddPage();
                page.Width = XUnit.FromPoint(img.Width * 72.0 / dpi);
                page.Height = XUnit.FromPoint(img.Height * 72.0 / dpi);
                using var gfx = XGraphics.FromPdfPage(page);
                gfx.DrawImage(xImg, 0, 0, page.Width.Point, page.Height.Point);
                progress?.Report((i + 1) * 100.0 / Math.Max(1, count));
            }
            outDoc.Save(outputPath);
        }

        long after = new FileInfo(outputPath).Length;
        return (before, after);
    }

    public static void AddPassword(string inputPath, string outputPath, string userPassword, string ownerPassword,
        bool allowPrint = true, bool allowCopy = true, bool allowModify = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var doc = PdfReader.Open(inputPath, PdfDocumentOpenMode.Modify);
        var sec = doc.SecuritySettings;
        sec.UserPassword = userPassword;
        sec.OwnerPassword = string.IsNullOrEmpty(ownerPassword) ? userPassword : ownerPassword;
        sec.PermitPrint = allowPrint;
        sec.PermitFullQualityPrint = allowPrint;
        sec.PermitExtractContent = allowCopy;
        sec.PermitModifyDocument = allowModify;
        sec.PermitAnnotations = allowModify;
        sec.PermitAssembleDocument = allowModify;
        sec.PermitFormsFill = allowModify;
        doc.Save(outputPath);
    }

    public static void RemovePassword(string inputPath, string password, string outputPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var input = PdfReader.Open(inputPath, password, PdfDocumentOpenMode.Import);
        using var output = new PdfSharpDocument();
        for (int i = 0; i < input.PageCount; i++)
            output.AddPage(input.Pages[i]);
        output.Save(outputPath);
    }

    public static async Task<List<string>> PdfToImagesAsync(
        string inputPath, string outputDir, string format, double dpi, List<int>? pageIndices = null, IProgress<double>? progress = null)
    {
        Directory.CreateDirectory(outputDir);
        int count = await WinRtVisionService.GetPdfPageCountAsync(inputPath);
        var pages = pageIndices ?? Enumerable.Range(0, count).ToList();
        string baseName = Path.GetFileNameWithoutExtension(inputPath);
        var outputs = new List<string>();

        for (int i = 0; i < pages.Count; i++)
        {
            int pIdx = pages[i];
            if (pIdx < 0 || pIdx >= count) continue;
            var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(inputPath, pIdx, dpi);
            string outFile = Path.Combine(outputDir, $"{baseName}_page_{pIdx + 1:D3}.{format.ToLowerInvariant()}");
            using var img = SixLabors.ImageSharp.Image.Load<Rgba32>(png);
            await ImageProcessingService.SaveImageAsync(img, outFile, format, 92);
            outputs.Add(outFile);
            progress?.Report((i + 1) * 100.0 / Math.Max(1, pages.Count));
        }
        return outputs;
    }

    public static async Task MakeSearchablePdfAsync(
        string inputPath, string outputPath, string? languageTag = null, double dpi = 200, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        WindowsFontResolver.EnsureRegistered();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        int count = await WinRtVisionService.GetPdfPageCountAsync(inputPath);
        using var outDoc = new PdfSharpDocument();

        for (int i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(inputPath, i, dpi);
            var ocr = await WinRtVisionService.RecognizeTextFromPngBytesAsync(png, languageTag);

            using var imgMs = new MemoryStream(png);
            using var xImg = XImage.FromStream(imgMs);
            var page = outDoc.AddPage();
            double ptW = ocr.PixelWidth * 72.0 / dpi;
            double ptH = ocr.PixelHeight * 72.0 / dpi;
            page.Width = XUnit.FromPoint(ptW);
            page.Height = XUnit.FromPoint(ptH);

            using var gfx = XGraphics.FromPdfPage(page);
            // Draw invisible selectable OCR text first, then image, OR draw image then near-transparent text on top so selection hits text cleanly
            gfx.DrawImage(xImg, 0, 0, ptW, ptH);
            var invisibleBrush = new XSolidBrush(XColor.FromArgb(1, 255, 255, 255));
            foreach (var word in ocr.Words)
            {
                if (string.IsNullOrWhiteSpace(word.Text)) continue;
                double fontSize = Math.Max(4, word.NormH * ptH * 0.85);
                var font = new XFont("Segoe UI", fontSize, XFontStyleEx.Regular);
                double wx = word.NormX * ptW;
                double wy = (word.NormY + word.NormH * 0.85) * ptH;
                gfx.DrawString(word.Text, font, invisibleBrush, new XPoint(wx, wy));
            }
            progress?.Report((i + 1) * 100.0 / Math.Max(1, count));
        }

        outDoc.Save(outputPath);
    }

    public static async Task RedactPdfAsync(string inputPath, string outputPath, Dictionary<int, List<NormRect>> redactions, IProgress<double>? progress = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        int count = await WinRtVisionService.GetPdfPageCountAsync(inputPath);
        using var outDoc = new PdfSharpDocument();
        const double dpi = 180;

        for (int i = 0; i < count; i++)
        {
            var png = await WinRtVisionService.RenderPdfPageToPngBytesAsync(inputPath, i, dpi);
            using var img = SixLabors.ImageSharp.Image.Load<Rgba32>(png);

            if (redactions.TryGetValue(i, out var rects) && rects.Count > 0)
            {
                foreach (var r in rects)
                {
                    int rx = Math.Clamp((int)(r.X * img.Width), 0, img.Width - 1);
                    int ry = Math.Clamp((int)(r.Y * img.Height), 0, img.Height - 1);
                    int rw = Math.Clamp((int)(r.W * img.Width), 2, img.Width - rx);
                    int rh = Math.Clamp((int)(r.H * img.Height), 2, img.Height - ry);
                    for (int py = ry; py < ry + rh; py++)
                        for (int px = rx; px < rx + rw; px++)
                            img[px, py] = new Rgba32(0, 0, 0, 255);
                }
            }

            using var ms = new MemoryStream();
            await img.SaveAsPngAsync(ms);
            ms.Position = 0;
            using var xImg = XImage.FromStream(ms);
            var page = outDoc.AddPage();
            page.Width = XUnit.FromPoint(img.Width * 72.0 / dpi);
            page.Height = XUnit.FromPoint(img.Height * 72.0 / dpi);
            using var gfx = XGraphics.FromPdfPage(page);
            gfx.DrawImage(xImg, 0, 0, page.Width.Point, page.Height.Point);
            progress?.Report((i + 1) * 100.0 / Math.Max(1, count));
        }

        outDoc.Save(outputPath);
    }

    public static void SignPdf(string inputPath, string outputPath, int pageIndex, NormRect placement, byte[] signaturePngBytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var doc = PdfReader.Open(inputPath, PdfDocumentOpenMode.Modify);
        if (pageIndex < 0 || pageIndex >= doc.PageCount) throw new ArgumentOutOfRangeException(nameof(pageIndex));
        var page = doc.Pages[pageIndex];
        using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
        using var ms = new MemoryStream(signaturePngBytes);
        using var xImg = XImage.FromStream(ms);
        double x = placement.X * page.Width.Point;
        double y = placement.Y * page.Height.Point;
        double w = placement.W * page.Width.Point;
        double h = placement.H * page.Height.Point;
        gfx.DrawImage(xImg, x, y, w, h);
        doc.Save(outputPath);
    }

    public static List<PdfFormFieldInfo> ReadFormFields(string inputPath)
    {
        var list = new List<PdfFormFieldInfo>();
        using var doc = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import);
        var form = doc.AcroForm;
        if (form == null) return list;

        foreach (var name in form.Fields.Names)
        {
            var field = form.Fields[name];
            if (field == null) continue;
            string type = field is PdfCheckBoxField ? "CheckBox"
                : field is PdfComboBoxField ? "ComboBox"
                : "Text";
            string val = field is PdfCheckBoxField cb ? (cb.Checked ? "true" : "false")
                : field.Value?.ToString() ?? "";
            list.Add(new PdfFormFieldInfo(name, type, val, 0, XRect.Empty));
        }
        return list;
    }

    public static void FillAndFlattenForms(string inputPath, string outputPath, Dictionary<string, string> values, bool flatten)
    {
        WindowsFontResolver.EnsureRegistered();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var doc = PdfReader.Open(inputPath, PdfDocumentOpenMode.Modify);
        var form = doc.AcroForm;
        if (form != null)
        {
            if (form.Elements.ContainsKey("/NeedAppearances"))
                form.Elements["/NeedAppearances"] = new PdfBoolean(true);
            else
                form.Elements.Add("/NeedAppearances", new PdfBoolean(true));

            foreach (var kv in values)
            {
                var field = form.Fields[kv.Key];
                if (field == null) continue;
                if (field is PdfCheckBoxField cb)
                    cb.Checked = kv.Value.Equals("true", StringComparison.OrdinalIgnoreCase);
                else
                    field.Value = new PdfString(kv.Value);
            }

            if (flatten)
            {
                // Draw values directly onto pages based on Widget /Rect, then remove AcroForm
                foreach (var page in doc.Pages)
                {
                    var annots = page.Elements.GetArray("/Annots");
                    if (annots == null) continue;
                    using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                    var font = new XFont("Segoe UI", 10);
                    for (int i = annots.Elements.Count - 1; i >= 0; i--)
                    {
                        if (annots.Elements[i] is PdfReference r && r.Value is PdfDictionary dict &&
                            dict.Elements.GetName("/Subtype") == "/Widget")
                        {
                            string? fieldName = dict.Elements.GetString("/T");
                            var rectArr = dict.Elements.GetArray("/Rect");
                            if (!string.IsNullOrEmpty(fieldName) && values.TryGetValue(fieldName, out var val) && rectArr != null && rectArr.Elements.Count == 4)
                            {
                                double x1 = rectArr.Elements.GetReal(0);
                                double y1 = rectArr.Elements.GetReal(1);
                                double x2 = rectArr.Elements.GetReal(2);
                                double y2 = rectArr.Elements.GetReal(3);
                                double topY = page.Height.Point - y2;
                                double boxH = Math.Abs(y2 - y1);
                                gfx.DrawString(val == "true" ? "✓" : val == "false" ? "" : val, font, XBrushes.Black,
                                    new XRect(x1 + 2, topY + 2, Math.Max(10, x2 - x1 - 4), Math.Max(10, boxH - 4)), XStringFormats.CenterLeft);
                            }
                            annots.Elements.RemoveAt(i);
                        }
                    }
                }
                doc.Internals.Catalog.Elements.Remove("/AcroForm");
            }
        }
        doc.Save(outputPath);
    }

    public static string PdfToWord(string inputPdf, string outputDocx)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputDocx))!);
        var preview = new StringBuilder();

        using var pdf = PdfPigDocument.Open(inputPdf);
        using var wordDoc = WordprocessingDocument.Create(outputDocx, WordprocessingDocumentType.Document);
        var mainPart = wordDoc.AddMainDocumentPart();
        mainPart.Document = new Document(new Body());
        var body = mainPart.Document.Body!;

        foreach (var page in pdf.GetPages())
        {
            var words = page.GetWords().ToList();
            if (words.Count == 0)
            {
                if (!string.IsNullOrWhiteSpace(page.Text))
                {
                    var p = body.AppendChild(new Paragraph(new Run(new Text(page.Text))));
                    preview.AppendLine(page.Text);
                }
                continue;
            }

            // Group words into lines by baseline Y
            var lines = words
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 4.0) * 4.0)
                .OrderByDescending(g => g.Key);

            foreach (var line in lines)
            {
                string text = string.Join(" ", line.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
                if (string.IsNullOrWhiteSpace(text)) continue;

                double avgSize = line.SelectMany(w => w.Letters).Select(l => l.PointSize).DefaultIfEmpty(11).Average();
                var run = new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
                if (avgSize >= 15)
                {
                    run.RunProperties = new RunProperties(new Bold(), new FontSize { Val = ((int)(avgSize * 2)).ToString() });
                }
                body.AppendChild(new Paragraph(run));
                preview.AppendLine(text);
            }

            body.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
        }

        mainPart.Document.Save();
        return preview.ToString();
    }

    public static async Task WordToPdfAsync(string inputDocx, string outputPdf, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.Append("""
        <!DOCTYPE html><html><head><meta charset="utf-8"><style>
        body { font-family: 'Segoe UI', Arial, sans-serif; font-size: 11pt; line-height: 1.5; color: #1a1a1a; margin: 36px 48px; }
        h1 { font-size: 20pt; margin: 16px 0 8px; } h2 { font-size: 16pt; margin: 14px 0 6px; } h3 { font-size: 13pt; margin: 12px 0 4px; }
        p { margin: 0 0 8px; }
        table { border-collapse: collapse; width: 100%; margin: 12px 0; }
        td, th { border: 1px solid #ccc; padding: 6px 8px; text-align: left; }
        </style></head><body>
        """);

        using (var doc = WordprocessingDocument.Open(inputDocx, false))
        {
            var body = doc.MainDocumentPart?.Document.Body;
            if (body != null)
            {
                foreach (var el in body.ChildElements)
                {
                    if (el is Paragraph p)
                    {
                        string styleId = p.ParagraphProperties?.ParagraphStyleId?.Val?.Value ?? "";
                        string tag = styleId.StartsWith("Heading1", StringComparison.OrdinalIgnoreCase) ? "h1"
                            : styleId.StartsWith("Heading2", StringComparison.OrdinalIgnoreCase) ? "h2"
                            : styleId.StartsWith("Heading3", StringComparison.OrdinalIgnoreCase) ? "h3" : "p";

                        sb.Append($"<{tag}>");
                        foreach (var run in p.Elements<Run>())
                        {
                            string txt = WebUtility.HtmlEncode(run.InnerText);
                            var rp = run.RunProperties;
                            if (rp?.Bold != null) txt = $"<strong>{txt}</strong>";
                            if (rp?.Italic != null) txt = $"<em>{txt}</em>";
                            if (rp?.Underline != null) txt = $"<u>{txt}</u>";
                            sb.Append(txt);
                        }
                        sb.AppendLine($"</{tag}>");
                    }
                    else if (el is Table tbl)
                    {
                        sb.AppendLine("<table>");
                        foreach (var row in tbl.Elements<TableRow>())
                        {
                            sb.Append("<tr>");
                            foreach (var cell in row.Elements<TableCell>())
                            {
                                sb.Append($"<td>{WebUtility.HtmlEncode(cell.InnerText)}</td>");
                            }
                            sb.AppendLine("</tr>");
                        }
                        sb.AppendLine("</table>");
                    }
                }
            }
        }

        sb.Append("</body></html>");
        await EdgePdfService.RenderHtmlToPdfAsync(sb.ToString(), outputPdf, ct: ct);
    }

    public static async Task PowerPointToPdfAsync(string inputPptx, string outputPdf, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.Append("""
        <!DOCTYPE html><html><head><meta charset="utf-8"><style>
        @page { size: 1280px 720px; margin: 0; }
        body { margin: 0; font-family: 'Segoe UI', Arial, sans-serif; background: #fff; }
        .slide { width: 1280px; height: 720px; padding: 56px 72px; box-sizing: border-box; page-break-after: always; border-bottom: 1px solid #eee; display: flex; flex-direction: column; justify-content: flex-start; }
        .slide-num { font-size: 12px; color: #888; margin-bottom: 18px; }
        p { font-size: 22px; line-height: 1.45; margin: 8px 0; color: #222; }
        p:first-of-type { font-size: 34px; font-weight: 600; color: #0067c0; margin-bottom: 20px; }
        </style></head><body>
        """);

        using (var ppt = PresentationDocument.Open(inputPptx, false))
        {
            var presPart = ppt.PresentationPart;
            var slideIds = presPart?.Presentation.SlideIdList?.Elements<DocumentFormat.OpenXml.Presentation.SlideId>();
            int idx = 1;
            if (slideIds != null && presPart != null)
            {
                foreach (var sid in slideIds)
                {
                    if (sid.RelationshipId?.Value == null) continue;
                    var slidePart = (SlidePart)presPart.GetPartById(sid.RelationshipId.Value);
                    sb.Append($"<div class='slide'><div class='slide-num'>Slide {idx++}</div>");
                    foreach (var p in slidePart.Slide.Descendants<DocumentFormat.OpenXml.Drawing.Paragraph>())
                    {
                        var txt = p.InnerText.Trim();
                        if (!string.IsNullOrEmpty(txt))
                            sb.Append($"<p>{WebUtility.HtmlEncode(txt)}</p>");
                    }
                    sb.AppendLine("</div>");
                }
            }
        }

        sb.Append("</body></html>");
        await EdgePdfService.RenderHtmlToPdfAsync(sb.ToString(), outputPdf, ct: ct);
    }

    public static async Task ExcelToPdfAsync(string inputXlsx, string outputPdf, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.Append("""
        <!DOCTYPE html><html><head><meta charset="utf-8"><style>
        body { font-family: 'Segoe UI', Arial, sans-serif; font-size: 10pt; margin: 24px; }
        h2 { color: #107C10; margin: 18px 0 8px; page-break-after: avoid; }
        table { border-collapse: collapse; width: 100%; margin-bottom: 24px; }
        th, td { border: 1px solid #d0d0d0; padding: 5px 8px; text-align: left; }
        tr:first-child td { background: #f2f2f2; font-weight: 600; }
        </style></head><body>
        """);

        if (Path.GetExtension(inputXlsx).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            sb.Append($"<h2>{WebUtility.HtmlEncode(Path.GetFileNameWithoutExtension(inputXlsx))}</h2><table>");
            foreach (var row in DevToolsService.ParseCsv(await File.ReadAllTextAsync(inputXlsx, ct)))
            {
                sb.Append("<tr>");
                foreach (var cell in row) sb.Append($"<td>{WebUtility.HtmlEncode(cell)}</td>");
                sb.AppendLine("</tr>");
            }
            sb.AppendLine("</table>");
        }
        else
        {
            using var wb = new XLWorkbook(inputXlsx);
            foreach (var ws in wb.Worksheets)
            {
                sb.Append($"<h2>{WebUtility.HtmlEncode(ws.Name)}</h2><table>");
                var range = ws.RangeUsed();
                if (range != null)
                {
                    foreach (var row in range.Rows())
                    {
                        sb.Append("<tr>");
                        foreach (var cell in row.Cells())
                        {
                            sb.Append($"<td>{WebUtility.HtmlEncode(cell.GetFormattedString())}</td>");
                        }
                        sb.AppendLine("</tr>");
                    }
                }
                sb.AppendLine("</table>");
            }
        }

        sb.Append("</body></html>");
        await EdgePdfService.RenderHtmlToPdfAsync(sb.ToString(), outputPdf, landscape: true, ct: ct);
    }

    public static string MarkdownToHtml(string markdown, string theme = "Light")
    {
        var pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
        string body = Markdown.ToHtml(markdown, pipeline);
        bool dark = theme.Equals("Dark", StringComparison.OrdinalIgnoreCase);
        string bg = dark ? "#1e1e1e" : "#ffffff";
        string fg = dark ? "#e6e6e6" : "#1f2328";
        string codeBg = dark ? "#2d2d2d" : "#f6f8fa";
        string border = dark ? "#444" : "#d0d7de";

        return $$"""
        <!DOCTYPE html><html><head><meta charset="utf-8"><style>
        body { font-family: 'Segoe UI', -apple-system, Arial, sans-serif; line-height: 1.6; color: {{fg}}; background: {{bg}}; max-width: 860px; margin: 36px auto; padding: 0 24px; }
        h1, h2, h3 { border-bottom: 1px solid {{border}}; padding-bottom: 6px; }
        code, pre { font-family: 'Cascadia Mono', Consolas, monospace; background: {{codeBg}}; border-radius: 5px; }
        code { padding: 2px 5px; font-size: 0.9em; }
        pre { padding: 12px 16px; overflow-x: auto; }
        pre code { padding: 0; background: none; }
        blockquote { border-left: 4px solid {{border}}; margin: 12px 0; padding: 4px 14px; opacity: 0.85; }
        table { border-collapse: collapse; width: 100%; margin: 14px 0; }
        th, td { border: 1px solid {{border}}; padding: 6px 10px; text-align: left; }
        </style></head><body>{{body}}</body></html>
        """;
    }

    public static Task MarkdownToPdfAsync(string markdown, string outputPdf, string theme = "Light", CancellationToken ct = default)
        => EdgePdfService.RenderHtmlToPdfAsync(MarkdownToHtml(markdown, theme), outputPdf, ct: ct);

    public static async Task ConvertDocumentAsync(string inputPath, string outputPath, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        string srcExt = Path.GetExtension(inputPath).ToLowerInvariant();
        string dstExt = Path.GetExtension(outputPath).ToLowerInvariant();

        // Extract plain text or markdown
        string plainText = srcExt switch
        {
            ".docx" => NlpSpeechService.ExtractTextFromAnyDocument(inputPath),
            ".pdf" => NlpSpeechService.ExtractTextFromAnyDocument(inputPath),
            _ => await File.ReadAllTextAsync(inputPath, ct)
        };

        if (dstExt == ".pdf")
        {
            if (srcExt == ".docx") await WordToPdfAsync(inputPath, outputPath, ct);
            else if (srcExt == ".md") await MarkdownToPdfAsync(plainText, outputPath, "Light", ct);
            else await EdgePdfService.RenderHtmlToPdfAsync($"<pre style='font-family:Segoe UI;white-space:pre-wrap'>{WebUtility.HtmlEncode(plainText)}</pre>", outputPath, ct: ct);
            return;
        }

        if (dstExt == ".docx")
        {
            using var wordDoc = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document);
            var mainPart = wordDoc.AddMainDocumentPart();
            mainPart.Document = new Document(new Body());
            foreach (var line in plainText.Split('\n'))
                mainPart.Document.Body!.AppendChild(new Paragraph(new Run(new Text(line.TrimEnd('\r')) { Space = SpaceProcessingModeValues.Preserve })));
            mainPart.Document.Save();
            return;
        }

        if (dstExt == ".html")
        {
            string html = srcExt == ".md"
                ? MarkdownToHtml(plainText)
                : $"<!DOCTYPE html><html><meta charset='utf-8'><body><pre style='font-family:Segoe UI;white-space:pre-wrap'>{WebUtility.HtmlEncode(plainText)}</pre></body></html>";
            await File.WriteAllTextAsync(outputPath, html, ct);
            return;
        }

        if (dstExt == ".rtf")
        {
            var rtb = new System.Windows.Controls.RichTextBox();
            rtb.Document.Blocks.Add(new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run(plainText)));
            var range = new System.Windows.Documents.TextRange(rtb.Document.ContentStart, rtb.Document.ContentEnd);
            using var fs = File.Create(outputPath);
            range.Save(fs, System.Windows.DataFormats.Rtf);
            return;
        }

        await File.WriteAllTextAsync(outputPath, plainText, ct);
    }
}
