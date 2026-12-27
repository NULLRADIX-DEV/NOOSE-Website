using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the operation list.</summary>
public sealed record OperationListQuery(ListRequest Request, ArchiveFilter Archive, OperationStatus? Status,
    Classification? Classification, RecencyLevel? Recency,
    DocumentClassification? Secrecy = null, OperationPhase? Phase = null, string? MineAgentId = null);

/// <summary>Whether an operation is still ahead or under way, or over.</summary>
public enum OperationPhase
{
    Open,
    Closed,
}

/// <summary>One operation list row.</summary>
public sealed record OperationListRow(string Id, string CaseNumber, string Title,
    IReadOnlyList<OperationListAgent> Agents, string Type, OperationStatus Status, DateTime? Start,
    Classification Classification, DocumentClassification SecrecyLevel, bool IsArchived,
    RecencyLevel Level, DateTime Reference, string? Location = null)
{
    /// <summary>Codenames, leads marked as EL.</summary>
    public string AgentsText => string.Join(", ", Agents.Select(a => a.IsInvestigationLead ? $"{a.Codename} (EL)" : a.Codename));
}
