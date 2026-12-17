namespace WinToolbox.Core;

public static partial class ToolRegistry
{
    public static IReadOnlyList<ToolDefinition> All { get; } = BuildAll();

    public static IEnumerable<ToolDefinition> ByCategory(ToolCategory cat) =>
        All.Where(t => t.Category == cat);

    public static IEnumerable<ToolDefinition> Search(string query, ToolCategory? categoryFilter = null)
    {
        IEnumerable<ToolDefinition> src = categoryFilter.HasValue ? ByCategory(categoryFilter.Value) : All;
        return string.IsNullOrWhiteSpace(query) ? src : src.Where(t => t.Matches(query));
    }

    public static ToolDefinition? GetById(string id) =>
        All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    private static List<ToolDefinition> BuildAll()
    {
        var list = new List<ToolDefinition>(102);
        RegisterVideoTools(list);
        RegisterAudioTools(list);
        RegisterImageTools(list);
        RegisterDocTools(list);
        RegisterTextSpeechTools(list);
        RegisterFileTools(list);
        RegisterWindowsTools(list);
        RegisterDeveloperTools(list);
        return list;
    }

    static partial void RegisterVideoTools(List<ToolDefinition> list);
    static partial void RegisterAudioTools(List<ToolDefinition> list);
    static partial void RegisterImageTools(List<ToolDefinition> list);
    static partial void RegisterDocTools(List<ToolDefinition> list);
    static partial void RegisterTextSpeechTools(List<ToolDefinition> list);
    static partial void RegisterFileTools(List<ToolDefinition> list);
    static partial void RegisterWindowsTools(List<ToolDefinition> list);
    static partial void RegisterDeveloperTools(List<ToolDefinition> list);
}
