namespace NOOSE_Website.Models.Scenes;

/// <summary>The figure an operation type draws.</summary>
public static class OperationScenes
{
    private const string Other = "lupe";

    private static readonly Dictionary<string, string> Figures = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Razzia"] = "tuer",
        ["Observation"] = "auge",
        ["Infiltration"] = "maske",
        ["Geiselrettung"] = "schild",
        ["Verfolgung"] = "wagen",
    };

    /// <summary>Types with a figure of their own.</summary>
    public static IReadOnlyCollection<string> KnownTypes => Figures.Keys;

    public static Scene For(string? type)
        => Scenes.Figure(type is not null && Figures.TryGetValue(type.Trim(), out var figure) ? figure : Other);
}
