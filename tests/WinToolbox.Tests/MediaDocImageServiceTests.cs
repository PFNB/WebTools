using System.IO;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using UglyToad.PdfPig;
using WinToolbox.Services;
using Xunit;
using PdfSharpDocument = PdfSharp.Pdf.PdfDocument;

namespace WinToolbox.Tests;

public class MediaDocImageServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"wtb_media_{Guid.NewGuid():N}");

    public MediaDocImageServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
        WindowsFontResolver.EnsureRegistered();
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { }
    }

    [Fact]
    public async Task ImageProcessing_Convert_Compress_Resize_Rotate_Strip_And_RemoveBg()
    {
        string srcPng = Path.Combine(_tempDir, "src.png");
        using (var img = new Image<Rgba32>(120, 80, new Rgba32(255, 255, 255, 255)))
        {
            for (int y = 25; y < 55; y++)
                for (int x = 40; x < 80; x++)
                    img[x, y] = new Rgba32(220, 30, 30, 255);
            await img.SaveAsPngAsync(srcPng);
        }

        string jpg = Path.Combine(_tempDir, "out.jpg");
        string ico = Path.Combine(_tempDir, "out.ico");
        await ImageProcessingService.ConvertOrCompressAsync(srcPng, jpg, "jpg", 85);
        await ImageProcessingService.ConvertOrCompressAsync(srcPng, ico, "ico", 90);
        Assert.True(File.Exists(jpg) && new FileInfo(jpg).Length > 0);
        Assert.True(File.Exists(ico) && new FileInfo(ico).Length > 22);

        string resized = Path.Combine(_tempDir, "resized.png");
        await ImageProcessingService.ResizeAsync(srcPng, resized, 60, 40, false);
        using (var rImg = await ImageProcessingService.LoadImageAsync(resized))
        {
            Assert.Equal(60, rImg.Width);
            Assert.Equal(40, rImg.Height);
        }

        string rotated = Path.Combine(_tempDir, "rot.png");
        await ImageProcessingService.RotateFlipAsync(srcPng, rotated, 90, false, false);
        using (var rotImg = await ImageProcessingService.LoadImageAsync(rotated))
            Assert.Equal(80, rotImg.Width);

        string stripped = Path.Combine(_tempDir, "stripped.png");
        await ImageProcessingService.StripMetadataAsync(srcPng, stripped);
        Assert.True(File.Exists(stripped));

        using var loaded = await ImageProcessingService.LoadImageAsync(srcPng);
        using var noBg = ImageProcessingService.RemoveBackground(loaded, new BgRemoveOptions { Tolerance = 25 });
        Assert.Equal(0, noBg[0, 0].A);     // white corner removed
        Assert.Equal(255, noBg[60, 40].A); // red center preserved
    }

    [Fact]
    public async Task Pdf_Merge_Split_Delete_Extract_Password_Images_Word_And_Ocr()
    {
        string pdf1 = Path.Combine(_tempDir, "doc1.pdf");
        using (var d = new PdfSharpDocument())
        {
            for (int i = 1; i <= 3; i++)
            {
                var p = d.AddPage();
                using var gfx = XGraphics.FromPdfPage(p);
                gfx.DrawString($"Hello Page {i}", new XFont("Arial", 24), XBrushes.Black, 60, 100);
            }
            d.Save(pdf1);
        }

        Assert.Equal(3, PdfService.GetPageCount(pdf1));

        string merged = Path.Combine(_tempDir, "merged.pdf");
        PdfService.MergePdfs(new[] { pdf1, pdf1 }, merged);
        Assert.Equal(6, PdfService.GetPageCount(merged));

        string splitDir = Path.Combine(_tempDir, "split");
        var splits = PdfService.SplitPdfByRanges(pdf1, new List<List<int>> { new() { 0 }, new() { 1, 2 } }, splitDir);
        Assert.Equal(2, splits.Count);

        string deleted = Path.Combine(_tempDir, "del.pdf");
        PdfService.DeletePages(pdf1, new HashSet<int> { 1 }, deleted);
        Assert.Equal(2, PdfService.GetPageCount(deleted));

        string extracted = Path.Combine(_tempDir, "ext.pdf");
        PdfService.ExtractPages(pdf1, new[] { 2 }, extracted);
        Assert.Equal(1, PdfService.GetPageCount(extracted));

        string locked = Path.Combine(_tempDir, "locked.pdf");
        PdfService.AddPassword(pdf1, locked, "pass123", "owner123");
        string unlocked = Path.Combine(_tempDir, "unlocked.pdf");
        PdfService.RemovePassword(locked, "pass123", unlocked);
        Assert.Equal(3, PdfService.GetPageCount(unlocked));

        string docx = Path.Combine(_tempDir, "out.docx");
        PdfService.PdfToWord(pdf1, docx);
        Assert.Contains("Hello Page 1", NlpSpeechService.ExtractTextFromAnyDocument(docx));

        string imgDir = Path.Combine(_tempDir, "pdfimgs");
        var imgs = await PdfService.PdfToImagesAsync(pdf1, imgDir, "png", 150);
        Assert.Equal(3, imgs.Count);

        string imgPdf = Path.Combine(_tempDir, "img2pdf.pdf");
        await PdfService.ImagesToPdfAsync(new[] { imgs[0] }, imgPdf);
        string ocrPdf = Path.Combine(_tempDir, "searchable.pdf");
        await PdfService.MakeSearchablePdfAsync(imgPdf, ocrPdf, null, 200);
        using (var pig = UglyToad.PdfPig.PdfDocument.Open(ocrPdf))
        {
            string ocrText = pig.GetPage(1).Text;
            Assert.Contains("Hello", ocrText, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(">Title</h1>", PdfService.MarkdownToHtml("# Title"));
    }

    [Fact]
    public async Task Ffmpeg_MediaInfo_Mute_Trim_ExtractAudio_And_Gif_Work()
    {
        string mp4 = Path.Combine(_tempDir, "synth.mp4");
        await FfmpegService.RunAsync($"-f lavfi -i testsrc=duration=1.2:size=320x240:rate=15 -f lavfi -i sine=frequency=440:duration=1.2 -c:v libx264 -pix_fmt yuv420p -c:a aac \"{mp4}\"");
        Assert.True(File.Exists(mp4));

        var info = await FfmpegService.GetMediaInfoAsync(mp4);
        Assert.Equal(320, info.Streams.First(s => s.CodecType == "video").Width);
        Assert.Equal(240, info.Streams.First(s => s.CodecType == "video").Height);
        Assert.True(info.DurationSeconds >= 0.8);

        string muted = Path.Combine(_tempDir, "muted.mp4");
        await FfmpegService.RunAsync($"-i \"{mp4}\" -c:v copy -an \"{muted}\"");
        var mutedInfo = await FfmpegService.GetMediaInfoAsync(muted);
        Assert.DoesNotContain(mutedInfo.Streams, s => s.CodecType == "audio");

        string mp3 = Path.Combine(_tempDir, "audio.mp3");
        await FfmpegService.RunAsync($"-i \"{mp4}\" -vn -b:a 128k \"{mp3}\"");
        Assert.True(File.Exists(mp3) && new FileInfo(mp3).Length > 1000);

        string gif = Path.Combine(_tempDir, "out.gif");
        await FfmpegService.RunAsync($"-i \"{mp4}\" -vf \"fps=10,scale=160:-1,split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse\" \"{gif}\"");
        Assert.True(File.Exists(gif) && new FileInfo(gif).Length > 1000);

        var (peaks, dur) = await AudioService.ComputeWaveformPeaksAsync(mp3, 100);
        Assert.Equal(100, peaks.Length);
        Assert.True(dur >= 0.8);
        Assert.Contains(peaks, p => p > 0.1f);

        var mons = WindowsNativeService.GetMonitors();
        Assert.NotEmpty(mons);
        Assert.All(mons, m => Assert.True(m.Width > 0 && m.Height > 0));
    }
}
