using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace WinToolbox.Services;

public sealed record UpdateCheckResult(
    bool UpdateAvailable,
    Version LatestVersion,
    string TagName,
    string ReleaseUrl,
    string? InstallerUrl,
    string? PortableUrl,
    string ReleaseNotes);

public static class UpdateService
{
    public const string RepoOwner = "PFNB";
    public const string RepoName = "WebTools";

    public static Version CurrentVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v != null ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(2, 2, 1);
        }
    }

    public static Version ParseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return new Version(0, 0, 0);
        string clean = tag.Trim().TrimStart('v', 'V');
        int dash = clean.IndexOf('-');
        if (dash > 0) clean = clean[..dash];
        if (Version.TryParse(clean, out var v))
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        return new Version(0, 0, 0);
    }

    public static bool IsNewerVersion(Version latest, Version current) => latest > current;

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WebTools-Updater/2.2");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        string url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
        string json = await http.GetStringAsync(url, ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string tag = root.TryGetProperty("tag_name", out var tEl) ? tEl.GetString() ?? "" : "";
        string htmlUrl = root.TryGetProperty("html_url", out var hEl) ? hEl.GetString() ?? $"https://github.com/{RepoOwner}/{RepoName}/releases/latest" : "";
        string body = root.TryGetProperty("body", out var bEl) ? bEl.GetString() ?? "" : "";

        string? installerUrl = null;
        string? portableUrl = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                string dl = asset.TryGetProperty("browser_download_url", out var dEl) ? dEl.GetString() ?? "" : "";
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                    installerUrl = dl;
                else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && name.Contains("Portable", StringComparison.OrdinalIgnoreCase))
                    portableUrl = dl;
            }
        }

        Version latest = ParseVersion(tag);
        bool available = IsNewerVersion(latest, CurrentVersion);
        return new UpdateCheckResult(available, latest, tag, htmlUrl, installerUrl, portableUrl, body);
    }

    public static async Task DownloadAndLaunchUpdateAsync(string installerUrl, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        string dest = Path.Combine(Path.GetTempPath(), $"WebTools-Update-{Guid.NewGuid():N}.exe");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WebTools-Updater/2.2");

        using var resp = await http.GetAsync(installerUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? -1;

        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(dest))
        {
            var buf = new byte[81920];
            long read = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                read += n;
                if (total > 0) progress?.Report(Math.Clamp(read * 100.0 / total, 0, 99));
            }
        }

        progress?.Report(100);
        Process.Start(new ProcessStartInfo(dest) { UseShellExecute = true });
    }
}
