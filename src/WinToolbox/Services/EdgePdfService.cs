using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace WinToolbox.Services;

public static class EdgePdfService
{
    public static string? FindEdgeOrChrome()
    {
        string[] candidates =
        {
            @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
            @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\Application\msedge.exe"),
            @"C:\Program Files\Google\Chrome\Application\chrome.exe",
            @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static async Task RenderUrlToPdfAsync(
        string urlOrFileUri,
        string outputPdfPath,
        bool landscape = false,
        bool printBackground = true,
        bool noHeaderFooter = true,
        CancellationToken ct = default)
    {
        var exe = FindEdgeOrChrome()
            ?? throw new FileNotFoundException("Microsoft Edge (or Chrome) was not found for PDF rendering.");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPdfPath))!);
        string tempProfile = Path.Combine(Path.GetTempPath(), $"wtb_edge_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProfile);

        try
        {
            var args = new List<string>
            {
                "--headless=new",
                "--disable-gpu",
                "--run-all-compositor-stages-before-draw",
                "--virtual-time-budget=8000",
                $"--user-data-dir=\"{tempProfile}\"",
                $"--print-to-pdf=\"{outputPdfPath}\""
            };
            if (noHeaderFooter) args.Add("--no-pdf-header-footer");
            if (landscape) args.Add("--print-to-pdf-no-header"); // landscape handled via @page CSS in HTML or Edge default
            args.Add($"\"{urlOrFileUri}\"");

            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = string.Join(" ", args),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                }
            };
            proc.Start();
            using var reg = ct.Register(() => { try { if (!proc.HasExited) proc.Kill(true); } catch { } });
            await proc.WaitForExitAsync(ct);

            if (!File.Exists(outputPdfPath) || new FileInfo(outputPdfPath).Length == 0)
            {
                var err = await proc.StandardError.ReadToEndAsync(ct);
                throw new InvalidOperationException($"PDF rendering failed: {err}");
            }
        }
        finally
        {
            try { Directory.Delete(tempProfile, recursive: true); } catch { }
        }
    }

    public static async Task RenderHtmlToPdfAsync(
        string htmlContent,
        string outputPdfPath,
        bool landscape = false,
        CancellationToken ct = default)
    {
        if (landscape && !htmlContent.Contains("@page", StringComparison.OrdinalIgnoreCase))
        {
            htmlContent = htmlContent.Replace("<head>", "<head><style>@page { size: landscape; }</style>", StringComparison.OrdinalIgnoreCase);
        }

        string tempHtml = Path.Combine(Path.GetTempPath(), $"wtb_doc_{Guid.NewGuid():N}.html");
        await File.WriteAllTextAsync(tempHtml, htmlContent, ct);
        try
        {
            var uri = new Uri(tempHtml).AbsoluteUri;
            await RenderUrlToPdfAsync(uri, outputPdfPath, landscape, true, true, ct);
        }
        finally
        {
            try { File.Delete(tempHtml); } catch { }
        }
    }
}
