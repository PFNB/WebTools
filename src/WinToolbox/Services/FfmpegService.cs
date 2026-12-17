using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinToolbox.Services;

public sealed class MediaStreamInfo
{
    public int Index { get; set; }
    public string CodecType { get; set; } = "";
    public string CodecName { get; set; } = "";
    public string CodecLongName { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public string Fps { get; set; } = "";
    public string PixFmt { get; set; } = "";
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public long BitRate { get; set; }
    public string Language { get; set; } = "";
}

public sealed class MediaInfoResult
{
    public string FilePath { get; set; } = "";
    public string FormatName { get; set; } = "";
    public string FormatLongName { get; set; } = "";
    public double DurationSeconds { get; set; }
    public long SizeBytes { get; set; }
    public long BitRate { get; set; }
    public List<MediaStreamInfo> Streams { get; set; } = new();
    public Dictionary<string, string> Tags { get; set; } = new();
    public string RawJson { get; set; } = "";
}

public static partial class FfmpegService
{
    private static readonly Regex TimeRegex = MyTimeRegex();
    [GeneratedRegex(@"time=(\d{2}):(\d{2}):(\d{2}\.\d+)", RegexOptions.Compiled)]
    private static partial Regex MyTimeRegex();

    public static string? FindExecutable(string name)
    {
        var baseDir = AppContext.BaseDirectory;
        var local = Path.Combine(baseDir, name);
        if (File.Exists(local)) return local;

        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in paths)
        {
            var full = Path.Combine(p.Trim(), name);
            if (File.Exists(full)) return full;
        }

        var winget = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WinGet\Links", name);
        return File.Exists(winget) ? winget : null;
    }

    public static string RequireFfmpeg() =>
        FindExecutable("ffmpeg.exe") ?? throw new FileNotFoundException("ffmpeg.exe was not found on PATH or in WinGet Links.");

    public static string RequireFfprobe() =>
        FindExecutable("ffprobe.exe") ?? throw new FileNotFoundException("ffprobe.exe was not found on PATH or in WinGet Links.");

    public static async Task RunAsync(
        string arguments,
        double? totalDurationSec = null,
        IProgress<double>? progress = null,
        Action<string>? log = null,
        CancellationToken ct = default)
    {
        var ffmpeg = RequireFfmpeg();
        log?.Invoke($"> ffmpeg {arguments}");

        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffmpeg,
                Arguments = $"-hide_banner -y {arguments}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            },
            EnableRaisingEvents = true
        };

        var errLines = new List<string>();
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            errLines.Add(e.Data);
            log?.Invoke(e.Data);

            if (totalDurationSec is > 0 && progress != null)
            {
                var m = TimeRegex.Match(e.Data);
                if (m.Success)
                {
                    double h = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    double min = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    double sec = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    double cur = h * 3600 + min * 60 + sec;
                    double pct = Math.Clamp(cur / totalDurationSec.Value * 100.0, 0, 99.5);
                    progress.Report(pct);
                }
            }
        };

        proc.Start();
        proc.BeginErrorReadLine();
        proc.BeginOutputReadLine();

        using var reg = ct.Register(() =>
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
        });

        await proc.WaitForExitAsync(ct);

        if (proc.ExitCode != 0)
        {
            var tail = string.Join(Environment.NewLine, errLines.TakeLast(10));
            throw new InvalidOperationException($"FFmpeg failed (exit code {proc.ExitCode}):\n{tail}");
        }
        progress?.Report(100);
    }

    public static Process StartInteractive(string arguments, Action<string>? log = null)
    {
        var ffmpeg = RequireFfmpeg();
        log?.Invoke($"> ffmpeg {arguments}");
        var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffmpeg,
                Arguments = $"-hide_banner -y {arguments}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            }
        };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) log?.Invoke(e.Data); };
        proc.Start();
        proc.BeginErrorReadLine();
        proc.BeginOutputReadLine();
        return proc;
    }

    public static async Task StopInteractiveAsync(Process proc)
    {
        try
        {
            if (!proc.HasExited)
            {
                await proc.StandardInput.WriteLineAsync("q");
                await proc.StandardInput.FlushAsync();
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                await proc.WaitForExitAsync(cts.Token);
            }
        }
        catch
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
        }
    }

    public static async Task<MediaInfoResult> GetMediaInfoAsync(string filePath, CancellationToken ct = default)
    {
        var ffprobe = RequireFfprobe();
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffprobe,
                Arguments = $"-v quiet -print_format json -show_format -show_streams \"{filePath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        proc.Start();
        string json = await proc.StandardOutput.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        var result = new MediaInfoResult { FilePath = filePath, RawJson = json };
        if (string.IsNullOrWhiteSpace(json)) return result;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.TryGetProperty("format", out var fmt))
        {
            result.FormatName = fmt.TryGetProperty("format_name", out var fn) ? fn.GetString() ?? "" : "";
            result.FormatLongName = fmt.TryGetProperty("format_long_name", out var fln) ? fln.GetString() ?? "" : "";
            if (fmt.TryGetProperty("duration", out var dur) && double.TryParse(dur.GetString(), CultureInfo.InvariantCulture, out var d))
                result.DurationSeconds = d;
            if (fmt.TryGetProperty("size", out var sz) && long.TryParse(sz.GetString(), out var s))
                result.SizeBytes = s;
            if (fmt.TryGetProperty("bit_rate", out var br) && long.TryParse(br.GetString(), out var b))
                result.BitRate = b;
            if (fmt.TryGetProperty("tags", out var tags))
            {
                foreach (var prop in tags.EnumerateObject())
                    result.Tags[prop.Name] = prop.Value.ToString();
            }
        }

        if (root.TryGetProperty("streams", out var streams))
        {
            foreach (var st in streams.EnumerateArray())
            {
                var info = new MediaStreamInfo
                {
                    Index = st.TryGetProperty("index", out var idx) ? idx.GetInt32() : 0,
                    CodecType = st.TryGetProperty("codec_type", out var ctProp) ? ctProp.GetString() ?? "" : "",
                    CodecName = st.TryGetProperty("codec_name", out var cn) ? cn.GetString() ?? "" : "",
                    CodecLongName = st.TryGetProperty("codec_long_name", out var cln) ? cln.GetString() ?? "" : "",
                    Width = st.TryGetProperty("width", out var w) ? w.GetInt32() : 0,
                    Height = st.TryGetProperty("height", out var h) ? h.GetInt32() : 0,
                    PixFmt = st.TryGetProperty("pix_fmt", out var pf) ? pf.GetString() ?? "" : "",
                    Channels = st.TryGetProperty("channels", out var ch) ? ch.GetInt32() : 0
                };
                if (st.TryGetProperty("sample_rate", out var sr) && int.TryParse(sr.GetString(), out var sri))
                    info.SampleRate = sri;
                if (st.TryGetProperty("bit_rate", out var sbr) && long.TryParse(sbr.GetString(), out var sbri))
                    info.BitRate = sbri;
                if (st.TryGetProperty("r_frame_rate", out var fr))
                {
                    var parts = (fr.GetString() ?? "").Split('/');
                    if (parts.Length == 2 && double.TryParse(parts[0], out var num) && double.TryParse(parts[1], out var den) && den > 0)
                        info.Fps = $"{num / den:0.##} fps";
                }
                if (st.TryGetProperty("tags", out var stags) && stags.TryGetProperty("language", out var lang))
                    info.Language = lang.GetString() ?? "";

                result.Streams.Add(info);
            }
        }

        return result;
    }

    public static async Task<List<string>> ListDshowAudioDevicesAsync()
    {
        var devices = new List<string>();
        var ffmpeg = FindExecutable("ffmpeg.exe");
        if (ffmpeg == null) return devices;

        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffmpeg,
                Arguments = "-hide_banner -list_devices true -f dshow -i dummy",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            }
        };
        proc.Start();
        var text = await proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();

        foreach (var line in text.Split('\n'))
        {
            if (line.Contains("(audio)", StringComparison.OrdinalIgnoreCase))
            {
                var m = Regex.Match(line, "\"([^\"]+)\"");
                if (m.Success) devices.Add(m.Groups[1].Value);
            }
        }
        return devices;
    }

    public static string EscapeSubtitlePath(string path) =>
        path.Replace("\\", "/").Replace(":", "\\:").Replace("'", "\\'");

    public static string BuildSubtitleForceStyle(
        string fontName, int fontSize, double outlineThickness,
        string primaryAssColor, string outlineAssColor, bool bold, int alignment = 2)
    {
        string safeFont = string.IsNullOrWhiteSpace(fontName) ? "Arial" : fontName.Replace("'", "").Replace(",", "");
        string outline = Math.Clamp(outlineThickness, 0, 10).ToString("0.#", CultureInfo.InvariantCulture);
        int b = bold ? 1 : 0;
        return $"FontName={safeFont},FontSize={Math.Clamp(fontSize, 8, 96)},Outline={outline},PrimaryColour={primaryAssColor},OutlineColour={outlineAssColor},Bold={b},Alignment={alignment}";
    }

    public static string BuildAtempoFilter(double speed)
    {
        var parts = new List<string>();
        double s = Math.Clamp(speed, 0.1, 10.0);
        while (s > 2.0)
        {
            parts.Add("atempo=2.0");
            s /= 2.0;
        }
        while (s < 0.5)
        {
            parts.Add("atempo=0.5");
            s /= 0.5;
        }
        parts.Add($"atempo={s.ToString("0.###", CultureInfo.InvariantCulture)}");
        return string.Join(",", parts);
    }

    public static int EnsureEven(int val) => Math.Max(2, val & ~1);

    private static string? _cachedHwEncoderArgs;

    public static async Task<string> DetectBestHardwareH264EncoderAsync()
    {
        if (_cachedHwEncoderArgs != null) return _cachedHwEncoderArgs;
        var ffmpeg = FindExecutable("ffmpeg.exe");
        if (ffmpeg == null) return _cachedHwEncoderArgs = "-c:v libx264 -preset ultrafast -tune zerolatency -crf 21 -pix_fmt yuv420p";

        var candidates = new (string Codec, string Args)[]
        {
            ("h264_nvenc", "-c:v h264_nvenc -preset p1 -tune ll -rc vbr -cq 22 -pix_fmt yuv420p"),
            ("h264_amf",   "-c:v h264_amf -quality speed -rc cqp -qp_i 22 -qp_p 22 -pix_fmt yuv420p"),
            ("h264_qsv",   "-c:v h264_qsv -preset veryfast -global_quality 22 -pix_fmt yuv420p")
        };

        foreach (var c in candidates)
        {
            try
            {
                using var proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = ffmpeg,
                        Arguments = $"-hide_banner -loglevel error -f lavfi -i color=black:s=128x128:d=0.1 -frames:v 1 -c:v {c.Codec} -f null -",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                proc.Start();
                using var cts = new CancellationTokenSource(2000);
                await proc.WaitForExitAsync(cts.Token);
                if (proc.ExitCode == 0)
                {
                    _cachedHwEncoderArgs = c.Args;
                    return c.Args;
                }
            }
            catch { }
        }

        _cachedHwEncoderArgs = "-c:v libx264 -preset ultrafast -tune zerolatency -crf 21 -threads 0 -pix_fmt yuv420p";
        return _cachedHwEncoderArgs;
    }
}
