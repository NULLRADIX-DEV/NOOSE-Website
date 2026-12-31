using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using ClassificationValue = NOOSE_Website.Models.Enums.Classification;

namespace NOOSE_Website.Models.Lists;

/// <summary>The filters as the chip keys of "Genauer filtern"; an empty key is "Alle".</summary>
public sealed class PersonFilterDraft
{
    /// <summary>Key of the wanted chip.</summary>
    public const string WantedKey = "ja";

    public string Classification { get; set; } = string.Empty;
    public string Recency { get; set; } = string.Empty;
    public string Keeper { get; set; } = string.Empty;
    public string Secrecy { get; set; } = string.Empty;
    public string Archive { get; set; } = string.Empty;
    public string Wanted { get; set; } = string.Empty;

    /// <summary>The sheet as it opens on these filters.</summary>
    public static PersonFilterDraft From(PersonListFilter filter) => new()
    {
        Classification = filter.Classification?.ToString() ?? string.Empty,
        Recency = filter.Recency?.ToString() ?? string.Empty,
        Keeper = filter.Keeper?.ToString() ?? string.Empty,
        Secrecy = filter.Secrecy?.ToString() ?? string.Empty,
        Archive = filter.Archive.ToString(),
        Wanted = filter.Wanted ? WantedKey : string.Empty,
    };

    /// <summary>The confirmed sheet; partners get neither keeper nor wanted.</summary>
    public PersonListFilter ToFilter(bool partner) => new(
        Parse<ClassificationValue>(Classification),
        Parse<RecencyLevel>(Recency),
        Parse<ArchiveFilter>(Archive) ?? ArchiveFilter.Active,
        Parse<DocumentClassification>(Secrecy),
        partner ? null : Parse<KeeperFilter>(Keeper),
        !partner && Wanted == WantedKey);

    private static TEnum? Parse<TEnum>(string key) where TEnum : struct, Enum
        => Enum.TryParse<TEnum>(key, out var value) ? value : null;
}
