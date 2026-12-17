using System.IO;
using System.Text.Json;
using WinToolbox.Theme;

namespace WinToolbox.Core;

public sealed class AppSettings
{
    private static readonly string SettingsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinToolbox");
    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    public AppThemePreference Theme { get; set; } = AppThemePreference.System;
    public List<string> PinnedToolIds { get; set; } = new();
    public List<string> RecentToolIds { get; set; } = new();
    public Dictionary<string, int> ToolUseCounts { get; set; } = new();
    public Dictionary<string, int> DailyActivity { get; set; } = new();
    public long TotalBytesSaved { get; set; }
    public string DefaultOutputDir { get; set; } = "";
    public string OllamaUrl { get; set; } = "http://localhost:11434";
    public string OllamaModel { get; set; } = "llama3.2";
    public string YtDlpPath { get; set; } = "";
    public string WhisperCliPath { get; set; } = "";
    public bool AutoCheckUpdates { get; set; } = true;

    private static AppSettings? _current;
    public static AppSettings Current => _current ??= Load();

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null) return loaded;
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch { }
    }

    public void RecordRecent(string toolId)
    {
        RecentToolIds.Remove(toolId);
        RecentToolIds.Insert(0, toolId);
        if (RecentToolIds.Count > 12)
            RecentToolIds.RemoveRange(12, RecentToolIds.Count - 12);

        ToolUseCounts[toolId] = ToolUseCounts.GetValueOrDefault(toolId) + 1;
        string dayKey = DateTime.Today.ToString("yyyy-MM-dd");
        DailyActivity[dayKey] = DailyActivity.GetValueOrDefault(dayKey) + 1;
        Save();
    }

    public void RecordBytesSaved(long bytes)
    {
        if (bytes <= 0) return;
        TotalBytesSaved += bytes;
        Save();
    }

    public bool TogglePin(string toolId)
    {
        bool pinned;
        if (PinnedToolIds.Contains(toolId))
        {
            PinnedToolIds.Remove(toolId);
            pinned = false;
        }
        else
        {
            PinnedToolIds.Insert(0, toolId);
            pinned = true;
        }
        Save();
        return pinned;
    }

    public string ResolveOutputDir(string? inputFileOrDir = null)
    {
        if (!string.IsNullOrWhiteSpace(DefaultOutputDir) && Directory.Exists(DefaultOutputDir))
            return DefaultOutputDir;
        if (!string.IsNullOrWhiteSpace(inputFileOrDir))
        {
            var dir = File.Exists(inputFileOrDir) ? Path.GetDirectoryName(inputFileOrDir) : inputFileOrDir;
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                return dir;
        }
        return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    }

    public string SuggestOutputFile(string inputPath, string suffix, string? newExtension = null)
    {
        var dir = ResolveOutputDir(inputPath);
        var name = Path.GetFileNameWithoutExtension(inputPath);
        var ext = newExtension ?? Path.GetExtension(inputPath);
        if (!ext.StartsWith('.')) ext = "." + ext;
        var candidate = Path.Combine(dir, $"{name}{suffix}{ext}");
        int n = 1;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(dir, $"{name}{suffix}_{n++}{ext}");
        }
        return candidate;
    }
}
