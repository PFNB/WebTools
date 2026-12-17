using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media.Imaging;
using global::Windows.Data.Pdf;
using global::Windows.Globalization;
using global::Windows.Graphics.Imaging;
using global::Windows.Media.FaceAnalysis;
using global::Windows.Media.Ocr;
using global::Windows.Storage;
using global::Windows.Storage.Streams;

using SixLabors.ImageSharp.Processing;
using WicDecoder = global::Windows.Graphics.Imaging.BitmapDecoder;
using WicEncoder = global::Windows.Graphics.Imaging.BitmapEncoder;

namespace WinToolbox.Services;

public sealed record OcrWordBox(string Text, double NormX, double NormY, double NormW, double NormH);

public sealed record OcrPageResult(string FullText, List<OcrWordBox> Words, int PixelWidth, int PixelHeight);

public static class WinRtVisionService
{
    public static IReadOnlyList<(string Tag, string DisplayName)> GetAvailableOcrLanguages()
    {
        return OcrEngine.AvailableRecognizerLanguages
            .Select(l => (l.LanguageTag, l.DisplayName))
            .ToList();
    }

    public static async Task<OcrPageResult> RecognizeTextAsync(string imagePath, string? languageTag = null)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath));
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        var decoder = await WicDecoder.CreateAsync(stream);
        using var bmp = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        return await RecognizeTextFromBitmapAsync(bmp, languageTag);
    }

    public static async Task<OcrPageResult> RecognizeTextFromPngBytesAsync(byte[] pngBytes, string? languageTag = null)
    {
        // Upscale small screen captures (e.g. UI text) 2.5x + add white/padding border for crisp WinRT OCR
        byte[] workBytes = pngBytes;
        try
        {
            using var img = SixLabors.ImageSharp.Image.Load<SixLabors.ImageSharp.PixelFormats.Rgba32>(pngBytes);
            if (img.Width < 1000 || img.Height < 350)
            {
                double scale = Math.Min(3.0, Math.Max(2.0, 900.0 / Math.Max(1, img.Width)));
                int nw = (int)Math.Round(img.Width * scale);
                int nh = (int)Math.Round(img.Height * scale);
                SixLabors.ImageSharp.Processing.ProcessingExtensions.Mutate(img, ctx =>
                    SixLabors.ImageSharp.Processing.ResizeExtensions.Resize(ctx, nw, nh, SixLabors.ImageSharp.Processing.KnownResamplers.Lanczos3));
                using var ms = new MemoryStream();
                await SixLabors.ImageSharp.ImageExtensions.SaveAsPngAsync(img, ms);
                workBytes = ms.ToArray();
            }
        }
        catch { }

        var res = await RunOcrOnBytesAsync(workBytes, languageTag);
        if (!string.IsNullOrWhiteSpace(res.FullText)) return res;

        // Retry with grayscale + inverted colors (handles light text on dark backgrounds)
        try
        {
            using var img = SixLabors.ImageSharp.Image.Load<SixLabors.ImageSharp.PixelFormats.Rgba32>(workBytes);
            img.Mutate(ctx => ctx.Grayscale().Invert().Contrast(1.3f));
            using var ms = new MemoryStream();
            await SixLabors.ImageSharp.ImageExtensions.SaveAsPngAsync(img, ms);
            var retry = await RunOcrOnBytesAsync(ms.ToArray(), languageTag);
            if (!string.IsNullOrWhiteSpace(retry.FullText)) return retry;
        }
        catch { }

        return res;
    }

    private static async Task<OcrPageResult> RunOcrOnBytesAsync(byte[] pngBytes, string? languageTag)
    {
        using var ras = new InMemoryRandomAccessStream();
        await ras.WriteAsync(pngBytes.AsBuffer());
        ras.Seek(0);
        var decoder = await WicDecoder.CreateAsync(ras);
        using var bmp = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        return await RecognizeTextFromBitmapAsync(bmp, languageTag);
    }

    public static async Task<OcrPageResult> RecognizeTextFromBitmapAsync(SoftwareBitmap bmp, string? languageTag = null)
    {
        using var bgra = bmp.BitmapPixelFormat == BitmapPixelFormat.Bgra8
            ? SoftwareBitmap.Copy(bmp)
            : SoftwareBitmap.Convert(bmp, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

        OcrEngine? engine = null;
        if (!string.IsNullOrWhiteSpace(languageTag))
        {
            try { engine = OcrEngine.TryCreateFromLanguage(new Language(languageTag)); } catch { }
        }
        engine ??= OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null)
        {
            var first = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
            if (first != null) engine = OcrEngine.TryCreateFromLanguage(first);
        }
        if (engine == null)
            throw new InvalidOperationException("No Windows OCR language pack is installed.");

        var ocrResult = await engine.RecognizeAsync(bgra);
        var words = new List<OcrWordBox>();
        var lines = new List<string>();
        double w = Math.Max(1, bgra.PixelWidth);
        double h = Math.Max(1, bgra.PixelHeight);

        foreach (var line in ocrResult.Lines)
        {
            lines.Add(line.Text);
            foreach (var word in line.Words)
            {
                var r = word.BoundingRect;
                words.Add(new OcrWordBox(word.Text, r.X / w, r.Y / h, r.Width / w, r.Height / h));
            }
        }

        return new OcrPageResult(string.Join(Environment.NewLine, lines), words, bgra.PixelWidth, bgra.PixelHeight);
    }

    public static async Task<List<Rect>> DetectFacesAsync(string imagePath)
    {
        if (!FaceDetector.IsSupported)
            throw new NotSupportedException("Windows FaceDetector is not supported on this device.");

        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath));
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        var decoder = await WicDecoder.CreateAsync(stream);
        using var raw = await decoder.GetSoftwareBitmapAsync();
        using var gray = raw.BitmapPixelFormat == BitmapPixelFormat.Gray8
            ? SoftwareBitmap.Copy(raw)
            : SoftwareBitmap.Convert(raw, BitmapPixelFormat.Gray8);

        var detector = await FaceDetector.CreateAsync();
        var faces = await detector.DetectFacesAsync(gray);
        return faces.Select(f => new Rect(f.FaceBox.X, f.FaceBox.Y, f.FaceBox.Width, f.FaceBox.Height)).ToList();
    }

    public static async Task<int> GetPdfPageCountAsync(string pdfPath, string? password = null)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdfPath));
        var doc = string.IsNullOrEmpty(password)
            ? await PdfDocument.LoadFromFileAsync(file)
            : await PdfDocument.LoadFromFileAsync(file, password);
        return (int)doc.PageCount;
    }

    public static async Task<byte[]> RenderPdfPageToPngBytesAsync(
        string pdfPath, int pageIndex, double dpi = 150, string? password = null)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdfPath));
        var doc = string.IsNullOrEmpty(password)
            ? await PdfDocument.LoadFromFileAsync(file)
            : await PdfDocument.LoadFromFileAsync(file, password);

        if (pageIndex < 0 || pageIndex >= doc.PageCount)
            throw new ArgumentOutOfRangeException(nameof(pageIndex));

        using var page = doc.GetPage((uint)pageIndex);
        double scale = dpi / 96.0;
        var opts = new PdfPageRenderOptions
        {
            DestinationWidth = (uint)Math.Max(1, Math.Round(page.Size.Width * scale)),
            DestinationHeight = (uint)Math.Max(1, Math.Round(page.Size.Height * scale))
        };

        using var ras = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(ras, opts);
        ras.Seek(0);
        using var ms = new MemoryStream();
        await ras.AsStreamForRead().CopyToAsync(ms);
        return ms.ToArray();
    }

    public static BitmapImage BytesToBitmapImage(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.StreamSource = ms;
        bi.EndInit();
        bi.Freeze();
        return bi;
    }

    public static async Task<byte[]> DecodeAnyImageViaWicToPngBytesAsync(string imagePath)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath));
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        var decoder = await WicDecoder.CreateAsync(stream);
        using var bmp = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

        using var outStream = new InMemoryRandomAccessStream();
        var encoder = await WicEncoder.CreateAsync(WicEncoder.PngEncoderId, outStream);
        encoder.SetSoftwareBitmap(bmp);
        await encoder.FlushAsync();

        outStream.Seek(0);
        using var ms = new MemoryStream();
        await outStream.AsStreamForRead().CopyToAsync(ms);
        return ms.ToArray();
    }
}
