using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using MetadataExtractor;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Processing.Processors.Quantization;
using ISImage = SixLabors.ImageSharp.Image;
using ISRect = SixLabors.ImageSharp.Rectangle;
using ISResizeMode = SixLabors.ImageSharp.Processing.ResizeMode;

namespace WinToolbox.Services;

public enum RedactionStyle { Blur, Pixelate, SolidBlack }
public enum WatermarkPosition { TopLeft, TopCenter, TopRight, MiddleLeft, Center, MiddleRight, BottomLeft, BottomCenter, BottomRight, Tiled }

public sealed class BgRemoveOptions
{
    public bool PickColorMode { get; set; }
    public bool ContiguousOnly { get; set; } = true;
    public byte TargetR { get; set; } = 255;
    public byte TargetG { get; set; } = 255;
    public byte TargetB { get; set; } = 255;
    public int SeedX { get; set; }
    public int SeedY { get; set; }
    public double Tolerance { get; set; } = 32; // 0..100
    public int Feather { get; set; } = 2;       // 0..8
}

public static class ImageProcessingService
{
    public static async Task<Image<Rgba32>> LoadImageAsync(string path)
    {
        try
        {
            return await ISImage.LoadAsync<Rgba32>(path);
        }
        catch
        {
            // Fallback to Windows Imaging Component (supports HEIC/HEIF/AVIF/RAW/ICO)
            var png = await WinRtVisionService.DecodeAnyImageViaWicToPngBytesAsync(path);
            return ISImage.Load<Rgba32>(png);
        }
    }

    public static async Task SaveImageAsync(Image<Rgba32> img, string outputPath, string? formatExt = null, int quality = 90, bool quantizePng = false)
    {
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        string ext = (formatExt ?? Path.GetExtension(outputPath)).TrimStart('.').ToLowerInvariant();

        switch (ext)
        {
            case "jpg":
            case "jpeg":
                await img.SaveAsJpegAsync(outputPath, new JpegEncoder { Quality = Math.Clamp(quality, 1, 100) });
                break;
            case "webp":
                await img.SaveAsWebpAsync(outputPath, new WebpEncoder { Quality = Math.Clamp(quality, 1, 100) });
                break;
            case "bmp":
                await img.SaveAsBmpAsync(outputPath, new BmpEncoder());
                break;
            case "tif":
            case "tiff":
                await img.SaveAsTiffAsync(outputPath, new TiffEncoder());
                break;
            case "gif":
                await img.SaveAsGifAsync(outputPath, new GifEncoder());
                break;
            case "ico":
                await SaveAsIcoAsync(img, outputPath);
                break;
            default:
                var pngEnc = quantizePng
                    ? new PngEncoder { ColorType = PngColorType.Palette, Quantizer = new OctreeQuantizer(new QuantizerOptions { MaxColors = 256 }), CompressionLevel = PngCompressionLevel.BestCompression }
                    : new PngEncoder { CompressionLevel = PngCompressionLevel.DefaultCompression };
                await img.SaveAsPngAsync(outputPath, pngEnc);
                break;
        }
    }

    private static async Task SaveAsIcoAsync(Image<Rgba32> src, string outputPath)
    {
        using var clone = src.Clone(c => c.Resize(new ResizeOptions
        {
            Size = new SixLabors.ImageSharp.Size(256, 256),
            Mode = ISResizeMode.Max
        }));
        using var pngMs = new MemoryStream();
        await clone.SaveAsPngAsync(pngMs);
        var pngBytes = pngMs.ToArray();

        using var fs = File.Create(outputPath);
        using var bw = new BinaryWriter(fs);
        bw.Write((ushort)0); // reserved
        bw.Write((ushort)1); // ICO type
        bw.Write((ushort)1); // 1 image
        bw.Write((byte)(clone.Width >= 256 ? 0 : clone.Width));
        bw.Write((byte)(clone.Height >= 256 ? 0 : clone.Height));
        bw.Write((byte)0);   // palette
        bw.Write((byte)0);   // reserved
        bw.Write((ushort)1); // planes
        bw.Write((ushort)32);// bpp
        bw.Write((uint)pngBytes.Length);
        bw.Write((uint)22);  // offset
        bw.Write(pngBytes);
    }

    public static async Task<(long Before, long After)> ConvertOrCompressAsync(
        string inputPath, string outputPath, string format, int quality, bool quantizePng = false)
    {
        long before = new FileInfo(inputPath).Length;
        using var img = await LoadImageAsync(inputPath);
        await SaveImageAsync(img, outputPath, format, quality, quantizePng);
        long after = new FileInfo(outputPath).Length;
        return (before, after);
    }

    public static async Task ResizeAsync(string inputPath, string outputPath, int width, int height, bool keepAspect)
    {
        using var img = await LoadImageAsync(inputPath);
        img.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new SixLabors.ImageSharp.Size(width, height),
            Mode = keepAspect ? ISResizeMode.Max : ISResizeMode.Stretch,
            Sampler = KnownResamplers.Lanczos3
        }));
        await SaveImageAsync(img, outputPath);
    }

    public static async Task RotateFlipAsync(string inputPath, string outputPath, float angleDeg, bool flipH, bool flipV)
    {
        using var img = await LoadImageAsync(inputPath);
        img.Mutate(ctx =>
        {
            if (Math.Abs(angleDeg) > 0.01f) ctx.Rotate(angleDeg);
            if (flipH) ctx.Flip(FlipMode.Horizontal);
            if (flipV) ctx.Flip(FlipMode.Vertical);
        });
        await SaveImageAsync(img, outputPath);
    }

    public static List<(string Directory, string Tag, string Value)> ReadMetadata(string path)
    {
        var list = new List<(string, string, string)>();
        var dirs = ImageMetadataReader.ReadMetadata(path);
        foreach (var d in dirs)
        {
            foreach (var t in d.Tags)
            {
                list.Add((d.Name, t.Name, t.Description ?? ""));
            }
        }
        return list;
    }

    public static async Task StripMetadataAsync(string inputPath, string outputPath)
    {
        using var img = await LoadImageAsync(inputPath);
        img.Metadata.ExifProfile = null;
        img.Metadata.IptcProfile = null;
        img.Metadata.XmpProfile = null;
        await SaveImageAsync(img, outputPath);
    }

    public static async Task ApplyRedactionsAsync(
        string inputPath, string outputPath, IEnumerable<System.Windows.Rect> pixelRects, RedactionStyle style, int strength = 18)
    {
        using var img = await LoadImageAsync(inputPath);
        foreach (var r in pixelRects)
        {
            int x = Math.Clamp((int)Math.Round(r.X), 0, img.Width - 1);
            int y = Math.Clamp((int)Math.Round(r.Y), 0, img.Height - 1);
            int w = Math.Clamp((int)Math.Round(r.Width), 1, img.Width - x);
            int h = Math.Clamp((int)Math.Round(r.Height), 1, img.Height - y);
            var rect = new ISRect(x, y, w, h);

            if (style == RedactionStyle.SolidBlack)
            {
                for (int py = y; py < y + h; py++)
                    for (int px = x; px < x + w; px++)
                        img[px, py] = new Rgba32(0, 0, 0, 255);
            }
            else
            {
                img.Mutate(ctx =>
                {
                    if (style == RedactionStyle.Pixelate)
                        ctx.Pixelate(Math.Max(4, strength), rect);
                    else
                        ctx.GaussianBlur(Math.Max(3f, strength), rect);
                });
            }
        }
        await SaveImageAsync(img, outputPath);
    }

    public static string BgAiModelPath => Path.Combine(NlpSpeechService.ModelsDirectory, "u2netp.onnx");

    public static bool IsBgAiModelDownloaded() => File.Exists(BgAiModelPath) && new FileInfo(BgAiModelPath).Length > 1_000_000;

    public static async Task<string> DownloadBgAiModelAsync(IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (IsBgAiModelDownloaded()) { progress?.Report(100); return BgAiModelPath; }
        string tmp = BgAiModelPath + ".downloading";
        string[] urls =
        {
            "https://github.com/danielgatis/rembg/releases/download/v0.0.0/u2netp.onnx",
            "https://huggingface.co/datasets/KenjieDec/RemBG/resolve/main/u2netp.onnx"
        };

        Exception? lastErr = null;
        foreach (var url in urls)
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
                using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1;
                await using (var src = await resp.Content.ReadAsStreamAsync(ct))
                await using (var dst = File.Create(tmp))
                {
                    var buf = new byte[65536];
                    long read = 0;
                    int n;
                    while ((n = await src.ReadAsync(buf, ct)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, n), ct);
                        read += n;
                        if (total > 0) progress?.Report(Math.Clamp(read * 100.0 / total, 0, 99));
                    }
                }
                File.Move(tmp, BgAiModelPath, true);
                progress?.Report(100);
                return BgAiModelPath;
            }
            catch (Exception ex) { lastErr = ex; }
        }
        throw new InvalidOperationException($"Could not download AI cutout model: {lastErr?.Message}", lastErr);
    }

    private static InferenceSession? _bgAiSession;
    private static readonly object _bgAiLock = new();

    public static Image<Rgba32> RemoveBackgroundAi(Image<Rgba32> src, string onnxPath, int feather = 1)
    {
        const int sz = 320;
        // Letterbox into 320x320 preserving aspect ratio so small/non-square images stay sharp
        double scale = Math.Min((double)sz / src.Width, (double)sz / src.Height);
        int rw = Math.Clamp((int)Math.Round(src.Width * scale), 1, sz);
        int rh = Math.Clamp((int)Math.Round(src.Height * scale), 1, sz);
        int offX = (sz - rw) / 2;
        int offY = (sz - rh) / 2;

        // Pad with average corner color
        var c0 = src[0, 0];
        var c1 = src[src.Width - 1, 0];
        var c2 = src[0, src.Height - 1];
        var c3 = src[src.Width - 1, src.Height - 1];
        var padColor = new Rgba32(
            (byte)((c0.R + c1.R + c2.R + c3.R) / 4),
            (byte)((c0.G + c1.G + c2.G + c3.G) / 4),
            (byte)((c0.B + c1.B + c2.B + c3.B) / 4), 255);

        using var canvas = new Image<Rgba32>(sz, sz, padColor);
        using var scaled = src.Clone(c => c.Resize(new ResizeOptions { Size = new SixLabors.ImageSharp.Size(rw, rh), Mode = ISResizeMode.Stretch, Sampler = KnownResamplers.Bicubic }));
        canvas.Mutate(c => c.DrawImage(scaled, new SixLabors.ImageSharp.Point(offX, offY), 1f));

        var input = new DenseTensor<float>(new[] { 1, 3, sz, sz });
        float[] mean = { 0.485f, 0.456f, 0.406f };
        float[] std = { 0.229f, 0.224f, 0.225f };
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                var p = canvas[x, y];
                input[0, 0, y, x] = (p.R / 255f - mean[0]) / std[0];
                input[0, 1, y, x] = (p.G / 255f - mean[1]) / std[1];
                input[0, 2, y, x] = (p.B / 255f - mean[2]) / std[2];
            }
        }

        float[] mask320 = new float[sz * sz];
        lock (_bgAiLock)
        {
            _bgAiSession ??= new InferenceSession(onnxPath);
            string inputName = _bgAiSession.InputMetadata.Keys.First();
            using var results = _bgAiSession.Run(new[] { NamedOnnxValue.CreateFromTensor(inputName, input) });
            var outTensor = results.First().AsTensor<float>();
            float min = float.MaxValue, max = float.MinValue;
            int idx = 0;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float v = outTensor[0, 0, y, x];
                    if (v < min) min = v;
                    if (v > max) max = v;
                    mask320[idx++] = v;
                }
            }
            float range = Math.Max(1e-6f, max - min);
            for (int i = 0; i < mask320.Length; i++)
                mask320[i] = Math.Clamp((mask320[i] - min) / range, 0f, 1f);
        }

        using var maskImg = new Image<L8>(sz, sz);
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
                maskImg[x, y] = new L8((byte)Math.Clamp(mask320[y * sz + x] * 255f, 0, 255));

        float blur = Math.Min(src.Width, src.Height) < 120 ? 0f : feather * 0.55f;
        maskImg.Mutate(c =>
        {
            c.Crop(new ISRect(offX, offY, rw, rh));
            c.Resize(new ResizeOptions { Size = new SixLabors.ImageSharp.Size(src.Width, src.Height), Mode = ISResizeMode.Stretch, Sampler = KnownResamplers.Bicubic });
            if (blur > 0.1f) c.GaussianBlur(blur);
        });

        var dst = src.Clone();
        for (int y = 0; y < dst.Height; y++)
        {
            for (int x = 0; x < dst.Width; x++)
            {
                var p = dst[x, y];
                byte m = maskImg[x, y].PackedValue;
                byte alpha;
                if (m < 45) alpha = 0;
                else if (m > 210) alpha = 255;
                else alpha = (byte)((m - 45) * 255 / (210 - 45));
                p.A = (byte)((p.A * alpha) / 255);
                dst[x, y] = p;
            }
        }
        return dst;
    }

    public static Image<Rgba32> RemoveBackground(Image<Rgba32> src, BgRemoveOptions opts)
    {
        var dst = src.Clone();
        int w = dst.Width, h = dst.Height;
        // Perceptual weighted color distance scale
        double tolDist = opts.Tolerance * 4.8;
        double localStepMax = Math.Max(18.0, tolDist * 0.42);

        var targets = new List<(byte R, byte G, byte B)>();
        if (opts.PickColorMode)
        {
            targets.Add((opts.TargetR, opts.TargetG, opts.TargetB));
        }
        else
        {
            // On small images (<256px), sample only the 1px outer perimeter so tight-cropped subjects aren't sampled
            var samples = new List<(int R, int G, int B)>();
            bool isSmall = Math.Min(w, h) < 256;
            int bandX = isSmall ? 1 : Math.Max(2, w / 25);
            int bandY = isSmall ? 1 : Math.Max(2, h / 25);
            int stepX = Math.Max(1, w / 48);
            int stepY = Math.Max(1, h / 48);
            for (int y = 0; y < bandY; y += Math.Max(1, bandY / 3))
            {
                for (int x = 0; x < w; x += stepX)
                {
                    var p1 = dst[x, y];
                    var p2 = dst[x, h - 1 - y];
                    if (p1.A >= 20) samples.Add((p1.R, p1.G, p1.B));
                    if (p2.A >= 20) samples.Add((p2.R, p2.G, p2.B));
                }
            }
            for (int x = 0; x < bandX; x += Math.Max(1, bandX / 3))
            {
                for (int y = 0; y < h; y += stepY)
                {
                    var p1 = dst[x, y];
                    var p2 = dst[w - 1 - x, y];
                    if (p1.A >= 20) samples.Add((p1.R, p1.G, p1.B));
                    if (p2.A >= 20) samples.Add((p2.R, p2.G, p2.B));
                }
            }
            var buckets = samples
                .GroupBy(s => ((s.R >> 4) << 8) | ((s.G >> 4) << 4) | (s.B >> 4))
                .OrderByDescending(g => g.Count())
                .Take(8);
            foreach (var b in buckets)
            {
                targets.Add((
                    (byte)b.Average(p => p.R),
                    (byte)b.Average(p => p.G),
                    (byte)b.Average(p => p.B)));
            }
        }

        static double PerceptualDist(byte r1, byte g1, byte b1, byte r2, byte g2, byte b2)
        {
            double rMean = (r1 + r2) * 0.5;
            double dr = r1 - r2, dg = g1 - g2, db = b1 - b2;
            return Math.Sqrt((2.0 + rMean / 256.0) * dr * dr + 4.0 * dg * dg + (2.0 + (255.0 - rMean) / 256.0) * db * db) * 0.58;
        }

        double ColorDist(Rgba32 p)
        {
            double best = double.MaxValue;
            foreach (var t in targets)
            {
                double d = PerceptualDist(p.R, p.G, p.B, t.R, t.G, t.B);
                if (d < best) best = d;
            }
            return best;
        }

        var isBg = new bool[w * h];
        bool useFlood = !opts.PickColorMode || opts.ContiguousOnly;

        if (useFlood)
        {
            var visited = new bool[w * h];
            var queue = new Queue<int>();

            void TrySeed(int x, int y)
            {
                if (x < 0 || x >= w || y < 0 || y >= h) return;
                int idx = y * w + x;
                if (visited[idx]) return;
                visited[idx] = true;
                var px = dst[x, y];
                if (px.A < 20 || ColorDist(px) <= tolDist * 1.15)
                {
                    isBg[idx] = true;
                    queue.Enqueue(idx);
                }
            }

            if (opts.PickColorMode && opts.SeedX >= 0 && opts.SeedX < w && opts.SeedY >= 0 && opts.SeedY < h)
            {
                TrySeed(opts.SeedX, opts.SeedY);
            }
            else
            {
                for (int x = 0; x < w; x++) { TrySeed(x, 0); TrySeed(x, h - 1); }
                for (int y = 0; y < h; y++) { TrySeed(0, y); TrySeed(w - 1, y); }
            }

            void TryStep(int nx, int ny, Rgba32 fromPx)
            {
                if (nx < 0 || nx >= w || ny < 0 || ny >= h) return;
                int nIdx = ny * w + nx;
                if (visited[nIdx]) return;
                var np = dst[nx, ny];
                double dTarget = ColorDist(np);
                double dLocal = PerceptualDist(fromPx.R, fromPx.G, fromPx.B, np.R, np.G, np.B);
                if (np.A < 20 || dTarget <= tolDist || (dTarget <= tolDist * 1.65 && dLocal <= localStepMax))
                {
                    visited[nIdx] = true;
                    isBg[nIdx] = true;
                    queue.Enqueue(nIdx);
                }
            }

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                int x = idx % w, y = idx / w;
                var cur = dst[x, y];
                TryStep(x + 1, y, cur);
                TryStep(x - 1, y, cur);
                TryStep(x, y + 1, cur);
                TryStep(x, y - 1, cur);
            }
        }
        else
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (ColorDist(dst[x, y]) <= tolDist)
                        isBg[y * w + x] = true;
        }

        // Apply transparency + soft edge feathering
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                if (isBg[idx])
                {
                    var p = dst[x, y];
                    p.A = 0;
                    dst[x, y] = p;
                }
                else if (opts.Feather > 0)
                {
                    int bgNeighbors = 0;
                    int total = 0;
                    int maxRad = Math.Min(w, h) < 120 ? 1 : 3;
                    int rad = Math.Min(maxRad, opts.Feather);
                    for (int dy = -rad; dy <= rad; dy++)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= h) continue;
                        for (int dx = -rad; dx <= rad; dx++)
                        {
                            int nx = x + dx;
                            if (nx < 0 || nx >= w) continue;
                            total++;
                            if (isBg[ny * w + nx]) bgNeighbors++;
                        }
                    }
                    if (bgNeighbors > 0)
                    {
                        double ratio = 1.0 - (bgNeighbors / (double)total) * 0.78;
                        var p = dst[x, y];
                        p.A = (byte)Math.Clamp(p.A * ratio, 0, 255);
                        dst[x, y] = p;
                    }
                }
            }
        }

        return dst;
    }

    public static BitmapSource ImageSharpToBitmapSource(Image<Rgba32> img)
    {
        using var ms = new MemoryStream();
        img.SaveAsPng(ms);
        ms.Position = 0;
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.StreamSource = ms;
        bi.EndInit();
        bi.Freeze();
        return bi;
    }

    public static BitmapSource RenderBeautifiedScreenshot(
        BitmapSource source,
        System.Windows.Media.Brush background,
        double padding,
        double cornerRadius,
        double shadowRadius,
        int frameStyle /* 0=none, 1=macOS dots, 2=Windows 11 */)
    {
        double imgW = source.PixelWidth;
        double imgH = source.PixelHeight;
        double headerH = frameStyle > 0 ? Math.Max(28, imgW * 0.028) : 0;
        double cardW = imgW;
        double cardH = imgH + headerH;
        double totalW = Math.Round(cardW + padding * 2);
        double totalH = Math.Round(cardH + padding * 2);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(background, null, new System.Windows.Rect(0, 0, totalW, totalH));

            // Shadow card
            if (shadowRadius > 0)
            {
                var shadowVisual = new ContainerVisual();
                shadowVisual.Effect = new DropShadowEffect
                {
                    BlurRadius = shadowRadius,
                    ShadowDepth = shadowRadius * 0.3,
                    Opacity = 0.45,
                    Color = Colors.Black
                };
                var innerDv = new DrawingVisual();
                using (var idc = innerDv.RenderOpen())
                {
                    idc.DrawRoundedRectangle(System.Windows.Media.Brushes.Black, null,
                        new System.Windows.Rect(padding, padding, cardW, cardH), cornerRadius, cornerRadius);
                }
                // Render shadow directly with layered soft rects for crisp headless rendering without visual tree
                for (int i = 4; i >= 1; i--)
                {
                    double spread = i * (shadowRadius * 0.22);
                    byte alpha = (byte)(28 / i);
                    var sb = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, 0, 0, 0));
                    dc.DrawRoundedRectangle(sb, null,
                        new System.Windows.Rect(padding - spread * 0.4, padding + spread * 0.35, cardW + spread * 0.8, cardH + spread * 0.8),
                        cornerRadius + spread * 0.3, cornerRadius + spread * 0.3);
                }
            }

            var clip = new RectangleGeometry(new System.Windows.Rect(padding, padding, cardW, cardH), cornerRadius, cornerRadius);
            dc.PushClip(clip);

            if (frameStyle > 0)
            {
                dc.DrawRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(243, 243, 243)),
                    null, new System.Windows.Rect(padding, padding, cardW, headerH));
                if (frameStyle == 1)
                {
                    double r = headerH * 0.2;
                    double cy = padding + headerH / 2;
                    dc.DrawEllipse(new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 95, 86)), null, new System.Windows.Point(padding + headerH * 0.6, cy), r, r);
                    dc.DrawEllipse(new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 189, 46)), null, new System.Windows.Point(padding + headerH * 1.2, cy), r, r);
                    dc.DrawEllipse(new SolidColorBrush(System.Windows.Media.Color.FromRgb(39, 201, 63)), null, new System.Windows.Point(padding + headerH * 1.8, cy), r, r);
                }
                else
                {
                    double cy = padding + headerH / 2;
                    var pen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(80, 80, 80)), 1.4);
                    dc.DrawLine(pen, new System.Windows.Point(padding + cardW - 60, cy), new System.Windows.Point(padding + cardW - 50, cy));
                    dc.DrawRectangle(null, pen, new System.Windows.Rect(padding + cardW - 40, cy - 5, 9, 9));
                    dc.DrawLine(pen, new System.Windows.Point(padding + cardW - 20, cy - 5), new System.Windows.Point(padding + cardW - 11, cy + 4));
                    dc.DrawLine(pen, new System.Windows.Point(padding + cardW - 11, cy - 5), new System.Windows.Point(padding + cardW - 20, cy + 4));
                }
            }

            dc.DrawImage(source, new System.Windows.Rect(padding, padding + headerH, imgW, imgH));
            dc.Pop();
        }

        var rtb = new RenderTargetBitmap((int)totalW, (int)totalH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    public static BitmapSource RenderWatermark(
        BitmapSource source,
        string? text,
        System.Windows.Media.Color textColor,
        double fontSize,
        BitmapSource? logo,
        double opacity,
        double rotationDeg,
        WatermarkPosition position)
    {
        double w = source.PixelWidth;
        double h = source.PixelHeight;
        var dv = new DrawingVisual();

        using (var dc = dv.RenderOpen())
        {
            dc.DrawImage(source, new System.Windows.Rect(0, 0, w, h));
            dc.PushOpacity(Math.Clamp(opacity, 0.05, 1.0));

            FormattedText? ft = null;
            double markW = 0, markH = 0;
            if (!string.IsNullOrEmpty(text))
            {
                ft = new FormattedText(
                    text,
                    System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    new Typeface(new System.Windows.Media.FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                    fontSize,
                    new SolidColorBrush(textColor),
                    1.0);
                markW = ft.Width;
                markH = ft.Height;
            }
            else if (logo != null)
            {
                double scale = Math.Min(1.0, (w * 0.25) / Math.Max(1, logo.PixelWidth));
                markW = logo.PixelWidth * scale;
                markH = logo.PixelHeight * scale;
            }

            void DrawAt(double cx, double cy)
            {
                dc.PushTransform(new RotateTransform(rotationDeg, cx, cy));
                if (ft != null)
                    dc.DrawText(ft, new System.Windows.Point(cx - markW / 2, cy - markH / 2));
                else if (logo != null)
                    dc.DrawImage(logo, new System.Windows.Rect(cx - markW / 2, cy - markH / 2, markW, markH));
                dc.Pop();
            }

            if (position == WatermarkPosition.Tiled)
            {
                double stepX = Math.Max(120, markW + 80);
                double stepY = Math.Max(100, markH + 70);
                for (double y = stepY / 2; y < h; y += stepY)
                    for (double x = stepX / 2; x < w; x += stepX)
                        DrawAt(x, y);
            }
            else
            {
                double margin = Math.Max(20, Math.Min(w, h) * 0.04);
                double cx = position switch
                {
                    WatermarkPosition.TopLeft or WatermarkPosition.MiddleLeft or WatermarkPosition.BottomLeft => margin + markW / 2,
                    WatermarkPosition.TopRight or WatermarkPosition.MiddleRight or WatermarkPosition.BottomRight => w - margin - markW / 2,
                    _ => w / 2
                };
                double cy = position switch
                {
                    WatermarkPosition.TopLeft or WatermarkPosition.TopCenter or WatermarkPosition.TopRight => margin + markH / 2,
                    WatermarkPosition.BottomLeft or WatermarkPosition.BottomCenter or WatermarkPosition.BottomRight => h - margin - markH / 2,
                    _ => h / 2
                };
                DrawAt(cx, cy);
            }

            dc.Pop();
        }

        var rtb = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    public static System.Drawing.Bitmap StitchScrollingFrames(List<System.Drawing.Bitmap> frames)
    {
        if (frames.Count == 0) throw new ArgumentException("No frames captured.");
        if (frames.Count == 1) return (System.Drawing.Bitmap)frames[0].Clone();

        int w = frames[0].Width;
        int h = frames[0].Height;
        int sampleXStart = (int)(w * 0.15);
        int sampleXEnd = (int)(w * 0.75);
        int stepX = Math.Max(1, (sampleXEnd - sampleXStart) / 40);

        // Compute per-frame slice heights
        var slices = new List<(int FrameIdx, int StartY, int Height)> { (0, 0, h) };

        for (int i = 1; i < frames.Count; i++)
        {
            var prev = frames[i - 1];
            var cur = frames[i];
            int bestOverlap = 0;
            double bestScore = double.MaxValue;

            int minOverlap = Math.Max(12, h / 12);
            int maxOverlap = (int)(h * 0.85);
            int bandRows = Math.Min(40, minOverlap);

            for (int overlap = minOverlap; overlap <= maxOverlap; overlap += 2)
            {
                long diff = 0;
                int count = 0;
                int prevStart = h - overlap;
                for (int r = 0; r < bandRows; r += 2)
                {
                    for (int x = sampleXStart; x < sampleXEnd; x += stepX)
                    {
                        var c1 = prev.GetPixel(x, prevStart + r);
                        var c2 = cur.GetPixel(x, r);
                        diff += Math.Abs(c1.R - c2.R) + Math.Abs(c1.G - c2.G) + Math.Abs(c1.B - c2.B);
                        count++;
                    }
                }
                double avg = diff / (double)Math.Max(1, count);
                if (avg < bestScore)
                {
                    bestScore = avg;
                    bestOverlap = overlap;
                }
            }

            if (bestScore > 25 && bestOverlap < minOverlap) bestOverlap = 0;
            int appendH = h - bestOverlap;
            if (appendH > 6)
                slices.Add((i, bestOverlap, appendH));
        }

        int totalH = slices.Sum(s => s.Height);
        var result = new System.Drawing.Bitmap(w, totalH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = System.Drawing.Graphics.FromImage(result);
        int curY = 0;
        foreach (var s in slices)
        {
            g.DrawImage(frames[s.FrameIdx],
                new System.Drawing.Rectangle(0, curY, w, s.Height),
                new System.Drawing.Rectangle(0, s.StartY, w, s.Height),
                System.Drawing.GraphicsUnit.Pixel);
            curY += s.Height;
        }
        return result;
    }

    public static void SaveBitmapSourceToPng(BitmapSource bmp, string outputPath)
    {
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(outputPath);
        enc.Save(fs);
    }

    public static BitmapSource LoadBitmapSource(string path)
    {
        using var img = LoadImageAsync(path).GetAwaiter().GetResult();
        return ImageSharpToBitmapSource(img);
    }

    public static async Task<BitmapSource> LoadBitmapSourceAsync(string path)
    {
        using var img = await LoadImageAsync(path);
        return await Task.Run(() => ImageSharpToBitmapSource(img));
    }

    public static Image<Rgba32> CreateScaledProxy(Image<Rgba32> src, int maxEdge = 900)
    {
        if (src.Width <= maxEdge && src.Height <= maxEdge) return src.Clone();
        return src.Clone(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new SixLabors.ImageSharp.Size(maxEdge, maxEdge),
            Mode = ISResizeMode.Max,
            Sampler = KnownResamplers.Triangle
        }));
    }
}
