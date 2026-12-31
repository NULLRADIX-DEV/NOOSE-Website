using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Lists;

/// <summary>The detailed filter of the faction list as chip keys; empty means "Alle".</summary>
public sealed class FactionFilterDraft
{
    public const string BadKey = "badfrak";

    public string Bad { get; set; } = string.Empty;

    public string Classification { get; set; } = string.Empty;

    public string Recency { get; set; } = string.Empty;

    public string Secrecy { get; set; } = string.Empty;

    public string Archive { get; set; } = nameof(ArchiveFilter.Active);

    public static FactionFilterDraft From(FactionListFilter filter) => new()
    {
        Bad = filter.BadOnly ? BadKey : string.Empty,
        Classification = filter.Classification?.ToString() ?? string.Empty,
        Recency = filter.Recency?.ToString() ?? string.Empty,
        Secrecy = filter.Secrecy?.ToString() ?? string.Empty,
        Archive = filter.Archive.ToString(),
    };

    public FactionListFilter ToFilter() => new(
        Bad == BadKey,
        Parse<Models.Enums.Classification>(Classification),
        Parse<RecencyLevel>(Recency),
        Parse<ArchiveFilter>(Archive) ?? ArchiveFilter.Active,
        Parse<DocumentClassification>(Secrecy));

    private static T? Parse<T>(string key) where T : struct, Enum
        => Enum.TryParse<T>(key, out var value) ? value : null;
}
