using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Lists;

/// <summary>The chip rows the detailed filters of the lists share.</summary>
public static class FilterChoices
{
    public static IReadOnlyList<(string Key, string Label)> Classes { get; } =
        [("", "Alle"), .. ClassificationDisplay.All.Select(c => (c.ToString(), ClassificationDisplay.Name(c)))];

    public static IReadOnlyList<(string Key, string Label)> Recencies { get; } =
        [("", "Alle"), .. Enum.GetValues<RecencyLevel>().Select(r => (r.ToString(), RecencyLevelDisplay.Name(r)))];

    public static IReadOnlyList<(string Key, string Label)> Archives { get; } =
        [(nameof(ArchiveFilter.Active), "Aktiv"), (nameof(ArchiveFilter.Including), "Mit Archiv"), (nameof(ArchiveFilter.Only), "Nur Archiv")];

    /// <summary>The levels a viewer can read, after "Alle".</summary>
    public static IReadOnlyList<(string Key, string Label)> Levels(IReadOnlyList<DocumentClassification> levels)
        => [("", "Alle"), .. levels.Select(l => (l.ToString(), LevelName(l)))];

    /// <summary>Short name of a clearance level, "Offen" for none.</summary>
    public static string LevelName(DocumentClassification level)
        => level == DocumentClassification.None
            ? DocumentClassificationDisplay.Label(level)
            : DocumentClassificationDisplay.ChipLabel(level);
}
