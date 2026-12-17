using System.Windows.Controls;

namespace WinToolbox.Core;

public sealed record ToolDefinition(
    string Id,
    string Name,
    string Description,
    ToolCategory Category,
    string IconGlyph,
    string[] Keywords,
    Func<UserControl> CreateView,
    bool IsNew = false)
{
    public bool Matches(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        var q = query.Trim();
        if (Name.Contains(q, StringComparison.OrdinalIgnoreCase)) return true;
        if (Description.Contains(q, StringComparison.OrdinalIgnoreCase)) return true;
        if (Category.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)) return true;
        return Keywords.Any(k => k.Contains(q, StringComparison.OrdinalIgnoreCase));
    }
}
