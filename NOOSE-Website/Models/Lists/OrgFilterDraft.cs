using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Lists;

/// <summary>The detailed filter of the person group and party lists as chip keys; empty means "Alle".</summary>
public sealed class OrgFilterDraft
{
    /// <summary>Category of a person group; parties leave it empty.</summary>
    public string Kind { get; set; } = string.Empty;

    public string Secrecy { get; set; } = string.Empty;

    public string Archive { get; set; } = nameof(ArchiveFilter.Active);

    public static OrgFilterDraft From(GroupListFilter filter) => new()
    {
        Kind = filter.Kind?.ToString() ?? string.Empty,
        Secrecy = filter.Secrecy?.ToString() ?? string.Empty,
        Archive = filter.Archive.ToString(),
    };

    public static OrgFilterDraft From(PartyListFilter filter) => new()
    {
        Secrecy = filter.Secrecy?.ToString() ?? string.Empty,
        Archive = filter.Archive.ToString(),
    };

    public GroupListFilter ToGroupFilter()
        => new(Parse<GroupsKind>(Kind), Parse<ArchiveFilter>(Archive) ?? ArchiveFilter.Active,
            Parse<DocumentClassification>(Secrecy));

    public PartyListFilter ToPartyFilter()
        => new(Parse<ArchiveFilter>(Archive) ?? ArchiveFilter.Active, Parse<DocumentClassification>(Secrecy));

    private static T? Parse<T>(string key) where T : struct, Enum
        => Enum.TryParse<T>(key, out var value) ? value : null;
}
