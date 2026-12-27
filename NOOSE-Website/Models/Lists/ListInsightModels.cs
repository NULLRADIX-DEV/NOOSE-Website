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

/// <summary>What an operation row shows beyond its list columns; only what this viewer may open.</summary>
/// <param name="Summary">First sentence of the course, else of the result.</param>
/// <param name="Lead">Codenames of the investigation leads; never set for partners.</param>
/// <param name="Agents">Allocated agents; none for partners.</param>
/// <param name="Urgent">First urgent point; never set for partners.</param>
/// <param name="Place">Where it happens; a partner gets it only with the master data shown.</param>
public sealed record OperationRowExtras(string? Summary, string? Lead, int Agents, string? Urgent, string? Place);
