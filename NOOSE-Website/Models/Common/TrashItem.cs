namespace NOOSE_Website.Models.Common;

/// <summary>One soft-deleted record, flattened so every type shares the trash table.</summary>
/// <param name="Kind">Trash kind key; matches the section slug on the trash page.</param>
/// <param name="Reference">Aktenzeichen, or null for types that have none.</param>
/// <param name="Detail">Type-specific context, e.g. start and place of a meeting.</param>
public sealed record TrashItem(
    string Kind,
    string Id,
    string? Reference,
    string Title,
    string? Detail,
    DateTime? DeletedAt)
{
    /// <summary>Account that deleted it; null where the record does not say.</summary>
    public string? DeletedById { get; init; }

    /// <summary>Codename of an agent of the house; blank for anyone else.</summary>
    public string? DeletedBy { get; init; }
}

/// <summary>Everything deleted a viewer may see.</summary>
/// <param name="Failed">Kinds that could not be read.</param>
public sealed record TrashStock(IReadOnlyList<TrashItem> Items, IReadOnlyList<string> Failed);

/// <summary>A record type that can be restored from the trash.</summary>
public sealed record TrashKind(string Key, string Label, string Icon, string ListRoute);
