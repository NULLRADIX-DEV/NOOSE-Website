namespace NOOSE_Website.Services.Lists;

public static class ListSearch
{
    public const string Escape = "\\";

    /// <summary>LIKE pattern for a contains search, or null when empty.</summary>
    public static string? Pattern(string? text)
    {
        var t = text?.Trim();
        if (string.IsNullOrEmpty(t)) return null;
        var escaped = t.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        return $"%{escaped}%";
    }
}
