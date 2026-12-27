using NOOSE_Website.Models.People;

namespace NOOSE_Website.Models.Lists;

/// <summary>What a person row shows beyond its list columns; only what this viewer may open.</summary>
/// <param name="Summary">First sentence of the description.</param>
/// <param name="Seen">Last sighting in words, else the last change.</param>
/// <param name="Group">First faction or group.</param>
/// <param name="Keeper">Codename of the record keeper; never set for partners.</param>
/// <param name="Urgent">First urgent point; never set for partners.</param>
public sealed record PersonRowExtras(string? Summary, string? Seen, string? Group, string? Keeper, bool Wanted,
    string? Urgent, PersonLook? Look);
