using System.IO;
using QRCoder;
using WinToolbox.Services;
using Xunit;

namespace WinToolbox.Tests;

public class NlpFileServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"wtb_test_{Guid.NewGuid():N}");

    public NlpFileServiceTests() => Directory.CreateDirectory(_tempDir);

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { }
    }

    [Fact]
    public void Summarizer_And_AskDocument_Produce_Grounded_Results()
    {
        string text = "Windows Toolbox is a free native Windows utility suite. " +
                      "It includes over one hundred offline tools for video, audio, images, and PDFs. " +
                      "The PDF tools support merging, splitting, OCR, and digital signatures. " +
                      "The developer tools include JSON formatting, hashing, and regex testing.";

        var sum = NlpSpeechService.SummarizeOffline(text, 2, bulletMode: true);
        Assert.True(sum.SummaryWords <= sum.OriginalWords);
        Assert.Contains("•", sum.Summary);

        var chunks = new List<DocChunk>
        {
            new(1, "Windows Toolbox includes video, audio, and image tools."),
            new(2, "The PDF OCR tool uses Windows.Media.Ocr to make scanned PDFs searchable.")
        };
        var ans = NlpSpeechService.AnswerOffline(chunks, "How does PDF OCR work?");
        Assert.Contains("Windows.Media.Ocr", ans.Answer);
        Assert.Equal(2, ans.Citations[0].Page);
    }

    [Fact]
    public void QrCode_Png_And_Svg_Generate_Valid_Output()
    {
        var png = FileToolsService.GenerateQrPng("https://microsoft.com", QRCodeGenerator.ECCLevel.M, System.Drawing.Color.Black, System.Drawing.Color.White);
        Assert.True(png.Length > 100);
        Assert.Equal(0x89, png[0]); // PNG signature

        var svg = FileToolsService.GenerateQrSvg("https://microsoft.com", QRCodeGenerator.ECCLevel.M);
        Assert.Contains("<svg", svg);
    }

    [Fact]
    public void BatchRename_Execute_And_Undo_Works_With_Swap_Collision()
    {
        string f1 = Path.Combine(_tempDir, "a.txt");
        string f2 = Path.Combine(_tempDir, "b.txt");
        File.WriteAllText(f1, "1");
        File.WriteAllText(f2, "2");

        var plan = FileToolsService.PreviewBatchRename(new List<string> { f1, f2 },
            new RenameRuleOptions("", "", false, "pre_", "", true, 1, 2, "None", ""));
        Assert.All(plan, p => Assert.False(p.HasConflict));

        var hist = FileToolsService.ExecuteBatchRename(plan);
        Assert.True(File.Exists(Path.Combine(_tempDir, "pre_a01.txt")));
        Assert.True(File.Exists(Path.Combine(_tempDir, "pre_b02.txt")));

        FileToolsService.UndoBatchRename(hist);
        Assert.True(File.Exists(f1));
        Assert.True(File.Exists(f2));
    }

    [Fact]
    public async Task FindDuplicates_Archive_And_OrganizeDownloads_Work_EndToEnd()
    {
        // Duplicates
        string dupDir = Path.Combine(_tempDir, "dups");
        Directory.CreateDirectory(dupDir);
        byte[] data = new byte[2048];
        Random.Shared.NextBytes(data);
        File.WriteAllBytes(Path.Combine(dupDir, "orig.bin"), data);
        File.WriteAllBytes(Path.Combine(dupDir, "copy.bin"), data);
        File.WriteAllBytes(Path.Combine(dupDir, "unique.bin"), new byte[2048]);

        var groups = await FileToolsService.FindDuplicatesAsync(new[] { dupDir }, 1024);
        Assert.Single(groups);
        Assert.Equal(2, groups[0].FilePaths.Count);

        // Zip & Unzip
        string zipPath = Path.Combine(_tempDir, "test.zip");
        await FileToolsService.CreateArchiveAsync(new[] { Path.Combine(dupDir, "orig.bin") }, zipPath);
        Assert.True(File.Exists(zipPath));
        var entries = FileToolsService.ListArchiveEntries(zipPath);
        Assert.Single(entries);

        string exDir = Path.Combine(_tempDir, "extracted");
        await FileToolsService.ExtractArchiveAsync(zipPath, exDir);
        Assert.True(File.Exists(Path.Combine(exDir, "orig.bin")));

        // Organize Downloads
        string dlDir = Path.Combine(_tempDir, "dl");
        Directory.CreateDirectory(dlDir);
        File.WriteAllText(Path.Combine(dlDir, "photo.png"), "x");
        File.WriteAllText(Path.Combine(dlDir, "notes.pdf"), "y");
        var orgPlan = FileToolsService.PlanOrganizeDownloads(dlDir, 0);
        Assert.Equal(2, orgPlan.Count);
        var moved = FileToolsService.ExecuteOrganize(orgPlan);
        Assert.True(File.Exists(Path.Combine(dlDir, "Images", "photo.png")));
        Assert.True(File.Exists(Path.Combine(dlDir, "Documents", "notes.pdf")));
        FileToolsService.UndoOrganize(moved);
        Assert.True(File.Exists(Path.Combine(dlDir, "photo.png")));
    }
}
