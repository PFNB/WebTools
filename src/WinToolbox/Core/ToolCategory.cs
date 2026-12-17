using System.Windows.Media;

namespace WinToolbox.Core;

public enum ToolCategory
{
    Video,
    Audio,
    Images,
    Docs,
    TextSpeech,
    Files,
    Windows,
    Developer
}

public sealed record CategoryInfo(
    ToolCategory Category,
    string DisplayName,
    string IconGlyph,
    string AccentHex,
    string Description)
{
    public SolidColorBrush AccentBrush => new((Color)ColorConverter.ConvertFromString(AccentHex));
}

public static class ToolCategories
{
    public static readonly IReadOnlyList<CategoryInfo> All = new List<CategoryInfo>
    {
        new(ToolCategory.Video, "Video", "\uE714", "#D83B01", "Download, compress, convert, trim, merge, and record video"),
        new(ToolCategory.Audio, "Audio", "\uE8D6", "#8764B8", "Clean noise, record mic or system audio, trim, extract, and convert"),
        new(ToolCategory.Images, "Images", "\uEB9F", "#0078D4", "Screenshot, remove background, blur faces, annotate, and convert"),
        new(ToolCategory.Docs, "Docs", "\uE8A5", "#107C10", "PDF tools, OCR, sign, redact, forms, Word/Excel/PPT/Markdown to PDF"),
        new(ToolCategory.TextSpeech, "Text & Speech", "\uE8C1", "#038387", "Transcribe, summarize, OCR, translate, TTS, and ask a document"),
        new(ToolCategory.Files, "Files", "\uE8B7", "#CA5010", "QR codes, batch rename, find duplicates, zip/unzip, organize downloads"),
        new(ToolCategory.Windows, "Windows", "\uE770", "#4F6BED", "Native Windows system, display, disk, Wi-Fi, battery, and privacy tools"),
        new(ToolCategory.Developer, "Developer", "\uE943", "#6B69D6", "JSON, Base64, Hash, UUID, JWT, Regex, Diff, CSV, and coordinate tools")
    };

    public static CategoryInfo Get(ToolCategory cat) => All.First(c => c.Category == cat);
}
