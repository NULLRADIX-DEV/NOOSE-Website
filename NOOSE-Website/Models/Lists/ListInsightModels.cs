using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Models.Lists;

/// <summary>What a person row shows beyond its list columns; only what this viewer may open.</summary>
/// <param name="Summary">First sentence of the description.</param>
/// <param name="Seen">Last sighting in words, else the last change.</param>
/// <param name="Group">First faction or group.</param>
/// <param name="Keeper">Codename of the record keeper; never set for partners.</param>
/// <param name="Urgent">First urgent point; never set for partners.</param>
public sealed record PersonRowExtras(string? Summary, string? Seen, string? Group, string? Keeper, bool Wanted,
    string? Urgent, PersonLook? Look)
{
    /// <summary>Set together with the keeper's name.</summary>
    public string? KeeperId { get; init; }
}

/// <summary>What an operation row shows beyond its list columns; only what this viewer may open.</summary>
/// <param name="Summary">First sentence of the course, else of the result.</param>
/// <param name="Lead">Codenames of the investigation leads; never set for partners.</param>
/// <param name="Agents">Allocated agents; none for partners.</param>
/// <param name="Urgent">First urgent point; never set for partners.</param>
/// <param name="Place">Where it happens; a partner gets it only with the master data shown.</param>
public sealed record OperationRowExtras(string? Summary, string? Lead, int Agents, string? Urgent, string? Place)
{
    /// <summary>The leads with their ids; never set for partners.</summary>
    public IReadOnlyList<NamedAgent> Leads { get; init; } = [];
}

/// <summary>What an application row shows beyond its own columns; nothing for someone outside recruiting.</summary>
/// <param name="Summary">First sentence of the experience, else of the cover letter.</param>
/// <param name="Hint">First thing that waits.</param>
/// <param name="Handler">Codename of the handler.</param>
/// <param name="Mine">The viewer handles it.</param>
public sealed record ApplicationRowExtras(string? Summary, string? Hint, string? Handler, bool Mine, PersonLook? Look)
{
    /// <summary>The applicant's account is an agent by now.</summary>
    public bool Promoted { get; init; }

    /// <summary>Everything that waits, most pressing first.</summary>
    public IReadOnlyList<ApplicationHint> Hints { get; init; } = [];
}

/// <summary>What an organisation row shows beyond its list columns; only what this viewer may open.</summary>
/// <param name="Summary">First sentence of the description, else of the targets.</param>
/// <param name="Lead">Names of the leading members; null without the member list.</param>
/// <param name="Trend">The score before the newest rating, when it moved.</param>
/// <param name="Urgent">First urgent point; never set for partners.</param>
/// <param name="PhotoId">Title image, only with the gallery shown.</param>
/// <param name="State">State faction, which is not rated.</param>
public sealed record OrgRowExtras(string? Summary, string? Lead, int? Trend, string? Urgent, string? PhotoId, bool State);
