using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Lists;

/// <summary>What a case or drug route row shows beyond its list columns; only what this viewer may open.</summary>
/// <param name="Summary">First sentence of the state or the description.</param>
/// <param name="Lead">Codenames of the case leads; never set for partners.</param>
/// <param name="Urgent">First urgent point; never set for partners.</param>
/// <param name="PhotoId">Title image of a route.</param>
/// <param name="Stations">Station names of a route in order.</param>
public sealed record FileRowExtras(string? Summary, string? Lead, string? Urgent, string? PhotoId, IReadOnlyList<string> Stations)
{
    /// <summary>The leads with their ids; never set for partners.</summary>
    public IReadOnlyList<NamedAgent> Leads { get; init; } = [];
}
