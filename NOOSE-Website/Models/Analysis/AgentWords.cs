namespace NOOSE_Website.Models.Analysis;

/// <summary>Agents in plain text.</summary>
public static class AgentWords
{
    /// <summary>Codename with the real name behind it where the viewer may see it; "System" without a name.</summary>
    public static string Named(string? codename, string? id, IReadOnlyDictionary<string, string> realNames)
    {
        if (string.IsNullOrWhiteSpace(codename))
        {
            return "System";
        }
        return !string.IsNullOrEmpty(id) && realNames.TryGetValue(id, out var real) && !string.Equals(real, codename.Trim(), StringComparison.OrdinalIgnoreCase)
            ? $"{codename} ({real})"
            : codename;
    }
}
