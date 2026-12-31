using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Lists;

/// <summary>The detailed filter as chip keys; empty means "Alle".</summary>
public sealed class OperationFilterDraft
{
    public const string MineKey = "meine";

    public string Phase { get; set; } = string.Empty;

    public string Mine { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string Classification { get; set; } = string.Empty;

    public string Recency { get; set; } = string.Empty;

    public string Secrecy { get; set; } = string.Empty;

    public string Archive { get; set; } = nameof(ArchiveFilter.Active);

    public static OperationFilterDraft From(OperationListFilter filter) => new()
    {
        Phase = filter.Phase?.ToString() ?? string.Empty,
        Mine = filter.Mine ? MineKey : string.Empty,
        Status = filter.Status?.ToString() ?? string.Empty,
        Classification = filter.Classification?.ToString() ?? string.Empty,
        Recency = filter.Recency?.ToString() ?? string.Empty,
        Secrecy = filter.Secrecy?.ToString() ?? string.Empty,
        Archive = filter.Archive.ToString(),
    };

    /// <summary>Partners have no own operations.</summary>
    public OperationListFilter ToFilter(bool partner) => new(
        Parse<OperationPhase>(Phase),
        !partner && Mine == MineKey,
        Parse<OperationStatus>(Status),
        Parse<Models.Enums.Classification>(Classification),
        Parse<RecencyLevel>(Recency),
        Parse<ArchiveFilter>(Archive) ?? ArchiveFilter.Active,
        Parse<DocumentClassification>(Secrecy));

    private static T? Parse<T>(string key) where T : struct, Enum
        => Enum.TryParse<T>(key, out var value) ? value : null;
}
