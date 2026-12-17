using System.IO;
using System.Windows;
using System.Windows.Media;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using WinToolbox.Core;
using WinToolbox.Services;
using Xunit;

namespace WinToolbox.Tests;

public class FeatureVerificationTests
{
    [Fact]
    public void RemoveBackground_GradientBackground_RemovesBorderAndKeepsCenterSubject()
    {
        // Create 200x200 image with a smooth blue-to-light-blue gradient background and a bold red subject in the center
        using var img = new Image<Rgba32>(200, 200);
        for (int y = 0; y < 200; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                bool inSubject = x >= 65 && x <= 135 && y >= 65 && y <= 135;
                if (inSubject)
                {
                    img[x, y] = new Rgba32(220, 40, 40, 255);
                }
                else
                {
                    byte g = (byte)(170 + (y * 50 / 200));
                    byte b = (byte)(215 + (x * 35 / 200));
                    img[x, y] = new Rgba32(130, g, b, 255);
                }
            }
        }

        using var result = ImageProcessingService.RemoveBackground(img, new BgRemoveOptions { Tolerance = 32, Feather = 1 });

        int borderTotal = 0, borderTransparent = 0;
        for (int y = 0; y < 200; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                if (x < 40 || x >= 160 || y < 40 || y >= 160)
                {
                    borderTotal++;
                    if (result[x, y].A == 0) borderTransparent++;
                }
            }
        }

        int centerTotal = 0, centerOpaque = 0;
        for (int y = 75; y <= 125; y++)
        {
            for (int x = 75; x <= 125; x++)
            {
                centerTotal++;
                if (result[x, y].A > 200) centerOpaque++;
            }
        }

        Assert.True(borderTransparent / (double)borderTotal > 0.85, $"Expected >85% border removed, got {borderTransparent}/{borderTotal}");
        Assert.True(centerOpaque / (double)centerTotal > 0.90, $"Expected >90% center kept, got {centerOpaque}/{centerTotal}");
    }

    [Fact]
    public async Task Watermark_LoadBitmapSourceAsync_And_RenderWatermark_Succeeds()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"winkit_wm_test_{Guid.NewGuid():N}.png");
        try
        {
            using (var img = new Image<Rgba32>(160, 120, new Rgba32(30, 60, 90, 255)))
                await img.SaveAsPngAsync(tmp);

            var bmp = await ImageProcessingService.LoadBitmapSourceAsync(tmp);
            Assert.Equal(160, bmp.PixelWidth);
            Assert.Equal(120, bmp.PixelHeight);

            Exception? staErr = null;
            int outW = 0;
            var t = new Thread(() =>
            {
                try
                {
                    var wm = ImageProcessingService.RenderWatermark(bmp, "© WebTools", Colors.White, 24, null, 0.6, -15, WatermarkPosition.Center);
                    outW = wm.PixelWidth;
                }
                catch (Exception ex) { staErr = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();

            Assert.Null(staErr);
            Assert.Equal(160, outW);
        }
        finally
        {
            try { File.Delete(tmp); } catch { }
        }
    }

    [Fact]
    public void BuildSubtitleForceStyle_FormatsFontSizeOutlineColorsBoldAndAlignment()
    {
        string style = FfmpegService.BuildSubtitleForceStyle("Segoe UI", 32, 3.5, "&H0000FFFF", "&H00000000", true, 2);
        Assert.Contains("FontName=Segoe UI", style);
        Assert.Contains("FontSize=32", style);
        Assert.Contains("Outline=3.5", style);
        Assert.Contains("PrimaryColour=&H0000FFFF", style);
        Assert.Contains("OutlineColour=&H00000000", style);
        Assert.Contains("Bold=1", style);
        Assert.Contains("Alignment=2", style);
    }

    [Fact]
    public async Task TranscribeAsync_MissingFile_ThrowsFileNotFound_And_WhisperCatalogPopulated()
    {
        Assert.True(NlpSpeechService.WhisperModels.Length >= 4);
        Assert.Contains(NlpSpeechService.WhisperModels, m => m.FileName == "ggml-base.en.bin");
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            NlpSpeechService.TranscribeAsync(Path.Combine(Path.GetTempPath(), $"missing_{Guid.NewGuid():N}.mp3"), "ggml-base.en.bin", false));
    }

    [Fact]
    public void ZoomablePreviewControl_ClampsZoomCleanly_OnSTA()
    {
        Exception? err = null;
        double zMin = 0, zMax = 0;
        var t = new Thread(() =>
        {
            try
            {
                var ctrl = new ZoomablePreviewControl();
                ctrl.Zoom = 0.05;
                zMin = ctrl.Zoom;
                ctrl.Zoom = 9.0;
                zMax = ctrl.Zoom;
            }
            catch (Exception ex) { err = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();

        Assert.Null(err);
        Assert.Equal(0.25, zMin, 2);
        Assert.Equal(3.0, zMax, 2);
    }

    [Theory]
    [InlineData(48)]
    [InlineData(128)]
    public void RemoveBackground_SmallImages_RemovesBackgroundAndKeepsSubject(int size)
    {
        using var img = new Image<Rgba32>(size, size);
        int margin = size / 4;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inSubject = x >= margin && x < size - margin && y >= margin && y < size - margin;
                img[x, y] = inSubject ? new Rgba32(210, 45, 45, 255) : new Rgba32(240, 245, 250, 255);
            }
        }

        using var res = ImageProcessingService.RemoveBackground(img, new BgRemoveOptions { Tolerance = 30, Feather = 2 });
        Assert.Equal(0, res[0, 0].A);
        Assert.Equal(0, res[size - 1, size - 1].A);
        Assert.True(res[size / 2, size / 2].A > 220, "Center subject should remain opaque on small image");
    }

    [Fact]
    public void UpdateService_VersionParsingAndComparison_WorksCorrectly()
    {
        var v220 = UpdateService.ParseVersion("v2.2.0");
        var v221 = UpdateService.ParseVersion("v2.2.1");
        var v230 = UpdateService.ParseVersion("2.3.0");
        Assert.True(UpdateService.IsNewerVersion(v221, v220));
        Assert.True(UpdateService.IsNewerVersion(v230, v221));
        Assert.False(UpdateService.IsNewerVersion(v220, v221));
        Assert.False(UpdateService.IsNewerVersion(v221, v221));
    }
}
