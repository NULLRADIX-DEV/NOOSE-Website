using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Personnel;

/// <summary>One clearance an agent holds, or a single grant that has ended.</summary>
/// <param name="Program">Short name, such as RAP or GIU intern.</param>
/// <param name="Source">Where it comes from, in words.</param>
/// <param name="ValidUntil">End of a single grant in UTC; null for everything without one.</param>
/// <param name="GrantId">Set for a single grant.</param>
public sealed record ClearanceHoldingView(string Program, string Source, DateTime? ValidUntil, string? GrantId)
{
    /// <summary>The record level it opens.</summary>
    public DocumentClassification Level { get; init; }

    /// <summary>The program of a single grant.</summary>
    public ClearanceProgram? Granted { get; init; }

    /// <summary>A single grant past its end; it opens nothing any more.</summary>
    public bool Ended { get; init; }

    public DateTime? GrantedAt { get; init; }

    /// <summary>Codename of the granter; null once unknown.</summary>
    public string? GrantedBy { get; init; }

    /// <summary>Only set together with the name.</summary>
    public string? GrantedById { get; init; }

    public string? Reason { get; init; }
}
